using GameLibrary.Core.Steam;

namespace GameLibrary.Core.Tests;

public class SteamCoverArtTests
{
    [Fact]
    public void Builds_portrait_and_header_urls_by_app_id()
    {
        Assert.Equal("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/570/library_600x900_2x.jpg",
            SteamCoverArt.PortraitUrl(570));
        Assert.Equal("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/570/header.jpg",
            SteamCoverArt.HeaderUrl(570));
        Assert.True(SteamCoverArt.IsSteamArtUrl(SteamCoverArt.PortraitUrl(570)));
        Assert.False(SteamCoverArt.IsSteamArtUrl("https://example.com/570/header.jpg"));
    }

    [Theory]
    [InlineData("https://cdn.akamai.steamstatic.com/steam/apps/570/0123456789abcdef0123456789abcdef01234567.jpg", 570u, true)]
    [InlineData("https://cdn.akamai.steamstatic.com/steam/apps/570/0123456789abcdef0123456789abcdef01234567.jpg", 571u, false)]
    [InlineData("https://cdn.akamai.steamstatic.com/steam/apps/570/header.jpg", 570u, false)]
    [InlineData("https://cdn.akamai.steamstatic.com/steam/apps/570/0123456789abcdef0123456789abcdef01234567.jpg?x=1", 570u, false)]
    [InlineData("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/570/library_600x900_2x.jpg", 570u, false)]
    [InlineData("https://manual.example/cover.jpg", 570u, false)]
    [InlineData(null, 570u, false)]
    public void Recognizes_only_the_feature_011_logo_url_for_the_same_app(string? url, uint appId, bool expected) =>
        Assert.Equal(expected, SteamCoverArt.IsLegacyLogoUrl(url, appId));

    [Fact]
    public void Builds_store_asset_urls_only_for_the_same_app()
    {
        Assert.Equal("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/570/ab/header.jpg?t=1",
            SteamCoverArt.FromStoreAsset(570, "steam/apps/570/ab/${FILENAME}?t=1", "header.jpg"));
        Assert.Null(SteamCoverArt.FromStoreAsset(571, "steam/apps/570/${FILENAME}", "header.jpg"));
        Assert.Null(SteamCoverArt.FromStoreAsset(570, null, "header.jpg"));
        Assert.Null(SteamCoverArt.FromStoreAsset(570, "steam/apps/570/${FILENAME}", null));
    }
}
