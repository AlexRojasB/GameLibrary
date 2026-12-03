using GameLibrary.Core.Steam;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace GameLibrary.Api.Steam;

public sealed class E2eSteamClient : ISteamClient
{
    public const string SteamId64 = "76561198000000000";
    // Public synthetic fixture key, never a real provider or application credential.
    internal const string AssertionKey = "steam-v2-isolated-synthetic-provider";
    private readonly ConcurrentDictionary<string, byte> _nonces = new();

    public Task<bool> VerifyOpenIdAsync(IReadOnlyDictionary<string, string?> parameters, CancellationToken ct)
    {
        var valid = parameters.TryGetValue("openid.sig", out var signature)
            && parameters.TryGetValue("openid.response_nonce", out var nonce) && nonce is not null
            && signature == Sign(parameters) && _nonces.TryAdd(nonce, 0);
        return Task.FromResult(valid);
    }

    internal static string Sign(IReadOnlyDictionary<string, string?> parameters)
    {
        var message = string.Join('\n', parameters.Where(p => p.Key.StartsWith("openid.", StringComparison.Ordinal) && p.Key != "openid.sig")
            .OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + ":" + p.Value));
        return Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(AssertionKey), Encoding.UTF8.GetBytes(message)));
    }

    // E2E never contacts Steam; imported fixtures keep the no-artwork behavior.
    public Task<bool?> SteamArtExistsAsync(string steamArtUrl, CancellationToken ct) => Task.FromResult<bool?>(false);

    public Task<IReadOnlyDictionary<uint, SteamStoreArt>> GetStoreArtAsync(IReadOnlyList<uint> appIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<uint, SteamStoreArt>>(new Dictionary<uint, SteamStoreArt>());

    // E2E never contacts the Steam store; fixtures get a fixed, mapped genre set.
    public Task<IReadOnlyList<SteamStoreGenre>?> GetStoreGenresAsync(uint appId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<SteamStoreGenre>?>(appId switch
        {
            570 => [new("1", "Action"), new("2", "Strategy"), new("37", "Free to Play")],
            730 => [new("1", "Action"), new("37", "Free to Play")],
            _ => [],
        });

    // E2E never contacts the Steam store; AppID 1500 is the fixture demo (spec 034).
    public Task<IReadOnlyDictionary<uint, SteamStoreAppType>> GetStoreAppTypesAsync(IReadOnlyList<uint> appIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<uint, SteamStoreAppType>>(appIds.ToDictionary(
            appId => appId, appId => appId == 1500 ? SteamStoreAppType.Demo : SteamStoreAppType.NotDemo));

    public Task<IReadOnlyList<SteamOwnedGame>> GetOwnedGamesAsync(SteamOwnedGamesQuery query, CancellationToken ct)
    {
        IReadOnlyList<SteamOwnedGame> games =
        [
            new(570, "Dota 2", 1234, null, null),
            new(730, "Counter-Strike 2", 456, null, null),
            new(440, "Team Fortress 2", 789, null, null),
            new(1500, "Starfall Trial", 15, null, null),
        ];

        if (query.AppIdsFilter is { Count: > 0 })
        {
            var selected = query.AppIdsFilter.ToHashSet();
            games = games.Where(g => selected.Contains(g.SteamAppId)).ToList();
        }

        return Task.FromResult(games);
    }
}
