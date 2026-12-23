using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace GameLibrary.Api.Auth;

/// <summary>
/// Validates access tokens issued by Neon Auth (managed Better Auth). Neon publishes a
/// JWKS document but no OpenID Connect metadata, and signs with Ed25519, which
/// Microsoft.IdentityModel does not implement (see <see cref="Ed25519SecurityKey"/>).
/// </summary>
internal static class NeonAuth
{
    internal const string BaseUrlSetting = "Authentication:NeonAuthBaseUrl";
    internal static readonly IConfigurationRetriever<OpenIdConnectConfiguration> KeyRetriever = new JwksRetriever();

    internal static void Configure(JwtBearerOptions options, IConfiguration configuration)
    {
        var baseUrl = ReadBaseUrl(configuration);
        // Neon sets both claims to the origin of the Auth URL, without its path.
        var origin = new Uri(baseUrl).GetLeftPart(UriPartial.Authority);
        options.TokenValidationParameters.ValidIssuer = origin;
        options.TokenValidationParameters.ValidAudience = origin;
        options.TokenValidationParameters.ValidAlgorithms = [Ed25519SecurityKey.EdDsa];
        // The handler refreshes the keys itself when a token names an unknown one.
        options.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
            baseUrl + "/.well-known/jwks.json", KeyRetriever, new HttpDocumentRetriever { RequireHttps = true });
    }

    private static string ReadBaseUrl(IConfiguration configuration)
    {
        var value = configuration[BaseUrlSetting]?.TrimEnd('/');
        // Fail at startup: a host that rejects every token must not replace a healthy one.
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidOperationException($"{BaseUrlSetting} must be the HTTPS Auth URL of the Neon branch.");
        return value!;
    }

    private sealed class JwksRetriever : IConfigurationRetriever<OpenIdConnectConfiguration>
    {
        public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(
            string address, IDocumentRetriever retriever, CancellationToken cancel)
        {
            var configuration = new OpenIdConnectConfiguration();
            foreach (var key in new JsonWebKeySet(await retriever.GetDocumentAsync(address, cancel)).Keys)
                if (Ed25519SecurityKey.TryCreate(key) is { } ed25519)
                    configuration.SigningKeys.Add(ed25519);
            // Throwing keeps the last known good keys instead of replacing them with none.
            if (configuration.SigningKeys.Count == 0)
                throw new InvalidOperationException("Neon Auth published no usable Ed25519 signing key.");
            return configuration;
        }
    }
}
