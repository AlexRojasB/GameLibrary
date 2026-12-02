using System.Text.RegularExpressions;

namespace GameLibrary.Core.Steam;

// Feature 029: Steam store artwork addressed by AppID. The portrait library capsule
// (2:3, 600x900) matches the app's cover frame; header.jpg is the fallback that
// virtually every store app has. Both live on Steam's public store asset CDN.
public static partial class SteamCoverArt
{
    public const string CdnBase = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/";

    public static string PortraitUrl(uint steamAppId) => $"{CdnBase}{steamAppId}/library_600x900_2x.jpg";

    public static string HeaderUrl(uint steamAppId) => $"{CdnBase}{steamAppId}/header.jpg";

    public static bool IsSteamArtUrl(string url) =>
        url.StartsWith(CdnBase, StringComparison.Ordinal);

    // Feature 011 built covers from the owned-games img_logo_url hash. Only that exact
    // shape for the same AppID is treated as Steam-provided and eligible for upgrade.
    public static bool IsLegacyLogoUrl(string? url, uint steamAppId)
    {
        if (url is null) return false;
        var match = LegacyLogoPattern().Match(url);
        return match.Success && match.Groups[1].Value == steamAppId.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    public const string LegacyLogoPrefix = "https://cdn.akamai.steamstatic.com/steam/apps/";

    [GeneratedRegex("^https://cdn\\.akamai\\.steamstatic\\.com/steam/apps/([0-9]+)/[0-9a-f]{40}\\.jpg$")]
    private static partial Regex LegacyLogoPattern();
}
