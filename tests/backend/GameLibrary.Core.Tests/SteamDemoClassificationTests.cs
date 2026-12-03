using GameLibrary.Core.Steam;

namespace GameLibrary.Core.Tests;

public sealed class SteamDemoClassificationTests
{
    [Theory]
    [InlineData("Tavernia Demo")]
    [InlineData("Foo (Demo)")]
    [InlineData("Foo - Demo Version")]
    [InlineData("DEMO: Foo")]
    [InlineData("Foo_demo")]
    public void Name_fallback_detects_the_word_demo(string name) =>
        Assert.True(SteamDemoClassification.NameLooksLikeDemo(name));

    [Theory]
    [InlineData("Demolition Crew")]
    [InlineData("Demon's Souls")]
    [InlineData("Democracy 4")]
    [InlineData("Pandemonium")]
    [InlineData("Dota 2")]
    public void Name_fallback_keeps_words_that_only_contain_demo(string name) =>
        Assert.False(SteamDemoClassification.NameLooksLikeDemo(name));

    [Fact]
    public void Store_metadata_wins_over_the_name()
    {
        var types = new Dictionary<uint, SteamStoreAppType> { [1] = SteamStoreAppType.NotDemo, [2] = SteamStoreAppType.Demo };

        Assert.False(SteamDemoClassification.IsDemo(1, "Puzzle Box Demo", types));
        Assert.True(SteamDemoClassification.IsDemo(2, "Starfall Trial", types));
        Assert.True(SteamDemoClassification.IsDemo(3, "Unknown Demo", types));
        Assert.False(SteamDemoClassification.IsDemo(3, "Unknown Game", types));
    }
}
