using System.Net;
using GameLibrary.Api.Steam;
using GameLibrary.Core.Steam;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GameLibrary.IntegrationTests;

public sealed class SteamArtLookupTests
{
    [Theory]
    [InlineData(HttpStatusCode.OK, "image/jpeg", true)]
    [InlineData(HttpStatusCode.OK, "text/html", false)]
    [InlineData(HttpStatusCode.NotFound, null, false)]
    [InlineData(HttpStatusCode.Forbidden, null, false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, null, null)]
    [InlineData(HttpStatusCode.Found, null, null)]
    public async Task Head_status_maps_to_exists_missing_or_unknown(HttpStatusCode status, string? contentType, bool? expected)
    {
        var handler = new StubHandler(_ =>
        {
            var response = new HttpResponseMessage(status) { Content = new ByteArrayContent([]) };
            if (contentType is not null) response.Content.Headers.ContentType = new(contentType);
            return response;
        });
        var client = Create(handler);

        Assert.Equal(expected, await client.SteamArtExistsAsync(SteamCoverArt.PortraitUrl(570), default));
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Head, request.Method);
        Assert.Equal(SteamCoverArt.PortraitUrl(570), request.RequestUri!.ToString());
    }

    [Fact]
    public async Task Network_failure_is_unknown()
    {
        var client = Create(new StubHandler(_ => throw new HttpRequestException("down")));
        Assert.Null(await client.SteamArtExistsAsync(SteamCoverArt.HeaderUrl(570), default));
    }

    [Fact]
    public async Task Rejects_urls_outside_the_steam_store_asset_cdn()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            Create(handler).SteamArtExistsAsync("https://example.com/steam/apps/570/header.jpg", default));
        Assert.Empty(handler.Requests);
    }

    private static SteamClient Create(HttpMessageHandler handler) =>
        new(new HttpClient(handler), new StaticOptions(), NullLogger<SteamClient>.Instance);

    private sealed class StaticOptions : IOptionsMonitor<SteamOptions>
    {
        public SteamOptions CurrentValue { get; } = new();
        public SteamOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<SteamOptions, string?> listener) => null;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }
}
