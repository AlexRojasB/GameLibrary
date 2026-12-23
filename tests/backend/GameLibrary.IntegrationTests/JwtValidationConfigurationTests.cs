using GameLibrary.Api.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace GameLibrary.IntegrationTests;

/// <summary>
/// Verifies the production Neon Auth JWT validation configuration on the unmodified host
/// without a live network call.
/// </summary>
public class JwtValidationConfigurationTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public void BearerOptions_UseNeonKeysAndFullValidation()
    {
        var options = factory.Services
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);

        var keys = Assert.IsType<ConfigurationManager<OpenIdConnectConfiguration>>(options.ConfigurationManager);
        Assert.Equal(NeonAuthTestEnvironment.BaseUrl + "/.well-known/jwks.json", keys.MetadataAddress);
        Assert.Equal("https://auth.example.invalid", options.TokenValidationParameters.ValidIssuer);
        Assert.Equal("https://auth.example.invalid", options.TokenValidationParameters.ValidAudience);
        Assert.False(options.MapInboundClaims);
        Assert.True(options.TokenValidationParameters.ValidateIssuer);
        Assert.True(options.TokenValidationParameters.ValidateAudience);
        Assert.True(options.TokenValidationParameters.ValidateLifetime);
        Assert.Equal(["EdDSA"], options.TokenValidationParameters.ValidAlgorithms);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("auth.example.invalid/neondb/auth")]
    [InlineData("http://auth.example.invalid/neondb/auth")]
    [InlineData("https://user:password@auth.example.invalid/neondb/auth")]
    [InlineData("https://auth.example.invalid/neondb/auth?key=value")]
    public void Missing_or_unsafe_Auth_URL_fails_at_startup(string? value)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [NeonAuth.BaseUrlSetting] = value }).Build();
        var error = Assert.Throws<InvalidOperationException>(() => NeonAuth.Configure(new JwtBearerOptions(), configuration));
        Assert.Contains(NeonAuth.BaseUrlSetting, error.Message);
    }
}
