using GameLibrary.Api.Auth;
using GameLibrary.Api.CurrentlyPlaying;
using GameLibrary.Api.RandomPicker;
using GameLibrary.Core.CurrentlyPlaying;
using GameLibrary.Core.RandomPicker;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameLibrary.Api.Controllers;

[ApiController]
[Route("random-picker")]
[Authorize]
public class RandomPickerController : ControllerBase
{
    private readonly RandomPickerService _randomPicker;
    private readonly PickerRoundService _rounds;
    private readonly CurrentlyPlayingService _currentlyPlaying;
    private readonly PickerStatsService _stats;

    public RandomPickerController(RandomPickerService randomPicker, PickerRoundService rounds,
        CurrentlyPlayingService currentlyPlaying, PickerStatsService stats)
    {
        _stats = stats;
        _randomPicker = randomPicker;
        _rounds = rounds;
        _currentlyPlaying = currentlyPlaying;
    }

    [HttpPost("pick")]
    public async Task<IActionResult> Pick([FromBody] RandomPickerPickRequest request, CancellationToken ct)
    {
        var userId = User.GetSupabaseUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        try
        {
            Response.Headers.CacheControl = "private, no-store";
            if (request.RoundRevision is not null || request.OperationId is not null)
            {
                var round = ToResponse(await _rounds.PickAsync(userId, ToCoreRequest(request),
                    request.RoundRevision, request.OperationId, ct));
                return Ok(new RandomPickerPickResponse(round.State, round.Result, round));
            }
            var result = await _randomPicker.PickAsync(userId, ToCoreRequest(request), ct);
            return Ok(ToResponse(result));
        }
        catch (InvalidRandomPickerQueryException ex)
        {
            return Problem(title: "Invalid random picker query", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (PickerRoundConflictException)
        {
            return RoundConflict();
        }
    }

    [HttpGet("rounds/{mode}")]
    public Task<IActionResult> GetRound(string mode, CancellationToken ct) =>
        RoundAction(user => _rounds.GetAsync(user, mode, ct));

    [HttpPut("rounds/{mode}")]
    public Task<IActionResult> SaveRound(string mode, [FromBody] RandomPickerPickRequest request, CancellationToken ct) =>
        RoundAction(user => _rounds.SaveFiltersAsync(user, mode, ToCoreRequest(request),
            request.RoundRevision, request.OperationId, ct));

    [HttpPost("rounds/{mode}/reset")]
    public Task<IActionResult> ResetRound(string mode, [FromBody] PickerRoundMutationRequest request, CancellationToken ct) =>
        RoundAction(user => _rounds.ResetAsync(user, mode, request.RoundRevision, request.OperationId, ct));

    [HttpPost("rounds/{mode}/skip")]
    public Task<IActionResult> SkipRound(string mode, [FromBody] PickerRoundMutationRequest request, CancellationToken ct) =>
        RoundAction(user => _rounds.SkipAsync(user, mode, request.RoundRevision, request.OperationId, ct));

    [HttpPost("rounds/{mode}/select")]
    public Task<IActionResult> SelectRound(string mode, [FromBody] PickerRoundMutationRequest request, CancellationToken ct) =>
        Guarded(async user =>
        {
            var round = ToResponse(await _rounds.SelectAsync(user, mode, request.RoundRevision, request.OperationId, ct));
            var slots = await _currentlyPlaying.GetAsync(user, ct);
            return Ok(new PickerSelectResponse(round, new(ToItem(slots.VideoGame), ToItem(slots.BoardGame))));
        });

    [HttpGet("history")]
    public Task<IActionResult> History([FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken ct) =>
        Guarded(async user =>
        {
            var page = await _rounds.HistoryAsync(user, cursor, limit, ct);
            return Ok(new PickerHistoryResponse(page.Rounds.Select(r => new PickerHistoryRoundResponse(
                r.Id, r.Mode.ToString(), r.StartedAt, r.EndedAt, r.Outcome?.ToString(),
                r.Suggestions.Select(x => new PickerHistorySuggestionResponse(x.Attempt, x.LibraryEntryId, x.GameId,
                    x.GameType.ToString(), x.Name, x.CoverImageUrl, x.CoverUploadId, x.Removed,
                    x.SuggestedAt, x.ResolvedAt, x.Disposition.ToString())).ToArray())).ToArray(), page.NextCursor));
        });

    [HttpGet("stats")]
    public Task<IActionResult> Stats(CancellationToken ct) =>
        Guarded(async user =>
        {
            var s = await _stats.GetAsync(user, ct);
            static PickerGameStatResponse[] Map(IReadOnlyList<PickerGameStatView> games) => games.Select(g =>
                new PickerGameStatResponse(g.LibraryEntryId, g.GameId, g.GameType.ToString(), g.Name, g.CoverImageUrl,
                    g.CoverUploadId, g.Removed, g.Suggested, g.Skipped, g.Selected)).ToArray();
            return Ok(new PickerStatsResponse(s.Rounds, s.DecidedRounds, s.StartedOverRounds, s.OpenRounds,
                s.Suggestions, s.Skips, s.Selections, s.SkipRate, s.AverageAttemptsPerDecision, s.FirstPickRate,
                Map(s.MostSuggested), Map(s.MostSkipped), Map(s.MostSelected)));
        });

    private Task<IActionResult> RoundAction(Func<string, Task<PickerRoundView>> action) =>
        Guarded(async user => Ok(ToResponse(await action(user))));

    private async Task<IActionResult> Guarded(Func<string, Task<IActionResult>> action)
    {
        Response.Headers.CacheControl = "private, no-store";
        var user = User.GetSupabaseUserId();
        if (user is null) return Unauthorized();
        try { return await action(user); }
        catch (InvalidRandomPickerQueryException ex)
        {
            return Problem(title: "Invalid random picker query", detail: ex.Message, statusCode: 400);
        }
        catch (PickerRoundConflictException) { return RoundConflict(); }
        catch (PickerProposalRequiredException)
        {
            return Problem(title: "No current proposal", detail: "Pick a game first.", statusCode: 400);
        }
        catch (PickerProposalUnavailableException)
        {
            return Problem(title: "Proposal unavailable",
                detail: "This game is no longer available. Reload this round.", statusCode: 409);
        }
    }

    private static CurrentlyPlayingItemResponse? ToItem(CurrentlyPlayingItem? item) => item is null ? null :
        new(item.GameId, item.LibraryEntryId, item.GameType.ToString(), item.Name, item.CoverImageUrl, item.CoverUploadId);

    private ObjectResult RoundConflict() => Problem(title: "Picker round changed",
        detail: "Reload this round before making further changes.", statusCode: 409);

    private static PickerRoundResponse ToResponse(PickerRoundView round) => new(
        round.Mode.ToString(), round.Revision,
        new(round.Filters.Mode, [], round.Filters.PlatformIds, round.Filters.GenreIds,
            round.Filters.GameStatuses, round.Filters.PlayerCount, round.Filters.AvailableDuration,
            round.Filters.InteractionTypes, round.Filters.RatingMin, round.Filters.FamilyFriendlyOnly),
        round.State is { } state ? StateName(state) : null,
        round.Result is null ? null : ToResponse(round.Result),
        round.History.Select(ToResponse).ToArray(), round.ShownLibraryEntryIds, round.ProposalUnavailable);

    private static string StateName(RandomPickerState state) => state switch
    {
        RandomPickerState.Success => "SUCCESS",
        RandomPickerState.NoCandidates => "NO_CANDIDATES",
        _ => "ALL_ALREADY_SHOWN",
    };

    private static RandomPickerRequest ToCoreRequest(RandomPickerPickRequest r) => new(
        r.Mode,
        r.ShownLibraryEntryIds,
        r.PlatformIds,
        r.GenreIds,
        r.GameStatuses,
        r.PlayerCount,
        r.AvailableDuration,
        r.InteractionTypes,
        r.RatingMin,
        r.FamilyFriendlyOnly);

    private static RandomPickerPickResponse ToResponse(RandomPickerResult result) => new(
        result.State switch
        {
            RandomPickerState.Success => "SUCCESS",
            RandomPickerState.NoCandidates => "NO_CANDIDATES",
            _ => "ALL_ALREADY_SHOWN",
        },
        result.Result is null ? null : ToResponse(result.Result));

    private static RandomPickerItemResponse ToResponse(RandomPickerItemView item) => new(
        item.LibraryEntryId,
        item.GameId,
        item.GameType.ToString(),
        item.Name,
        item.CoverImageUrl,
        item.Rating,
        item.Notes,
        item.PlatformIds,
        item.GenreIds,
        item.GameStatus?.ToString(),
        item.ProgressPercentage,
        item.MinimumPlayers,
        item.MaximumPlayers,
        item.ApproximateDuration,
        item.InteractionType?.ToString(),
        item.IsFamilyFriendly,
        item.CoverUploadId);
}
