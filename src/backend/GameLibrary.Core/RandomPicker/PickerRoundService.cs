using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GameLibrary.Core.CurrentlyPlaying;
using GameLibrary.Core.Data;
using GameLibrary.Core.Games;
using GameLibrary.Core.Libraries;
using Microsoft.EntityFrameworkCore;

namespace GameLibrary.Core.RandomPicker;

public sealed class PickerRoundService(GameLibraryDbContext db, LibraryService libraries, RandomPickerService picker,
    CurrentlyPlayingService currentlyPlaying)
{
    public async Task<PickerRoundView> GetAsync(string userId, string mode, CancellationToken ct)
    {
        var parsedMode = RandomPickerRules.ParseMode(mode);
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        var round = await db.PickerRounds.AsNoTracking()
            .SingleOrDefaultAsync(r => r.Library.UserId == userId && r.Mode == parsedMode, ct);
        return await ViewAsync(userId, round ?? Empty(parsedMode), ct);
    }

    public Task<PickerRoundView> SaveFiltersAsync(string userId, string mode, RandomPickerRequest filters,
        long? revision, Guid? operationId, CancellationToken ct)
    {
        if (filters.Mode is not null && filters.Mode != mode)
            throw new InvalidRandomPickerQueryException("Round mode does not match filters.");
        var parsed = RandomPickerRules.Parse(filters with { Mode = mode, ShownLibraryEntryIds = [] });
        return MutateAsync(userId, parsed.Mode, "filters", parsed, revision, operationId, ct);
    }

    public Task<PickerRoundView> PickAsync(string userId, RandomPickerRequest request,
        long? revision, Guid? operationId, CancellationToken ct)
    {
        // Caller-supplied shown/history IDs never author durable history or bypass eligibility.
        var parsed = RandomPickerRules.Parse(request with { ShownLibraryEntryIds = [] });
        return MutateAsync(userId, parsed.Mode, "pick", parsed, revision, operationId, ct);
    }

    // Spec 032: explicit rejection of the current proposal, then the next draw with the
    // round's saved filters, in one transaction.
    public Task<PickerRoundView> SkipAsync(string userId, string mode, long? revision, Guid? operationId, CancellationToken ct) =>
        MutateAsync(userId, RandomPickerRules.ParseMode(mode), "skip", null, revision, operationId, ct);

    // Spec 032: Select Game on the round's own proposal sets Currently Playing and closes the round.
    public Task<PickerRoundView> SelectAsync(string userId, string mode, long? revision, Guid? operationId, CancellationToken ct) =>
        MutateAsync(userId, RandomPickerRules.ParseMode(mode), "select", null, revision, operationId, ct);

    public Task<PickerRoundView> ResetAsync(string userId, string mode, long? revision, Guid? operationId, CancellationToken ct) =>
        MutateAsync(userId, RandomPickerRules.ParseMode(mode), "reset", null, revision, operationId, ct);

    private async Task<PickerRoundView> MutateAsync(string userId, RandomPickerMode mode, string operation,
        RandomPickerQuery? filters, long? revision, Guid? operationId, CancellationToken ct)
    {
        if (revision is null or < 0 || operationId is null || operationId == Guid.Empty)
            throw new InvalidRandomPickerQueryException("Round revision and operation ID are required.");
        var context = filters is null ? null : Canonical(filters);
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(new { mode, operation, revision, context }))));

        await libraries.EnsureInCleanContextAsync(userId, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='5s'; SET LOCAL statement_timeout='10s'; SET LOCAL transaction_timeout='15s'", ct);
        var library = await db.Libraries.FromSqlInterpolated(
            $"SELECT * FROM libraries WHERE user_id = {userId} FOR UPDATE").AsNoTracking().SingleAsync(ct);
        var round = await db.PickerRounds.SingleOrDefaultAsync(r => r.LibraryId == library.Id && r.Mode == mode, ct);
        if (round is not null && round.LastOperationId == operationId)
        {
            if (round.LastOperationHash != hash) throw new PickerRoundConflictException();
            return await ViewAsync(userId, round, ct); // Already committed; never draw/reset twice.
        }
        if ((round?.Revision ?? 0) != revision) throw new PickerRoundConflictException();
        if (round is null)
        {
            round = Empty(mode);
            round.LibraryId = library.Id;
            db.PickerRounds.Add(round);
        }

        var now = DateTimeOffset.UtcNow;
        var history = round.HistoryRoundId is { } historyId
            ? await db.PickerHistoryRounds.Include(h => h.Suggestions).SingleOrDefaultAsync(h => h.Id == historyId, ct)
            : null;
        var pending = history?.Suggestions.SingleOrDefault(x => x.Disposition == PickerSuggestionDisposition.Pending);

        if (operation == "reset")
        {
            Resolve(pending, PickerSuggestionDisposition.Dismissed, now);
            Close(round, history, PickerRoundOutcome.StartedOver, now);
            ClearRound(round);
        }
        else if (operation == "select")
        {
            if (round.CurrentLibraryEntryId is not { } currentId) throw new PickerProposalRequiredException();
            var savedFilters = RandomPickerRules.Parse(JsonSerializer.Deserialize<RandomPickerRequest>(round.FiltersJson)!);
            var gameId = await picker.Candidates(userId, savedFilters)
                .Where(g => g.LibraryEntry.Id == currentId).Select(g => (Guid?)g.Id).SingleOrDefaultAsync(ct)
                ?? throw new PickerProposalUnavailableException();
            await currentlyPlaying.UpsertLockedAsync(library.Id, gameId, ct);
            if (pending is not null && pending.LibraryEntryId == currentId)
                Resolve(pending, PickerSuggestionDisposition.Selected, now);
            else Resolve(pending, PickerSuggestionDisposition.Dismissed, now);
            Close(round, history, PickerRoundOutcome.Selected, now);
            ClearRound(round);
        }
        else if (operation == "filters")
        {
            round.FiltersJson = JsonSerializer.Serialize(context);
            Resolve(pending, PickerSuggestionDisposition.Dismissed, now);
            round.CurrentLibraryEntryId = null;
            round.State = null;
        }
        else
        {
            // pick: a still-pending proposal (stale recovery or legacy client) is
            // dismissed, never counted as a rejection. skip: explicit rejection.
            if (operation == "skip")
            {
                if (round.CurrentLibraryEntryId is null) throw new PickerProposalRequiredException();
                filters = RandomPickerRules.Parse(JsonSerializer.Deserialize<RandomPickerRequest>(round.FiltersJson)!);
                Resolve(pending, PickerSuggestionDisposition.Skipped, now);
            }
            else
            {
                round.FiltersJson = JsonSerializer.Serialize(context);
                Resolve(pending, PickerSuggestionDisposition.Dismissed, now);
            }
            // Flush the resolution first so the one-pending-per-round index never sees two.
            if (pending is not null) await db.SaveChangesAsync(ct);
            var result = await picker.PickInTransactionAsync(userId,
                filters! with { ShownLibraryEntryIds = round.ShownLibraryEntryIds }, ct);
            round.State = result.State;
            round.CurrentLibraryEntryId = result.Result?.LibraryEntryId;
            if (result.Result is { } item)
            {
                round.HistoryLibraryEntryIds = [item.LibraryEntryId,
                    .. round.HistoryLibraryEntryIds.Where(id => id != item.LibraryEntryId)];
                round.ShownLibraryEntryIds = [.. round.ShownLibraryEntryIds, item.LibraryEntryId];
                if (history is null)
                {
                    history = new PickerHistoryRound
                    {
                        Id = Guid.NewGuid(), LibraryId = library.Id, Mode = mode, StartedAt = now,
                        FiltersJson = round.FiltersJson,
                    };
                    db.PickerHistoryRounds.Add(history);
                    round.HistoryRoundId = history.Id;
                }
                db.PickerSuggestions.Add(new PickerSuggestion
                {
                    Id = Guid.NewGuid(), RoundId = history.Id, LibraryId = library.Id,
                    Attempt = history.Suggestions.Count == 0 ? 1 : history.Suggestions.Max(x => x.Attempt) + 1,
                    LibraryEntryId = item.LibraryEntryId, GameId = item.GameId, GameType = item.GameType,
                    GameName = item.Name, SuggestedAt = now, Disposition = PickerSuggestionDisposition.Pending,
                });
            }
        }
        round.Revision++;
        round.LastOperationId = operationId.Value;
        round.LastOperationHash = hash;
        await db.SaveChangesAsync(ct);
        var view = await ViewAsync(userId, round, ct);
        await transaction.CommitAsync(ct);
        return view;
    }

    // Read-only, owner-scoped, newest first. Reads never create a Library. Current game
    // name/cover when the entry still exists; otherwise the stored name, marked removed.
    public async Task<PickerHistoryPage> HistoryAsync(string userId, string? cursor, int? limit, CancellationToken ct)
    {
        var take = Math.Clamp(limit ?? 20, 1, 50);
        var rounds = db.PickerHistoryRounds.AsNoTracking().Where(r => r.Library.UserId == userId);
        if (cursor is not null)
        {
            var parts = cursor.Split('_');
            if (parts.Length != 2 || !long.TryParse(parts[0], out var ticks) || !Guid.TryParse(parts[1], out var afterId))
                throw new InvalidRandomPickerQueryException("Invalid history cursor.");
            var at = new DateTimeOffset(ticks, TimeSpan.Zero);
            rounds = rounds.Where(r => r.StartedAt < at || (r.StartedAt == at && r.Id.CompareTo(afterId) < 0));
        }
        var page = await rounds.OrderByDescending(r => r.StartedAt).ThenByDescending(r => r.Id)
            .Take(take + 1).Include(r => r.Suggestions).AsSplitQuery().ToListAsync(ct);
        var more = page.Count > take;
        if (more) page.RemoveAt(take);

        var entryIds = page.SelectMany(r => r.Suggestions).Select(x => x.LibraryEntryId).Distinct().ToArray();
        var current = entryIds.Length == 0 ? [] : await db.Games.AsNoTracking()
            .Where(g => g.LibraryEntry.Library.UserId == userId && entryIds.Contains(g.LibraryEntry.Id))
            .Select(g => new { EntryId = g.LibraryEntry.Id, g.Name, g.CoverImageUrl, g.CoverUploadId })
            .ToListAsync(ct);
        var byId = current.ToDictionary(g => g.EntryId);
        var views = page.Select(r => new PickerHistoryRoundView(r.Id, r.Mode, r.StartedAt, r.EndedAt, r.Outcome,
            r.Suggestions.OrderBy(x => x.Attempt).Select(x => byId.TryGetValue(x.LibraryEntryId, out var g)
                ? new PickerHistorySuggestionView(x.Attempt, x.LibraryEntryId, x.GameId, x.GameType, g.Name,
                    g.CoverImageUrl, g.CoverUploadId, false, x.SuggestedAt, x.ResolvedAt, x.Disposition)
                : new PickerHistorySuggestionView(x.Attempt, x.LibraryEntryId, x.GameId, x.GameType, x.GameName,
                    null, null, true, x.SuggestedAt, x.ResolvedAt, x.Disposition)).ToArray())).ToArray();
        var last = page.LastOrDefault();
        return new(views, more && last is not null ? $"{last.StartedAt.UtcTicks}_{last.Id}" : null);
    }

    private static void Resolve(PickerSuggestion? suggestion, PickerSuggestionDisposition disposition, DateTimeOffset now)
    {
        if (suggestion is null) return;
        suggestion.Disposition = disposition;
        suggestion.ResolvedAt = now;
    }

    private static void Close(PickerRound round, PickerHistoryRound? history, PickerRoundOutcome outcome, DateTimeOffset now)
    {
        if (history is not null)
        {
            history.Outcome = outcome;
            history.EndedAt = now;
        }
        round.HistoryRoundId = null;
    }

    private static void ClearRound(PickerRound round)
    {
        round.HistoryLibraryEntryIds = [];
        round.ShownLibraryEntryIds = [];
        round.CurrentLibraryEntryId = null;
        round.State = null;
    }

    private async Task<PickerRoundView> ViewAsync(string userId, PickerRound round, CancellationToken ct)
    {
        var filters = JsonSerializer.Deserialize<RandomPickerRequest>(round.FiltersJson)!;
        var parsed = RandomPickerRules.Parse(filters);
        var ids = round.HistoryLibraryEntryIds.Concat(round.CurrentLibraryEntryId is { } id ? [id] : Array.Empty<Guid>())
            .Distinct().ToArray();
        var games = db.Games.AsNoTracking().Where(g => g.LibraryEntry.Library.UserId == userId
            && ids.Contains(g.LibraryEntry.Id));
        games = round.Mode switch
        {
            RandomPickerMode.VideoGames => games.Where(g => g.GameType == GameType.VideoGame),
            RandomPickerMode.BoardGames => games.Where(g => g.GameType == GameType.BoardGame),
            _ => games,
        };
        var items = ids.Length == 0 ? [] : await RandomPickerService.Project(games).ToListAsync(ct);
        var byId = items.ToDictionary(i => i.LibraryEntryId);
        RandomPickerItemView? current = null;
        if (round.CurrentLibraryEntryId is { } currentId && byId.TryGetValue(currentId, out var proposed)
            && await picker.Candidates(userId, parsed).AnyAsync(g => g.LibraryEntry.Id == currentId, ct))
            current = proposed;
        var unavailable = round.CurrentLibraryEntryId is not null && current is null;
        return new(round.Mode, round.Revision, filters, unavailable ? null : round.State, current,
            round.HistoryLibraryEntryIds.Where(byId.ContainsKey).Select(id => byId[id]).ToArray(),
            round.ShownLibraryEntryIds, unavailable);
    }

    private static PickerRound Empty(RandomPickerMode mode) => new()
    {
        Mode = mode,
        FiltersJson = JsonSerializer.Serialize(Canonical(RandomPickerRules.Parse(new(
            mode.ToString(), [], [], [], [], null, null, [], null, false)))),
    };

    private static RandomPickerRequest Canonical(RandomPickerQuery filters) => new(
        filters.Mode.ToString(), [], filters.PlatformIds, filters.GenreIds,
        filters.GameStatuses.Select(x => x.ToString()).ToArray(), filters.PlayerCount,
        filters.AvailableDuration, filters.InteractionTypes.Select(x => x.ToString()).ToArray(),
        filters.RatingMin, filters.FamilyFriendlyOnly);
}
