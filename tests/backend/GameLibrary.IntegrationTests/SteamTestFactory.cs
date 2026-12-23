using System.Collections.Concurrent;
using GameLibrary.Api.Steam;
using GameLibrary.Core.Steam;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace GameLibrary.IntegrationTests;

public sealed class SteamTestFactory : WebApplicationFactory<Program>
{
    public SteamTestFactory()
    {
        FakeSteam = new FakeSteamClient();
        ClientOptions.BaseAddress = new Uri(PublicApiBaseUrl);
    }

    public FakeSteamClient FakeSteam { get; }

    public string ConnectionString =>
        Environment.GetEnvironmentVariable("ConnectionStrings__Test")
        ?? throw new InvalidOperationException(
            "ConnectionStrings__Test must be configured to a real PostgreSQL database to run these integration tests.");

    public string PublicApiBaseUrl => "https://api.example.test";

    public string FrontendBaseUrl => "https://app.example.test";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Test");
        builder.UseSetting("AllowedOrigins:0", FrontendBaseUrl);
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("E2E:Enabled", "false");
        builder.UseSetting("SteamIntegration:Enabled", "true");
        builder.UseSetting("SteamIntegration:PublicApiBaseUrl", PublicApiBaseUrl);
        builder.UseSetting("SteamIntegration:FrontendBaseUrl", FrontendBaseUrl);
        builder.UseSetting("SteamIntegration:WebApiKey", "fake-steam-api-key");
        builder.UseSetting("SteamIntegration:TimeoutSeconds", "5");
        builder.UseSetting("SteamIntegration:LinkStateLifetimeMinutes", "10");

        builder.ConfigureTestServices(services =>
        {
            services.PostConfigure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme,
                options =>
                {
                    options.Configuration = null!;
                    options.ConfigurationManager = null;
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = TestTokens.Issuer,
                        ValidateAudience = true,
                        ValidAudience = TestTokens.Audience,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(TestTokens.SigningKey),
                        ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
                    };
                });

            services.RemoveAll<ISteamClient>();
            services.AddSingleton<ISteamClient>(FakeSteam);
        });
    }

}

public sealed class FakeSteamClient : ISteamClient
{
    private bool _verifyResult = true;
    private IReadOnlyList<SteamOwnedGame> _ownedGames = [];

    public bool LastVerifyResult { get; private set; }

    public IReadOnlyDictionary<string, string?> LastVerifyParameters { get; private set; } = new Dictionary<string, string?>();

    public Func<CancellationToken, Task>? BeforeVerify { get; set; }

    public void SetVerifyResult(bool result) => _verifyResult = result;

    public void SetOwnedGames(IReadOnlyList<SteamOwnedGame> games) => _ownedGames = games;

    // Default: Steam has no artwork, matching the pre-029 no-logo behavior.
    public Func<string, bool?> ArtExists { get; set; } = _ => false;

    // Default: the store service reports no artwork (spec 037), so fixed URLs are used.
    public Func<uint, SteamStoreArt?> StoreArt { get; set; } = _ => null;

    public ConcurrentQueue<List<uint>> StoreArtLookups { get; } = new();

    public ConcurrentQueue<string> ArtLookups { get; } = new();

    // Default: Steam store has no genres (pre-030 behavior). null = unknown.
    public Func<uint, IReadOnlyList<SteamStoreGenre>?> StoreGenres { get; set; } = _ => [];

    public ConcurrentQueue<uint> GenreLookups { get; } = new();

    // Default: Steam store knows no app types, so classification falls back to the name.
    public Func<uint, SteamStoreAppType?> StoreAppTypes { get; set; } = _ => null;

    public ConcurrentQueue<IReadOnlyList<uint>> AppTypeLookups { get; } = new();

    public void Reset()
    {
        _verifyResult = true;
        _ownedGames = [];
        LastVerifyResult = false;
        LastVerifyParameters = new Dictionary<string, string?>();
        BeforeVerify = null;
        ArtExists = _ => false;
        ArtLookups.Clear();
        StoreGenres = _ => [];
        GenreLookups.Clear();
        StoreAppTypes = _ => null;
        AppTypeLookups.Clear();
        StoreArt = _ => null;
        StoreArtLookups.Clear();
    }

    public Task<IReadOnlyDictionary<uint, SteamStoreArt>> GetStoreArtAsync(IReadOnlyList<uint> appIds, CancellationToken ct)
    {
        StoreArtLookups.Enqueue(appIds.ToList());
        IReadOnlyDictionary<uint, SteamStoreArt> result = appIds
            .Select(appId => (appId, art: StoreArt(appId)))
            .Where(x => x.art is not null)
            .ToDictionary(x => x.appId, x => x.art!);
        return Task.FromResult(result);
    }

    public Task<IReadOnlyDictionary<uint, SteamStoreAppType>> GetStoreAppTypesAsync(IReadOnlyList<uint> appIds, CancellationToken ct)
    {
        AppTypeLookups.Enqueue(appIds.ToList());
        IReadOnlyDictionary<uint, SteamStoreAppType> result = appIds
            .Select(appId => (appId, type: StoreAppTypes(appId)))
            .Where(x => x.type is not null)
            .ToDictionary(x => x.appId, x => x.type!.Value);
        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<SteamStoreGenre>?> GetStoreGenresAsync(uint appId, CancellationToken ct)
    {
        GenreLookups.Enqueue(appId);
        return Task.FromResult(StoreGenres(appId));
    }

    public async Task<bool> VerifyOpenIdAsync(IReadOnlyDictionary<string, string?> parameters, CancellationToken ct)
    {
        if (BeforeVerify is not null) await BeforeVerify(ct);
        LastVerifyParameters = new Dictionary<string, string?>(parameters);
        LastVerifyResult = _verifyResult;
        return _verifyResult;
    }

    public Task<bool?> SteamArtExistsAsync(string steamArtUrl, CancellationToken ct)
    {
        ArtLookups.Enqueue(steamArtUrl);
        return Task.FromResult(ArtExists(steamArtUrl));
    }

    public Task<IReadOnlyList<SteamOwnedGame>> GetOwnedGamesAsync(SteamOwnedGamesQuery query, CancellationToken ct)
    {
        IReadOnlyList<SteamOwnedGame> result = _ownedGames;
        if (query.AppIdsFilter is { Count: > 0 })
        {
            var filter = query.AppIdsFilter.ToHashSet();
            result = _ownedGames.Where(g => filter.Contains(g.SteamAppId)).ToList();
        }
        return Task.FromResult(result);
    }
}
