using GameLibrary.Core.Data;
using GameLibrary.Core.Games;
using GameLibrary.Core.Libraries;
using GameLibrary.Core.Platforms;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Collections.Concurrent;

namespace GameLibrary.Core.Steam;

public class SteamIntegrationService
{
    private const string SteamPlatformName = "Steam";
    internal const int MaxCoverLookupsPerRequest = 100;
    private const int CoverLookupParallelism = 6;
    private static readonly TimeSpan CoverLookupBudget = TimeSpan.FromSeconds(15);
    internal const int MaxGenreLookupsPerRequest = 100;
    private const int GenreLookupParallelism = 4;
    private static readonly TimeSpan GenreLookupBudget = TimeSpan.FromSeconds(15);
    internal const int StoreTypeBatchSize = 100;
    private const int StoreTypeLookupParallelism = 3;
    private static readonly TimeSpan StoreTypeLookupBudget = TimeSpan.FromSeconds(10);
    private readonly GameLibraryDbContext _db;
    private readonly LibraryService _libraries;
    private readonly ISteamClient _steam;

    public SteamIntegrationService(GameLibraryDbContext db, LibraryService libraries, ISteamClient steam)
    {
        _db = db;
        _libraries = libraries;
        _steam = steam;
    }

    public async Task<SteamAccountView> GetAccountAsync(string userId, CancellationToken ct)
    {
        var account = await _db.SteamAccounts
            .Where(a => a.Library.UserId == userId)
            .Select(a => new { a.SteamId64, a.LinkedAt })
            .SingleOrDefaultAsync(ct);

        return account is null
            ? new SteamAccountView(false, null, null)
            : new SteamAccountView(true, account.SteamId64, account.LinkedAt);
    }

    // Unconditional in this binary, including direct use-case callers. Do not add
    // a configuration/test-mode bypass or inspect legacy state before rejecting.
    // This cannot revoke code already executing in another, older binary.
    public Task<SteamLinkRequestView> CreateLinkRequestAsync(string userId, TimeSpan lifetime, CancellationToken ct) =>
        Task.FromException<SteamLinkRequestView>(new SteamLinkingRetiredException());

    public Task<bool> HasPendingLinkRequestAsync(string rawState, CancellationToken ct) => Task.FromResult(false);

    public Task CompleteLinkAsync(
        string rawState,
        IReadOnlyDictionary<string, string?> openIdParameters,
        string expectedProviderUrl,
        string expectedReturnTo,
        string expectedRealm,
        CancellationToken ct) => Task.FromException(new SteamLinkingRetiredException());

    public Task UnlinkAsync(string userId, CancellationToken ct) =>
        UnlinkAsync(userId, DateTimeOffset.MaxValue, ct);

    public Task UnlinkAsync(string userId, DateTimeOffset signedJwtExpiry, CancellationToken ct) =>
        new SteamSecureLinkService(_db).UnlinkAsync(new(userId, signedJwtExpiry), ct);

    public async Task<SteamLibraryPreview> PreviewAsync(string userId, CancellationToken ct)
    {
        var account = await LoadAccountAsync(userId, ct);
        var rawGames = await _steam.GetOwnedGamesAsync(new SteamOwnedGamesQuery(account.SteamId64, null), ct);
        var appIds = rawGames.Select(g => g.SteamAppId).Distinct().ToList();
        var coverLookups = await FindEntriesNeedingSteamCoverAsync(account.LibraryId, appIds, ct);
        var genreLookups = await FindEntriesNeedingSteamGenresAsync(account.LibraryId, appIds, ct);
        var coversTask = ResolveSteamCoversAsync(coverLookups, ct);
        var genresTask = ResolveSteamGenresAsync(genreLookups, ct);
        var typesTask = ResolveStoreAppTypesAsync(appIds, ct);
        await Task.WhenAll(coversTask, genresTask, typesTask);
        var covers = await coversTask;
        var genres = await genresTask;
        var storeTypes = await typesTask;
        await using var transaction = await _db.Database.BeginTransactionAsync(ct);
        await LockLibraryAsync(account.LibraryId, ct);
        var alreadyImported = await RefreshExistingSteamEntriesAsync(account.LibraryId, appIds, rawGames, covers, genres, ct);
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        var candidates = SteamIntegrationRules.NormalizeCandidates(rawGames, alreadyImported)
            .Select(c => c with { IsDemo = SteamDemoClassification.IsDemo(c.SteamAppId, c.Name, storeTypes) })
            .ToList();
        return candidates.Count == 0
            ? new SteamLibraryPreview("NoVisibleGames", [], "Steam returned no visible games. Your Steam game details may be private, or this account may have no visible owned or played games.")
            : new SteamLibraryPreview("Success", candidates, null);
    }

    public Task<SteamImportResult> ImportAsync(string userId, IReadOnlyList<long>? requestedAppIds, CancellationToken ct) =>
        ImportAsync(userId, requestedAppIds, includeDemos: false, ct);

    // Demos are imported only when includeDemos is true (spec 034). Otherwise a selected
    // demo that is not already in the Library is reported in ExcludedDemos and not created.
    public async Task<SteamImportResult> ImportAsync(
        string userId, IReadOnlyList<long>? requestedAppIds, bool includeDemos, CancellationToken ct)
    {
        var selected = SteamIntegrationRules.ValidateImportRequest(requestedAppIds);
        var account = await LoadAccountAsync(userId, ct);
        var rawGames = await _steam.GetOwnedGamesAsync(new SteamOwnedGamesQuery(account.SteamId64, selected), ct);
        var normalized = SteamIntegrationRules.NormalizeCandidates(rawGames, new HashSet<uint>());
        var normalizedByAppId = normalized.ToDictionary(c => c.SteamAppId);
        var invalid = rawGames
            .Where(g => selected.Contains(g.SteamAppId) && !normalizedByAppId.ContainsKey(g.SteamAppId))
            .Select(g => g.SteamAppId)
            .Distinct()
            .ToList();
        var unavailable = selected
            .Where(appId => !rawGames.Any(g => g.SteamAppId == appId))
            .ToList();

        // Look up artwork before taking the Library lock: new imports plus existing
        // entries whose cover is still empty or the legacy Steam logo URL.
        var returned = selected.Where(appId => rawGames.Any(g => g.SteamAppId == appId)).ToList();
        var existingAppIds = await _db.LibraryEntries
            .Where(le => le.LibraryId == account.LibraryId && le.SteamAppId != null)
            .Select(le => le.SteamAppId!.Value)
            .ToListAsync(ct);
        var existing = existingAppIds.Select(id => (uint)id).ToHashSet();
        var excludedDemos = new List<uint>();
        if (!includeDemos)
        {
            var newAppIds = returned.Where(appId => !existing.Contains(appId) && normalizedByAppId.ContainsKey(appId)).ToList();
            var storeTypes = await ResolveStoreAppTypesAsync(newAppIds, ct);
            excludedDemos.AddRange(newAppIds.Where(appId =>
                SteamDemoClassification.IsDemo(appId, normalizedByAppId[appId].Name, storeTypes)));
            returned = returned.Where(appId => !excludedDemos.Contains(appId)).ToList();
        }
        var coverLookups = returned.Where(appId => !existing.Contains(appId))
            .Concat(await FindEntriesNeedingSteamCoverAsync(account.LibraryId, returned, ct))
            .ToList();
        // Genres: new imports first, then existing Steam games that still have none.
        var genreLookups = returned.Where(appId => !existing.Contains(appId))
            .Concat(await FindEntriesNeedingSteamGenresAsync(account.LibraryId, returned, ct))
            .ToList();
        var coversTask = ResolveSteamCoversAsync(coverLookups, ct);
        var genresTask = ResolveSteamGenresAsync(genreLookups, ct);
        await Task.WhenAll(coversTask, genresTask);
        var covers = await coversTask;
        var genres = await genresTask;

        await using var transaction = await _db.Database.BeginTransactionAsync(ct);
        await LockLibraryAsync(account.LibraryId, ct);

        var alreadyImported = await RefreshExistingSteamEntriesAsync(account.LibraryId, selected, rawGames, covers, genres, ct);
        invalid.RemoveAll(alreadyImported.Contains);
        unavailable.RemoveAll(alreadyImported.Contains);
        // A demo imported concurrently (or with the option on) is already in the Library.
        excludedDemos.RemoveAll(alreadyImported.Contains);
        var newCandidates = selected
            .Where(appId => !alreadyImported.Contains(appId) && !unavailable.Contains(appId) && !invalid.Contains(appId)
                && !excludedDemos.Contains(appId))
            .Select(appId => normalizedByAppId[appId])
            .ToList();

        Platform? steamPlatform = null;
        if (newCandidates.Count > 0)
        {
            steamPlatform = await _db.Platforms.SingleOrDefaultAsync(
                p => p.LibraryId == account.LibraryId && p.NameNormalized == SteamPlatformName.ToLowerInvariant(),
                ct);

            if (steamPlatform is null)
            {
                steamPlatform = new Platform { Id = Guid.NewGuid(), LibraryId = account.LibraryId, Name = SteamPlatformName };
                _db.Platforms.Add(steamPlatform);
                await _db.SaveChangesAsync(ct);
            }
        }

        var now = DateTimeOffset.UtcNow;
        var imported = new List<SteamImportedGame>();
        foreach (var candidate in newCandidates)
        {
            var rawGame = rawGames.First(g => g.SteamAppId == candidate.SteamAppId);
            var coverUrl = covers.GetValueOrDefault(candidate.SteamAppId);
            var playtime = rawGame.PlaytimeForeverMinutes;

            var game = new Game
            {
                Id = Guid.NewGuid(),
                GameType = GameType.VideoGame,
                Name = candidate.Name,
                CoverImageUrl = coverUrl,
                IsFamilyFriendly = false,
                MinimumPlayers = null,
                MaximumPlayers = null,
                CreatedAt = now,
            };
            var entry = new LibraryEntry
            {
                Id = Guid.NewGuid(),
                LibraryId = account.LibraryId,
                GameId = game.Id,
                AcquisitionStatus = AcquisitionStatus.Owned,
                SteamAppId = candidate.SteamAppId,
                SteamPlaytimeMinutes = playtime,
            };

            game.LibraryEntry = entry;
            foreach (var genreId in genres.GetValueOrDefault(candidate.SteamAppId) ?? [])
            {
                game.GameGenres.Add(new GameGenre { GameId = game.Id, GenreId = genreId });
            }
            entry.GamePlatforms.Add(new GamePlatform { LibraryEntryId = entry.Id, PlatformId = steamPlatform!.Id });
            _db.Games.Add(game);
            imported.Add(new SteamImportedGame(candidate.SteamAppId, game.Id, candidate.Name));
        }

        try
        {
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new InvalidOperationException("Steam import conflicted with another database write.", ex);
        }

        return new SteamImportResult(imported, alreadyImported.Order().ToList(), unavailable, invalid, excludedDemos.Order().ToList());
    }

    private Task LockLibraryAsync(Guid libraryId, CancellationToken ct) =>
        _db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM libraries WHERE id = {libraryId} FOR UPDATE", ct);

    private async Task<SteamAccount> LoadAccountAsync(string userId, CancellationToken ct)
    {
        var account = await _db.SteamAccounts
            .Include(a => a.Library)
            .SingleOrDefaultAsync(a => a.Library.UserId == userId, ct);

        return account ?? throw new SteamAccountNotLinkedException();
    }

    private async Task<IReadOnlySet<uint>> RefreshExistingSteamEntriesAsync(
        Guid libraryId,
        IReadOnlyList<uint> requestedAppIds,
        IReadOnlyList<SteamOwnedGame> rawGames,
        IReadOnlyDictionary<uint, string> covers,
        IReadOnlyDictionary<uint, IReadOnlyList<Guid>> genres,
        CancellationToken ct)
    {
        var rawByAppId = rawGames
            .Where(g => g.SteamAppId >= 1)
            .GroupBy(g => g.SteamAppId)
            .ToDictionary(g => g.Key, g => g.First());
        if (requestedAppIds.Count == 0)
        {
            return new HashSet<uint>();
        }

        var appIds = requestedAppIds.Select(id => (long)id).ToList();
        var entries = await _db.LibraryEntries
            .Include(le => le.Game)
            .Where(le => le.LibraryId == libraryId && le.SteamAppId != null && appIds.Contains(le.SteamAppId.Value))
            .ToListAsync(ct);

        foreach (var entry in entries)
        {
            if (!rawByAppId.TryGetValue((uint)entry.SteamAppId!.Value, out var rawGame))
            {
                continue;
            }

            RefreshPlaytime(entry, rawGame.PlaytimeForeverMinutes);

            // Steam never overrides a user-selected cover: fill only when both references are
            // empty, or upgrade the legacy Steam logo URL that an earlier import stored.
            var observed = entry.Game.CoverImageUrl;
            if (covers.TryGetValue(rawGame.SteamAppId, out var coverUrl) && entry.Game.CoverUploadId is null
                && (observed is null || SteamCoverArt.IsLegacyLogoUrl(observed, rawGame.SteamAppId)))
            {
                await _db.Games.Where(g => g.Id == entry.GameId && g.LibraryEntry.LibraryId == libraryId
                    && g.CoverImageUrl == observed && g.CoverUploadId == null)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(g => g.CoverImageUrl, coverUrl), ct);
            }

            // Steam genres only fill a game that has no genres at all; the insert re-checks
            // that inside the statement, so genres the user picked are never replaced (spec 030).
            if (genres.TryGetValue(rawGame.SteamAppId, out var genreIds) && genreIds.Count > 0)
            {
                await FillEmptyGenresAsync(entry.GameId, genreIds, ct);
            }
        }

        return entries.Select(e => (uint)e.SteamAppId!.Value).ToHashSet();
    }

    internal static long RefreshPlaytime(LibraryEntry entry, int? current)
    {
        var delta = SteamIntegrationRules.CalculatePlaytimeDelta(current, entry.SteamPlaytimeMinutes);
        entry.SteamPlaytimeMinutes = current ?? entry.SteamPlaytimeMinutes;
        // This per-refresh delta is transient, not pending or automatically logged playtime.
        return delta;
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private Task<int> FillEmptyGenresAsync(Guid gameId, IReadOnlyList<Guid> genreIds, CancellationToken ct)
    {
        var ids = genreIds.ToArray();
        return _db.Database.ExecuteSqlInterpolatedAsync($@"
            INSERT INTO game_genres (game_id, genre_id)
            SELECT {gameId}, g.id FROM genres g
            WHERE g.id = ANY({ids})
              AND NOT EXISTS (SELECT 1 FROM game_genres existing WHERE existing.game_id = {gameId})
            ON CONFLICT DO NOTHING", ct);
    }

    // Existing Steam games in this Library with no genres, in random order so a sync that
    // hits the lookup cap does not keep retrying the same games before the others.
    private async Task<IReadOnlyList<uint>> FindEntriesNeedingSteamGenresAsync(
        Guid libraryId, IReadOnlyList<uint> appIds, CancellationToken ct)
    {
        if (appIds.Count == 0) return [];
        var ids = appIds.Select(id => (long)id).ToList();
        var rows = await _db.LibraryEntries
            .Where(le => le.LibraryId == libraryId && le.SteamAppId != null && ids.Contains(le.SteamAppId.Value)
                && le.Game.GameType == GameType.VideoGame && !le.Game.GameGenres.Any())
            .Select(le => le.SteamAppId!.Value)
            .ToListAsync(ct);
        var shuffled = rows.Select(id => (uint)id).ToArray();
        Random.Shared.Shuffle(shuffled);
        return shuffled;
    }

    // Unknown results (timeouts, rate limits, budget exhausted) are left out so a later
    // sync can try again. A known result maps to zero or more catalog genre ids.
    private async Task<IReadOnlyDictionary<uint, IReadOnlyList<Guid>>> ResolveSteamGenresAsync(
        IEnumerable<uint> appIds, CancellationToken ct)
    {
        var lookups = appIds.Distinct().Take(MaxGenreLookupsPerRequest).ToList();
        var genres = new ConcurrentDictionary<uint, IReadOnlyList<Guid>>();
        if (lookups.Count == 0) return genres;

        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(GenreLookupBudget);
        try
        {
            await Parallel.ForEachAsync(lookups,
                new ParallelOptions { MaxDegreeOfParallelism = GenreLookupParallelism, CancellationToken = budget.Token },
                async (appId, token) =>
                {
                    var steamGenres = await _steam.GetStoreGenresAsync(appId, token);
                    if (steamGenres is not null) genres[appId] = SteamGenreMapping.MapToCatalogGenreIds(steamGenres);
                });
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Budget exhausted: keep what was resolved; the rest stays for a later sync.
        }

        return genres;
    }

    // Batched store type lookups (spec 034). A failed or timed-out batch leaves its AppIDs
    // out, so the caller falls back to the name for them; it never fails the sync/import.
    private async Task<IReadOnlyDictionary<uint, SteamStoreAppType>> ResolveStoreAppTypesAsync(
        IReadOnlyList<uint> appIds, CancellationToken ct)
    {
        var types = new ConcurrentDictionary<uint, SteamStoreAppType>();
        var batches = appIds.Distinct().Chunk(StoreTypeBatchSize).ToList();
        if (batches.Count == 0) return types;

        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(StoreTypeLookupBudget);
        try
        {
            await Parallel.ForEachAsync(batches,
                new ParallelOptions { MaxDegreeOfParallelism = StoreTypeLookupParallelism, CancellationToken = budget.Token },
                async (batch, token) =>
                {
                    foreach (var (appId, type) in await _steam.GetStoreAppTypesAsync(batch, token))
                    {
                        if (batch.Contains(appId)) types[appId] = type;
                    }
                });
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Budget exhausted: the remaining AppIDs are classified by name.
        }

        return types;
    }

    private async Task<IReadOnlyList<uint>> FindEntriesNeedingSteamCoverAsync(
        Guid libraryId, IReadOnlyList<uint> appIds, CancellationToken ct)
    {
        if (appIds.Count == 0) return [];
        var ids = appIds.Select(id => (long)id).ToList();
        var rows = await _db.LibraryEntries
            .Where(le => le.LibraryId == libraryId && le.SteamAppId != null && ids.Contains(le.SteamAppId.Value)
                && le.Game.CoverUploadId == null
                && (le.Game.CoverImageUrl == null || le.Game.CoverImageUrl.StartsWith(SteamCoverArt.LegacyLogoPrefix)))
            .Select(le => new { AppId = le.SteamAppId!.Value, le.Game.CoverImageUrl })
            .ToListAsync(ct);
        return rows
            .Where(r => r.CoverImageUrl is null || SteamCoverArt.IsLegacyLogoUrl(r.CoverImageUrl, (uint)r.AppId))
            .Select(r => (uint)r.AppId)
            .ToList();
    }

    // Spec 037 order for each AppID: the store service's exact portrait, then its header;
    // then the fixed AppID URLs (spec 029, checked with HEAD); then the same for the parent
    // full game of a demo/playtest. Unknown results (timeouts, provider errors, budget
    // exhausted) are left out so a later sync can try again.
    private async Task<IReadOnlyDictionary<uint, string>> ResolveSteamCoversAsync(
        IEnumerable<uint> appIds, CancellationToken ct)
    {
        var lookups = appIds.Distinct().Take(MaxCoverLookupsPerRequest).ToList();
        var covers = new ConcurrentDictionary<uint, string>();
        if (lookups.Count == 0) return covers;

        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(CoverLookupBudget);
        try
        {
            var storeArt = await GetStoreArtAsync(lookups, budget.Token);
            await ResolveOwnCoversAsync(lookups, storeArt, covers, budget.Token);

            var parents = lookups
                .Where(appId => !covers.ContainsKey(appId)
                    && storeArt.TryGetValue(appId, out var art) && art.ParentAppId is { } parent && parent != appId)
                .ToDictionary(appId => appId, appId => storeArt[appId].ParentAppId!.Value);
            if (parents.Count > 0)
            {
                var parentIds = parents.Values.Distinct().ToList();
                var parentArt = await GetStoreArtAsync(parentIds, budget.Token);
                var parentCovers = new ConcurrentDictionary<uint, string>();
                await ResolveOwnCoversAsync(parentIds, parentArt, parentCovers, budget.Token);
                foreach (var (appId, parent) in parents)
                {
                    if (parentCovers.TryGetValue(parent, out var cover)) covers[appId] = cover;
                }
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Budget exhausted: keep what was resolved; the rest stays for a later sync.
        }

        return covers;
    }

    private async Task<IReadOnlyDictionary<uint, SteamStoreArt>> GetStoreArtAsync(
        IReadOnlyList<uint> appIds, CancellationToken ct)
    {
        var art = await _steam.GetStoreArtAsync(appIds, ct);
        return art.Where(pair => appIds.Contains(pair.Key)).ToDictionary();
    }

    private async Task ResolveOwnCoversAsync(
        IReadOnlyList<uint> appIds,
        IReadOnlyDictionary<uint, SteamStoreArt> storeArt,
        ConcurrentDictionary<uint, string> covers,
        CancellationToken ct)
    {
        var unresolved = new List<uint>();
        foreach (var appId in appIds)
        {
            var exact = storeArt.TryGetValue(appId, out var art) ? art.PortraitUrl ?? art.HeaderUrl : null;
            if (exact is not null) covers[appId] = exact;
            else unresolved.Add(appId);
        }

        await Parallel.ForEachAsync(unresolved,
            new ParallelOptions { MaxDegreeOfParallelism = CoverLookupParallelism, CancellationToken = ct },
            async (appId, token) =>
            {
                var cover = await ResolveFixedSteamCoverAsync(appId, token);
                if (cover is not null) covers[appId] = cover;
            });
    }

    private async Task<string?> ResolveFixedSteamCoverAsync(uint appId, CancellationToken ct)
    {
        var portrait = SteamCoverArt.PortraitUrl(appId);
        var hasPortrait = await _steam.SteamArtExistsAsync(portrait, ct);
        if (hasPortrait is true) return portrait;
        if (hasPortrait is null) return null;

        var header = SteamCoverArt.HeaderUrl(appId);
        return await _steam.SteamArtExistsAsync(header, ct) is true ? header : null;
    }
}
