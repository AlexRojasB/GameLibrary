using GameLibrary.Core.Games;
using GameLibrary.Core.Steam;

namespace GameLibrary.Core.Tests;

public sealed class SteamGenreMappingTests
{
    private static Guid Catalog(string name) => GenresCatalog.All.Single(g => g.Name == name).Id;

    [Theory]
    [InlineData("1", "Action", "Action")]
    [InlineData("2", "Strategy", "Strategy")]
    [InlineData("3", "RPG", "RPG")]
    [InlineData("9", "Racing", "Racing")]
    [InlineData("18", "Sports", "Sports")]
    [InlineData("25", "Adventure", "Adventure")]
    [InlineData("28", "Simulation", "Simulation")]
    public void Maps_equivalent_steam_genres_by_id(string id, string description, string catalogName)
    {
        Assert.Equal([Catalog(catalogName)], SteamGenreMapping.MapToCatalogGenreIds([new(id, description)]));
    }

    [Theory]
    [InlineData("4", "Casual")]
    [InlineData("23", "Indie")]
    [InlineData("29", "Massively Multiplayer")]
    [InlineData("37", "Free to Play")]
    [InlineData("70", "Early Access")]
    [InlineData("57", "Utilities")]
    [InlineData("999", "Brand new label")]
    [InlineData(null, null)]
    [InlineData("", "  ")]
    public void Ignores_non_genre_ambiguous_and_unknown_labels(string? id, string? description)
    {
        Assert.Empty(SteamGenreMapping.MapToCatalogGenreIds([new(id, description)]));
    }

    [Fact]
    public void Falls_back_to_english_description_when_id_is_missing_or_unknown()
    {
        Assert.Equal([Catalog("Adventure")], SteamGenreMapping.MapToCatalogGenreIds([new(null, "adventure")]));
        Assert.Equal([Catalog("RPG")], SteamGenreMapping.MapToCatalogGenreIds([new("12345", "RPG")]));
    }

    [Fact]
    public void Id_wins_over_a_conflicting_description()
    {
        Assert.Equal([Catalog("Action")], SteamGenreMapping.MapToCatalogGenreIds([new("1", "Racing")]));
    }

    [Fact]
    public void Result_is_distinct_and_in_catalog_order_never_other()
    {
        var result = SteamGenreMapping.MapToCatalogGenreIds(
            [new("28", "Simulation"), new("1", "Action"), new(null, "Action"), new("23", "Indie")]);

        Assert.Equal([Catalog("Action"), Catalog("Simulation")], result);
        Assert.DoesNotContain(Catalog("Other"), result);
    }
}
