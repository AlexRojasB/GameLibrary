using GameLibrary.Core.Games;
using GameLibrary.Core.Libraries;

namespace GameLibrary.Core.RandomPicker;

// GL-16 persistent history (spec 032). A round runs from its first suggestion until
// Select Game or Start over closes it. Leaving the Picker never closes or rejects.
public enum PickerRoundOutcome { Selected, StartedOver }

// Only Skipped is a rejection. Dismissed = cleared without a verdict (filters,
// Start over, stale proposal); Pending = still the current proposal.
public enum PickerSuggestionDisposition { Pending, Skipped, Selected, Dismissed }

public sealed class PickerHistoryRound
{
    public Guid Id { get; set; }
    public Guid LibraryId { get; set; }
    public RandomPickerMode Mode { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public PickerRoundOutcome? Outcome { get; set; }
    public string FiltersJson { get; set; } = "{}";
    public Library Library { get; set; } = null!;
    public List<PickerSuggestion> Suggestions { get; set; } = [];
}

public sealed class PickerSuggestion
{
    public Guid Id { get; set; }
    public Guid RoundId { get; set; }
    public Guid LibraryId { get; set; }
    public int Attempt { get; set; }
    // Opaque references (no FK) so deleting a game never touches its history.
    public Guid LibraryEntryId { get; set; }
    public Guid GameId { get; set; }
    public GameType GameType { get; set; }
    public string GameName { get; set; } = string.Empty;
    public DateTimeOffset SuggestedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public PickerSuggestionDisposition Disposition { get; set; }
    public PickerHistoryRound Round { get; set; } = null!;
}

public sealed record PickerHistorySuggestionView(
    int Attempt, Guid LibraryEntryId, Guid GameId, GameType GameType, string Name,
    string? CoverImageUrl, Guid? CoverUploadId, bool Removed,
    DateTimeOffset SuggestedAt, DateTimeOffset? ResolvedAt, PickerSuggestionDisposition Disposition);

public sealed record PickerHistoryRoundView(
    Guid Id, RandomPickerMode Mode, DateTimeOffset StartedAt, DateTimeOffset? EndedAt,
    PickerRoundOutcome? Outcome, IReadOnlyList<PickerHistorySuggestionView> Suggestions);

public sealed record PickerHistoryPage(IReadOnlyList<PickerHistoryRoundView> Rounds, string? NextCursor);

public sealed class PickerProposalRequiredException : Exception;
public sealed class PickerProposalUnavailableException : Exception;
