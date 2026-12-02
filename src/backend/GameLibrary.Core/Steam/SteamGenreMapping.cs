using GameLibrary.Core.Games;

namespace GameLibrary.Core.Steam;

/// <summary>A genre as the Steam store <c>appdetails</c> endpoint returns it.</summary>
public sealed record SteamStoreGenre(string? Id, string? Description);

/// <summary>
/// Maps Steam store genres to the approved, immutable <see cref="GenresCatalog"/> (spec 030).
/// Only Steam genres that mean the same thing as a catalog genre are mapped. Steam's
/// non-genre labels (Indie, Casual, Free to Play, Early Access, Massively Multiplayer)
/// and anything unknown are ignored, so a game is never given a genre that was guessed.
/// A game whose Steam genres all fall outside the map gets no genres, not "Other".
/// </summary>
public static class SteamGenreMapping
{
    // Steam store genre ids are stable and language independent; prefer them.
    private static readonly IReadOnlyDictionary<string, string> CatalogNameBySteamId = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["1"] = "Action",
        ["2"] = "Strategy",
        ["3"] = "RPG",
        ["9"] = "Racing",
        ["18"] = "Sports",
        ["25"] = "Adventure",
        ["28"] = "Simulation",
    };

    // Fallback by the English description (the client asks for l=english) when an id is
    // missing or not recognized. Ignored labels are listed only to document the decision.
    private static readonly IReadOnlyDictionary<string, string> CatalogNameBySteamDescription = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Action"] = "Action",
        ["Strategy"] = "Strategy",
        ["RPG"] = "RPG",
        ["Racing"] = "Racing",
        ["Sports"] = "Sports",
        ["Adventure"] = "Adventure",
        ["Simulation"] = "Simulation",
    };

    public static IReadOnlySet<string> IgnoredSteamGenres { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Indie", "Casual", "Free to Play", "Free To Play", "Early Access", "Massively Multiplayer",
    };

    private static readonly IReadOnlyDictionary<string, Guid> CatalogIdByName =
        GenresCatalog.All.ToDictionary(g => g.Name, g => g.Id, StringComparer.Ordinal);

    /// <summary>Catalog genre ids for the given Steam genres, distinct, in catalog order.</summary>
    public static IReadOnlyList<Guid> MapToCatalogGenreIds(IEnumerable<SteamStoreGenre> steamGenres)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var genre in steamGenres)
        {
            var id = genre.Id?.Trim();
            var description = genre.Description?.Trim();
            if (!string.IsNullOrEmpty(id) && CatalogNameBySteamId.TryGetValue(id, out var byId))
            {
                names.Add(byId);
            }
            else if (!string.IsNullOrEmpty(description)
                && CatalogNameBySteamDescription.TryGetValue(description, out var byDescription))
            {
                names.Add(byDescription);
            }
        }

        return GenresCatalog.All.Where(g => names.Contains(g.Name)).Select(g => CatalogIdByName[g.Name]).ToList();
    }
}
