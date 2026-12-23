using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace GameLibrary.IntegrationTests;

/// <summary>
/// Test factory for the BoardGames feature, mirroring <see cref="VideoGameTestFactory"/>.
/// It points the API-under-test at a real PostgreSQL test database and
/// post-configures the Bearer JWT options to validate against the deterministic
/// symmetric test key, so authorization behavior is tested offline.
/// </summary>
public sealed class BoardGameTestFactory : WebApplicationFactory<Program>
{
    /// <summary>
    /// Real PostgreSQL connection string for the integration test database,
    /// read from the <c>ConnectionStrings__Test</c> environment variable.
    /// </summary>
    public string ConnectionString =>
        Environment.GetEnvironmentVariable("ConnectionStrings__Test")
        ?? throw new InvalidOperationException(
            "ConnectionStrings__Test must be configured to a real PostgreSQL database to run these integration tests.");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);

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
        });
    }
}