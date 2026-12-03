using GameLibrary.Core.Data;
using GameLibrary.Core.Games;
using Microsoft.EntityFrameworkCore;

namespace GameLibrary.Core.RandomPicker;

public sealed record PickerGameStatView(
    Guid LibraryEntryId, Guid GameId, GameType GameType, string Name, string? CoverImageUrl, Guid? CoverUploadId,
    bool Removed, int Suggested, int Skipped, int Selected);

public sealed record PickerStatsView(
    int Rounds, int DecidedRounds, int StartedOverRounds, int OpenRounds,
    int Suggestions, int Skips, int Selections,
    double? SkipRate, double? AverageAttemptsPerDecision, double? FirstPickRate,
    IReadOnlyList<PickerGameStatView> MostSuggested, IReadOnlyList<PickerGameStatView> MostSkipped,
    IReadOnlyList<PickerGameStatView> MostSelected);

// GL-22 (spec 035): read-only, owner-scoped aggregates over the spec 032 history tables.
// Only Skipped is a rejection; skip rate counts explicit verdicts (Skipped + Selected).
public sealed class PickerStatsService(GameLibraryDbContext db)
{
    public const int TopCount = 5;

    public async Task<PickerStatsView> GetAsync(string userId, CancellationToken ct)
    {
        var rounds = await db.PickerHistoryRounds.AsNoTracking()
            .Where(r => r.Library.UserId == userId)
            .GroupBy(r => r.Outcome)
            .Select(g => new { Outcome = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        int RoundCount(PickerRoundOutcome? outcome) => rounds.Where(r => r.Outcome == outcome).Sum(r => r.Count);

        var suggestions = db.PickerSuggestions.AsNoTracking().Where(s => s.Round.Library.UserId == userId);
        var perGame = await suggestions
            .GroupBy(s => s.LibraryEntryId)
            .Select(g => new GameCounts(g.Key, g.Count(),
                g.Count(s => s.Disposition == PickerSuggestionDisposition.Skipped),
                g.Count(s => s.Disposition == PickerSuggestionDisposition.Selected)))
            .ToListAsync(ct);
        var selectedAttempts = await suggestions
            .Where(s => s.Disposition == PickerSuggestionDisposition.Selected)
            .Select(s => s.Attempt)
            .ToListAsync(ct);

        var skips = perGame.Sum(g => g.Skipped);
        var selections = perGame.Sum(g => g.Selected);

        // Only games that can appear in a top list need names and covers.
        var top = new[]
        {
            Rank(perGame, g => g.Suggested), Rank(perGame.Where(g => g.Skipped > 0), g => g.Skipped),
            Rank(perGame.Where(g => g.Selected > 0), g => g.Selected),
        };
        var ids = top.SelectMany(t => t).Select(g => g.EntryId).Distinct().ToArray();
        var current = ids.Length == 0 ? [] : await db.Games.AsNoTracking()
            .Where(g => g.LibraryEntry.Library.UserId == userId && ids.Contains(g.LibraryEntry.Id))
            .Select(g => new { EntryId = g.LibraryEntry.Id, GameId = g.Id, g.GameType, g.Name, g.CoverImageUrl, g.CoverUploadId })
            .ToListAsync(ct);
        var currentById = current.ToDictionary(g => g.EntryId);
        var removedIds = ids.Where(id => !currentById.ContainsKey(id)).ToArray();
        var stored = removedIds.Length == 0 ? [] : await suggestions
            .Where(s => removedIds.Contains(s.LibraryEntryId))
            .OrderByDescending(s => s.SuggestedAt)
            .Select(s => new { s.LibraryEntryId, s.GameId, s.GameType, s.GameName })
            .ToListAsync(ct);
        var storedById = stored.GroupBy(s => s.LibraryEntryId).ToDictionary(g => g.Key, g => g.First());

        var counts = perGame.ToDictionary(g => g.EntryId);
        PickerGameStatView View(Guid id)
        {
            var c = counts[id];
            if (currentById.TryGetValue(id, out var g))
                return new(id, g.GameId, g.GameType, g.Name, g.CoverImageUrl, g.CoverUploadId, false,
                    c.Suggested, c.Skipped, c.Selected);
            var s = storedById[id];
            return new(id, s.GameId, s.GameType, s.GameName, null, null, true, c.Suggested, c.Skipped, c.Selected);
        }
        // Ties: suggestion count, then name (case-insensitive), then id for a stable order.
        IReadOnlyList<PickerGameStatView> List(IEnumerable<GameCounts> ranked, Func<PickerGameStatView, int> metric) =>
            ranked.Select(r => View(r.EntryId))
                .OrderByDescending(metric).ThenByDescending(v => v.Suggested)
                .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase).ThenBy(v => v.LibraryEntryId)
                .Take(TopCount).ToArray();

        var verdicts = skips + selections;
        return new PickerStatsView(
            rounds.Sum(r => r.Count), RoundCount(PickerRoundOutcome.Selected), RoundCount(PickerRoundOutcome.StartedOver),
            RoundCount(null), perGame.Sum(g => g.Suggested), skips, selections,
            verdicts == 0 ? null : (double)skips / verdicts,
            selectedAttempts.Count == 0 ? null : selectedAttempts.Average(),
            selectedAttempts.Count == 0 ? null : (double)selectedAttempts.Count(a => a == 1) / selectedAttempts.Count,
            List(top[0], v => v.Suggested), List(top[1], v => v.Skipped), List(top[2], v => v.Selected));
    }

    private sealed record GameCounts(Guid EntryId, int Suggested, int Skipped, int Selected);

    // Candidates for a top list. Names are not known yet, so keep every game tied with
    // the cut-off; the final order (with names) is applied after names are loaded.
    private static GameCounts[] Rank(IEnumerable<GameCounts> games, Func<GameCounts, int> metric)
    {
        var ordered = games.OrderByDescending(metric).ToArray();
        if (ordered.Length <= TopCount) return ordered;
        var cutoff = metric(ordered[TopCount - 1]);
        return ordered.Where(g => metric(g) >= cutoff).ToArray();
    }
}
