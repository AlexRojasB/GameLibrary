using System.Net;
using System.Text;
using GameLibrary.Api.Steam;
using GameLibrary.Core.Steam;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GameLibrary.IntegrationTests;

public sealed class SteamStoreGenresTests
{
    [Fact]
    public async Task Requests_fixed_store_url_and_parses_genres()
    {
        var handler = new StubHandler(_ => Json("""{"570":{"success":true,"data":{"genres":[{"id":"1","description":"Action"},{"id":"37","description":"Free to Play"}]}}}"""));

        var genres = await Create(handler).GetStoreGenresAsync(570, default);

        Assert.Equal([new SteamStoreGenre("1", "Action"), new SteamStoreGenre("37", "Free to Play")], genres);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://store.steampowered.com/api/appdetails?appids=570&filters=genres&l=english", request.RequestUri!.ToString());
    }

    [Theory]
    [InlineData("""{"570":{"success":false}}""")]
    [InlineData("""{"570":{"success":true,"data":[]}}""")]
    [InlineData("""{"570":{"success":true,"data":{}}}""")]
    public void Known_responses_without_genres_are_empty(string body)
    {
        Assert.Empty(SteamClient.ParseStoreGenres(Encoding.UTF8.GetBytes(body), 570)!);
    }

    [Theory]
    [InlineData("""null""")]
    [InlineData("""{}""")]
    [InlineData("""{"730":{"success":true,"data":{"genres":[]}}}""")]
    [InlineData("""{"570":{"data":{"genres":[]}}}""")]
    [InlineData("""{"570":{"success":true,"data":{"genres":"Action"}}}""")]
    [InlineData("""not json""")]
    public void Malformed_or_mismatched_responses_are_unknown(string body)
    {
        Assert.Null(SteamClient.ParseStoreGenres(Encoding.UTF8.GetBytes(body), 570));
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Found)]
    public async Task Non_ok_status_is_unknown(HttpStatusCode status)
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(status) { Content = new ByteArrayContent([]) });
        Assert.Null(await Create(handler).GetStoreGenresAsync(570, default));
    }

    [Fact]
    public async Task Network_failure_is_unknown()
    {
        Assert.Null(await Create(new StubHandler(_ => throw new HttpRequestException("down"))).GetStoreGenresAsync(570, default));
    }

    [Fact]
    public async Task Oversized_response_is_unknown()
    {
        var big = "{\"570\":{\"success\":true,\"data\":{\"genres\":[],\"pad\":\"" + new string('x', 70_000) + "\"}}}";
        Assert.Null(await Create(new StubHandler(_ => Json(big))).GetStoreGenresAsync(570, default));
    }

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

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
