namespace GameLibrary.Core.Steam;

public interface ISteamClient
{
    Task<bool> VerifyOpenIdAsync(IReadOnlyDictionary<string, string?> parameters, CancellationToken ct);

    Task<IReadOnlyList<SteamOwnedGame>> GetOwnedGamesAsync(SteamOwnedGamesQuery query, CancellationToken ct);

    // Checks a SteamCoverArt URL. true = image exists, false = Steam says it does not,
    // null = unknown (timeout/transient failure); unknown leaves the cover for a later sync.
    Task<bool?> SteamArtExistsAsync(string steamArtUrl, CancellationToken ct);
}
