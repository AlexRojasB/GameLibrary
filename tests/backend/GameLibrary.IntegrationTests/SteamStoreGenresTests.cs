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

    internal static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    internal static SteamClient Create(HttpMessageHandler handler) =>
        new(new HttpClient(handler), new StaticOptions(), NullLogger<SteamClient>.Instance);

    private sealed class StaticOptions : IOptionsMonitor<SteamOptions>
    {
        public SteamOptions CurrentValue { get; } = new();
        public SteamOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<SteamOptions, string?> listener) => null;
    }

    internal sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }
}

public sealed class SteamStoreAppTypesTests
{
    [Fact]
    public async Task Requests_fixed_store_browse_url_with_only_appids()
    {
        var handler = new SteamStoreGenresTests.StubHandler(_ => SteamStoreGenresTests.Json("""{"response":{"store_items":[]}}"""));

        await SteamStoreGenresTests.Create(handler).GetStoreAppTypesAsync([5198350, 570], default);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.steampowered.com/IStoreBrowseService/GetItems/v1/", request.RequestUri!.GetLeftPart(UriPartial.Path));
        var input = Uri.UnescapeDataString(request.RequestUri.Query["?input_json=".Length..]);
        Assert.Equal("""{"ids":[{"appid":5198350},{"appid":570}],"context":{"language":"english","country_code":"US"},"data_request":{}}""", input);
        Assert.DoesNotContain("key=", request.RequestUri.Query);
    }

    [Fact]
    public void Parses_demo_and_other_types_and_skips_unknown_items()
    {
        var body = """
            {"response":{"store_items":[
              {"appid":5198350,"success":1,"type":1,"name":"Tavernia Demo"},
              {"appid":1091500,"success":1,"type":0},
              {"appid":4,"success":1,"type":4},
              {"appid":5,"success":1},
              {"id":999,"appid":0,"success":15},
              {"appid":6,"success":15,"type":1},
              "junk"
            ]}}
            """;

        var types = SteamClient.ParseStoreAppTypes(Encoding.UTF8.GetBytes(body));

        Assert.Equal(new Dictionary<uint, SteamStoreAppType>
        {
            [5198350] = SteamStoreAppType.Demo,
            [1091500] = SteamStoreAppType.NotDemo,
            [4] = SteamStoreAppType.NotDemo,
        }, types);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"response":{}}""")]
    [InlineData("""{"response":{"store_items":{}}}""")]
    public void Malformed_payloads_are_unknown(string body)
    {
        Assert.Empty(SteamClient.ParseStoreAppTypes(Encoding.UTF8.GetBytes(body)));
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Non_ok_status_and_network_failures_are_unknown(HttpStatusCode status)
    {
        var handler = new SteamStoreGenresTests.StubHandler(_ => new HttpResponseMessage(status) { Content = new ByteArrayContent([]) });
        Assert.Empty(await SteamStoreGenresTests.Create(handler).GetStoreAppTypesAsync([570], default));
        var failing = new SteamStoreGenresTests.StubHandler(_ => throw new HttpRequestException("down"));
        Assert.Empty(await SteamStoreGenresTests.Create(failing).GetStoreAppTypesAsync([570], default));
    }
}
