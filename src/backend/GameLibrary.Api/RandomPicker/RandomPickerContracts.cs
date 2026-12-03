namespace GameLibrary.Api.RandomPicker;

public sealed record RandomPickerPickRequest(
    string? Mode,
    IReadOnlyList<Guid>? ShownLibraryEntryIds,
    IReadOnlyList<Guid>? PlatformIds,
    IReadOnlyList<Guid>? GenreIds,
    IReadOnlyList<string>? GameStatuses,
    int? PlayerCount,
    int? AvailableDuration,
    IReadOnlyList<string>? InteractionTypes,
    int? RatingMin,
    bool? FamilyFriendlyOnly,
    long? RoundRevision = null,
    Guid? OperationId = null);

public sealed record PickerRoundMutationRequest(long? RoundRevision, Guid? OperationId);

public sealed record PickerRoundResponse(
    string Mode, long Revision, RandomPickerPickRequest Filters,
    string? State, RandomPickerItemResponse? Result,
    IReadOnlyList<RandomPickerItemResponse> History, IReadOnlyList<Guid> ShownLibraryEntryIds,
    bool ProposalUnavailable);

public sealed record RandomPickerPickResponse(
    string? State,
    RandomPickerItemResponse? Result,
    PickerRoundResponse? Round = null);

public sealed record RandomPickerItemResponse(
    Guid LibraryEntryId,
    Guid GameId,
    string GameType,
    string Name,
    string? CoverImageUrl,
    int? Rating,
    string? Notes,
    IReadOnlyList<Guid> PlatformIds,
    IReadOnlyList<Guid> GenreIds,
    string? GameStatus,
    int? ProgressPercentage,
    int? MinimumPlayers,
    int? MaximumPlayers,
    int? ApproximateDuration,
    string? InteractionType,
    bool IsFamilyFriendly,
    Guid? CoverUploadId);

public sealed record PickerSelectResponse(PickerRoundResponse Round, CurrentlyPlaying.CurrentlyPlayingResponse CurrentlyPlaying);

public sealed record PickerHistorySuggestionResponse(
    int Attempt, Guid LibraryEntryId, Guid GameId, string GameType, string Name,
    string? CoverImageUrl, Guid? CoverUploadId, bool Removed,
    DateTimeOffset SuggestedAt, DateTimeOffset? ResolvedAt, string Disposition);

public sealed record PickerHistoryRoundResponse(
    Guid Id, string Mode, DateTimeOffset StartedAt, DateTimeOffset? EndedAt, string? Outcome,
    IReadOnlyList<PickerHistorySuggestionResponse> Suggestions);

public sealed record PickerHistoryResponse(IReadOnlyList<PickerHistoryRoundResponse> Rounds, string? NextCursor);

// GL-22 (spec 035): read-only Picker statistics.
public sealed record PickerGameStatResponse(
    Guid LibraryEntryId, Guid GameId, string GameType, string Name, string? CoverImageUrl, Guid? CoverUploadId,
    bool Removed, int Suggested, int Skipped, int Selected);

public sealed record PickerStatsResponse(
    int Rounds, int DecidedRounds, int StartedOverRounds, int OpenRounds,
    int Suggestions, int Skips, int Selections,
    double? SkipRate, double? AverageAttemptsPerDecision, double? FirstPickRate,
    IReadOnlyList<PickerGameStatResponse> MostSuggested, IReadOnlyList<PickerGameStatResponse> MostSkipped,
    IReadOnlyList<PickerGameStatResponse> MostSelected);
