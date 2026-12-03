using System.Text.Json;
using System.Text.Json.Serialization;

namespace GameLibrary.Api.VideoGames;

/// <summary>
/// API contracts for the VideoGames endpoints. EF entities are never exposed.
/// Create and update share the same shape; the service distinguishes the create
/// default (Owned) from the update requirement (AcquisitionStatus required).
/// Fields are nullable at the HTTP boundary because missing/null values are client
/// validation errors handled by the Core service.
/// CoverUpdate uses Undefined for omission; explicit JSON null is rejected.
/// </summary>
public sealed record CreateVideoGameRequest(
    string? Name,
    JsonElement CoverUpdate,
    string? AcquisitionStatus,
    IReadOnlyList<Guid>? PlatformIds,
    IReadOnlyList<Guid>? GenreIds,
    string? GameStatus,
    int? ProgressPercentage,
    int? Rating,
    string? Notes,
    int? MinimumPlayers,
    int? MaximumPlayers,
    bool? IsFamilyFriendly)
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalProperties { get; init; }
}

public sealed record UpdateVideoGameRequest(
    string? Name,
    JsonElement CoverUpdate,
    string? AcquisitionStatus,
    IReadOnlyList<Guid>? PlatformIds,
    IReadOnlyList<Guid>? GenreIds,
    string? GameStatus,
    int? ProgressPercentage,
    int? Rating,
    string? Notes,
    int? MinimumPlayers,
    int? MaximumPlayers,
    bool? IsFamilyFriendly)
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalProperties { get; init; }
}

public sealed record VideoGameResponse(
    Guid Id,
    string Name,
    string? CoverImageUrl,
    string AcquisitionStatus,
    IReadOnlyList<Guid> PlatformIds,
    IReadOnlyList<Guid> GenreIds,
    string? GameStatus,
    int? ProgressPercentage,
    int? Rating,
    string? Notes,
    DateTimeOffset CreatedAt,
    int? MinimumPlayers,
    int? MaximumPlayers,
    bool IsFamilyFriendly,
    Guid? CoverUploadId,
    long? SteamAppId,
    long? SteamPlaytimeMinutes);
