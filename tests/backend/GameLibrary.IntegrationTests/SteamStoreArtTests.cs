using GameLibrary.Core.Steam;

namespace GameLibrary.IntegrationTests;

public sealed class SteamStoreArtTests
{
    [Fact]
    public async Task Requests_fixed_store_browse_url_with_assets_and_no_key()
    {
        var handler = new SteamStoreGenresTests.StubHandler(_ => SteamStoreGenresTests.Json("""{"response":{"store_items":[]}}"""));

        await SteamStoreGenresTests.Create(handler).GetStoreArtAsync([3240220, 570], default);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://api.steampowered.com/IStoreBrowseService/GetItems/v1/", request.RequestUri!.GetLeftPart(UriPartial.Path));
        var input = Uri.UnescapeDataString(request.RequestUri.Query["?input_json=".Length..]);
        Assert.Equal("""{"ids":[{"appid":3240220},{"appid":570}],"context":{"language":"english","country_code":"US"},"data_request":{"include_assets":true}}""", input);
        Assert.DoesNotContain("key=", request.RequestUri.Query);
    }

    [Fact]
    public async Task Parses_hashed_asset_paths_header_and_parent()
    {
        const string body = """
            {"response":{"store_items":[
              {"appid":3240220,"success":1,"assets":{"asset_url_format":"steam/apps/3240220/9f8e7d6c/${FILENAME}?t=1733","library_capsule":"library_600x900.jpg","library_capsule_2x":"library_600x900_2x.jpg","header":"header.jpg"}},
              {"appid":570,"success":1,"assets":{"asset_url_format":"steam/apps/570/${FILENAME}","header":"header.jpg"}},
              {"appid":5198350,"success":1,"type":1,"related_items":{"parent_appid":570}},
              {"appid":42,"success":2}
            ]}}
            """;
        var art = await SteamStoreGenresTests.Create(new SteamStoreGenresTests.StubHandler(_ => SteamStoreGenresTests.Json(body)))
            .GetStoreArtAsync([3240220, 570, 5198350, 42], default);

        Assert.Equal(new SteamStoreArt(
            "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/3240220/9f8e7d6c/library_600x900_2x.jpg?t=1733",
            "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/3240220/9f8e7d6c/header.jpg?t=1733",
            null), art[3240220]);
        Assert.Equal(new SteamStoreArt(null, "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/570/header.jpg", null), art[570]);
        Assert.Equal(new SteamStoreArt(null, null, 570), art[5198350]);
        Assert.False(art.ContainsKey(42));
    }

    [Theory]
    [InlineData("steam/apps/999/${FILENAME}", "header.jpg")]
    [InlineData("https://evil.example/${FILENAME}", "header.jpg")]
    [InlineData("steam/apps/570/../999/${FILENAME}", "header.jpg")]
    [InlineData("steam/apps/570/${FILENAME}", "../x/header.jpg")]
    [InlineData("steam/apps/570/${FILENAME}", "header.exe")]
    [InlineData("steam/apps/570/${FILENAME}?x=//evil", "header.jpg")]
    public async Task Rejects_asset_urls_outside_the_apps_own_store_path(string format, string file)
    {
        var body = $$$"""{"response":{"store_items":[{"appid":570,"success":1,"assets":{"asset_url_format":"{{{format}}}","header":"{{{file}}}"}}]}}""";
        var art = await SteamStoreGenresTests.Create(new SteamStoreGenresTests.StubHandler(_ => SteamStoreGenresTests.Json(body)))
            .GetStoreArtAsync([570], default);
        Assert.Empty(art);
    }

    [Fact]
    public async Task Failures_and_malformed_payloads_are_empty()
    {
        Assert.Empty(await SteamStoreGenresTests.Create(new SteamStoreGenresTests.StubHandler(_ => SteamStoreGenresTests.Json("not json")))
            .GetStoreArtAsync([570], default));
        Assert.Empty(await SteamStoreGenresTests.Create(new SteamStoreGenresTests.StubHandler(_ => throw new HttpRequestException("down")))
            .GetStoreArtAsync([570], default));
        Assert.Empty(await SteamStoreGenresTests.Create(new SteamStoreGenresTests.StubHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.TooManyRequests)))
            .GetStoreArtAsync([570], default));
    }
}
