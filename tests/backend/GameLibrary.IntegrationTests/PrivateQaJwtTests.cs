using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;

namespace GameLibrary.IntegrationTests;

public sealed class PrivateQaJwtTests
{
    [Theory]
    [InlineData("valid", HttpStatusCode.OK)]
    [InlineData("rotated-key", HttpStatusCode.OK)]
    [InlineData("unknown-key", HttpStatusCode.Unauthorized)]
    [InlineData("wrong-issuer", HttpStatusCode.Unauthorized)]
    [InlineData("wrong-audience", HttpStatusCode.Unauthorized)]
    [InlineData("expired", HttpStatusCode.Unauthorized)]
    [InlineData("wrong-signature", HttpStatusCode.Unauthorized)]
    [InlineData("tampered", HttpStatusCode.Unauthorized)]
    [InlineData("missing-sub", HttpStatusCode.Unauthorized)]
    [InlineData("hs256-with-public-key", HttpStatusCode.Unauthorized)]
    [InlineData("alg-none", HttpStatusCode.Unauthorized)]
    public async Task Production_QA_uses_real_Ed25519_validation_with_only_the_JWKS_download_substituted(string scenario, HttpStatusCode expected)
    {
        var random = new SecureRandom();
        var signer = new Ed25519PrivateKeyParameters(random);
        var other = new Ed25519PrivateKeyParameters(random);
        await using var factory = new PrivateQaJwtFactory(scenario == "rotated-key"
            ? [Jwks("old-key", other), Jwks("synthetic-qa-key", signer)]
            : [Jwks("synthetic-qa-key", signer)]);
        using var client = factory.CreateClient();

        var claims = new Dictionary<string, object>
        {
            ["iss"] = scenario == "wrong-issuer" ? "https://other.invalid" : PrivateQaJwtFactory.Origin,
            ["aud"] = scenario == "wrong-audience" ? "other" : PrivateQaJwtFactory.Origin,
            ["iat"] = DateTimeOffset.UtcNow.AddHours(-2).ToUnixTimeSeconds(),
            ["exp"] = DateTimeOffset.UtcNow.AddMinutes(scenario == "expired" ? -60 : 5).ToUnixTimeSeconds(),
        };
        if (scenario != "missing-sub") claims["sub"] = "synthetic-qa-user";
        var algorithm = scenario switch { "hs256-with-public-key" => "HS256", "alg-none" => "none", _ => "EdDSA" };
        var kid = scenario == "unknown-key" ? "never-published" : "synthetic-qa-key";
        var content = Encode(new { alg = algorithm, typ = "JWT", kid }) + "." + Encode(claims);
        var signature = scenario switch
        {
            "hs256-with-public-key" => System.Security.Cryptography.HMACSHA256.HashData(
                signer.GeneratePublicKey().GetEncoded(), Encoding.ASCII.GetBytes(content)),
            "alg-none" => [],
            "wrong-signature" or "unknown-key" => Sign(other, content),
            _ => Sign(signer, content),
        };
        if (scenario == "tampered")
        {
            claims["sub"] = "another-user";
            content = content[..(content.IndexOf('.') + 1)] + Encode(claims);
        }

        using var response = await Send(client, content + "." + Base64UrlEncoder.Encode(signature));
        if (scenario == "rotated-key")
        {
            // The first token naming an unknown key triggers the refresh; the next one succeeds.
            for (var attempt = 0; attempt < 50 && factory.JwksDownloads < 2; attempt++) await Task.Delay(100);
            using var retried = await Send(client, content + "." + Base64UrlEncoder.Encode(signature));
            Assert.Equal(expected, retried.StatusCode);
        }
        else Assert.Equal(expected, response.StatusCode);
        Assert.Equal(0, factory.DatabaseCalls);
        Assert.Equal(0, factory.StorageResolutions);
    }

    private static async Task<HttpResponseMessage> Send(HttpClient client, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/auth/me");
        request.Headers.Authorization = new("Bearer", token);
        return await client.SendAsync(request);
    }

    private static string Encode(object value) => Base64UrlEncoder.Encode(JsonSerializer.Serialize(value));

    private static byte[] Sign(Ed25519PrivateKeyParameters key, string content)
    {
        var signer = new Ed25519Signer();
        signer.Init(true, key);
        var bytes = Encoding.ASCII.GetBytes(content);
        signer.BlockUpdate(bytes, 0, bytes.Length);
        return signer.GenerateSignature();
    }

    // Includes keys the API must ignore rather than fail on.
    private static string Jwks(string kid, Ed25519PrivateKeyParameters key) => JsonSerializer.Serialize(new
    {
        keys = new object[]
        {
            new { kty = "OKP", crv = "X25519", kid = "not-a-signing-key", x = "AAAA" },
            new { kty = "OKP", crv = "Ed25519", kid = "malformed", x = "AAAA" },
            new { kty = "OKP", crv = "Ed25519", alg = "EdDSA", kid, x = Base64UrlEncoder.Encode(key.GeneratePublicKey().GetEncoded()) },
        },
    });

    [Theory]
    [InlineData("https://qa-web.example.invalid", true)]
    [InlineData("https://other.example.invalid", false)]
    public async Task Production_QA_CORS_only_allows_the_exact_frontend_origin(string origin, bool allowed)
    {
        await using var factory = new PrivateQaJwtFactory([]);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/video-games");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        using var response = await client.SendAsync(request);
        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Origin"));
        if (allowed) Assert.Equal(origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
        Assert.Equal(0, factory.DatabaseCalls);
    }
}

internal sealed class PrivateQaJwtFactory(string[] jwksDocuments) : PrivateQaCleanupFactory
{
    internal const string Origin = "https://auth.example.invalid";
    private int _downloads;
    internal int JwksDownloads => Volatile.Read(ref _downloads);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("AllowedOrigins:0", "https://qa-web.example.invalid");
        builder.ConfigureTestServices(services => services.PostConfigure<JwtBearerOptions>("Bearer", options =>
        {
            // Only the download is synthetic. Do not replace validation parameters, the key
            // parser, authentication handlers or the Production environment's E2E safety guard.
            var configured = Assert.IsType<ConfigurationManager<OpenIdConnectConfiguration>>(options.ConfigurationManager);
            options.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                configured.MetadataAddress, Api.Auth.NeonAuth.KeyRetriever, new Documents(this))
            {
                RefreshInterval = TimeSpan.FromSeconds(1),
            };
        }));
    }

    private sealed class Documents(PrivateQaJwtFactory owner) : IDocumentRetriever
    {
        public Task<string> GetDocumentAsync(string address, CancellationToken cancel)
        {
            Assert.Equal(NeonAuthTestEnvironment.BaseUrl + "/.well-known/jwks.json", address);
            return Task.FromResult(owner.Document(Interlocked.Increment(ref owner._downloads)));
        }
    }

    private string Document(int download) => jwksDocuments[Math.Min(download, jwksDocuments.Length) - 1];
}
