using System.Text.RegularExpressions;

namespace GameLibrary.Core.Steam;

// Feature 032 (GL-19): what Steam's store says an AppID is. Only the demo/not-demo
// distinction matters to the Library; every other store type is a regular app.
public enum SteamStoreAppType
{
    Demo,
    NotDemo,
}

// Feature 032 (GL-19): demos are excluded from Steam import unless the owner explicitly
// asks for them. Steam store metadata decides when it is known; when the store lookup
// fails or Steam does not know the app, the name decides. The fallback only ever
// hides an app behind the explicit "Include demos" option, never deletes or drops it.
public static partial class SteamDemoClassification
{
    public static bool IsDemo(uint steamAppId, string name, IReadOnlyDictionary<uint, SteamStoreAppType> storeTypes) =>
        storeTypes.TryGetValue(steamAppId, out var type)
            ? type == SteamStoreAppType.Demo
            : NameLooksLikeDemo(name);

    // "Tavernia Demo", "Foo (Demo)", "Foo - Demo Version", "DEMO: Foo". The word boundary
    // keeps "Demolition", "Demon's Souls" and "Democracy" as games.
    public static bool NameLooksLikeDemo(string name) => DemoWord().IsMatch(name);

    [GeneratedRegex(@"(?<![\p{L}\p{N}])demo(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DemoWord();
}
