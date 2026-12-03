namespace GameLibrary.Core.Steam;

public interface ISteamClient
{
    Task<bool> VerifyOpenIdAsync(IReadOnlyDictionary<string, string?> parameters, CancellationToken ct);

    Task<IReadOnlyList<SteamOwnedGame>> GetOwnedGamesAsync(SteamOwnedGamesQuery query, CancellationToken ct);

    // Checks a SteamCoverArt URL. true = image exists, false = Steam says it does not,
    // null = unknown (timeout/transient failure); unknown leaves the cover for a later sync.
    Task<bool?> SteamArtExistsAsync(string steamArtUrl, CancellationToken ct);

    // Steam store genres for one AppID (spec 030). An empty list means Steam has no genres
    // or no store data for the app; null means unknown (timeout, rate limit, provider
    // error), which leaves the game for a later sync.
    Task<IReadOnlyList<SteamStoreGenre>?> GetStoreGenresAsync(uint appId, CancellationToken ct);

    // Steam store app types for a batch of AppIDs (spec 034). AppIDs Steam does not know,
    // and every AppID of a batch that failed, are left out: the caller falls back to the name.
    Task<IReadOnlyDictionary<uint, SteamStoreAppType>> GetStoreAppTypesAsync(IReadOnlyList<uint> appIds, CancellationToken ct);

    // Store artwork for a batch of AppIDs (spec 037): exact portrait/header URLs as Steam
    // reports them, plus the parent (full game) AppID of a demo/playtest when Steam gives one.
    // AppIDs Steam does not know, and every AppID of a failed batch, are left out.
    Task<IReadOnlyDictionary<uint, SteamStoreArt>> GetStoreArtAsync(IReadOnlyList<uint> appIds, CancellationToken ct);
}

public sealed record SteamStoreArt(string? PortraitUrl, string? HeaderUrl, uint? ParentAppId);
