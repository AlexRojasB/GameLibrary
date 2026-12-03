using System.Net.Http.Json;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GameLibrary.Core.Steam;
using Microsoft.Extensions.Options;

namespace GameLibrary.Api.Steam;

public sealed class SteamClient : ISteamClient
{
    public static HttpMessageHandler CreateHttpMessageHandler() => new SocketsHttpHandler
    {
        AllowAutoRedirect = false, UseCookies = false,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
        ActivityHeadersPropagator = null,
    };
    private readonly HttpClient _http;
    private readonly IOptionsMonitor<SteamOptions> _options;
    private readonly ILogger<SteamClient> _logger;

    public SteamClient(HttpClient http, IOptionsMonitor<SteamOptions> options, ILogger<SteamClient> logger)
    {
        _http = http;
        _options = options;
        _logger = logger;
    }

    public async Task<bool> VerifyOpenIdAsync(IReadOnlyDictionary<string, string?> parameters, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!options.LinkAvailable() || options.OpenIdVerifyUrl != SteamLinkConfiguration.Provider
            || options.OpenIdProviderUrl != SteamLinkConfiguration.Provider)
        {
            throw new SteamIntegrationNotConfiguredException();
        }

        var form = parameters
            .Where(p => p.Key.StartsWith("openid.", StringComparison.Ordinal))
            .ToDictionary(p => p.Key, p => p.Value ?? string.Empty);
        form["openid.mode"] = "check_authentication";

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 1, 30)));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, SteamLinkConfiguration.Provider)
            { Content = new FormUrlEncodedContent(form) };
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                _logger.LogWarning("Steam OpenID verification returned non-success status {StatusCode}.", (int)response.StatusCode);
                return false;
            }

            if (response.Content.Headers.ContentLength > 8192) return false;
            await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
            var bytes = new byte[8193]; var count = 0;
            while (count < bytes.Length)
            {
                var read = await stream.ReadAsync(bytes.AsMemory(count), deadline.Token);
                if (read == 0) break;
                count += read;
            }
            if (count > 8192) return false;
            return ValidDirectResponse(new UTF8Encoding(false, true).GetString(bytes, 0, count));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new SteamProviderTimeoutException();
        }
        catch (HttpRequestException)
        {
            _logger.LogWarning("Steam OpenID verification request failed.");
            return false;
        }
        catch (Exception error) when (error is DecoderFallbackException or IOException)
        {
            _logger.LogWarning("Steam OpenID verification response could not be read.");
            return false;
        }
    }

    internal static bool ValidDirectResponse(string body)
    {
        if (!body.EndsWith('\n')) return false; // Do not accept a truncated final key/value line.
        var lines = body.Split('\n');
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var item in lines[..^1])
        {
            var line = item.EndsWith('\r') ? item[..^1] : item;
            var colon = line.IndexOf(':');
            if (colon < 1 || line.Any(char.IsControl)) return false;
            var key = line[..colon]; var value = line[(colon + 1)..];
            if (key is not ("ns" or "is_valid" or "invalidate_handle") || value.Length == 0 || !values.TryAdd(key, value)) return false;
        }
        return values.GetValueOrDefault("ns") == SteamIntegrationRules.OpenIdNamespace
            && values.GetValueOrDefault("is_valid") == "true";
    }

    public async Task<bool?> SteamArtExistsAsync(string steamArtUrl, CancellationToken ct)
    {
        // Only fixed Steam store-asset URLs built by Core; never a caller-supplied host.
        if (!SteamCoverArt.IsSteamArtUrl(steamArtUrl) || !Uri.TryCreate(steamArtUrl, UriKind.Absolute, out var uri))
            throw new ArgumentException("Not a Steam store asset URL.", nameof(steamArtUrl));

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, uri);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.StatusCode == HttpStatusCode.OK)
                return response.Content.Headers.ContentType?.MediaType?.StartsWith("image/", StringComparison.Ordinal) == true;
            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden or HttpStatusCode.Gone)
                return false;

            _logger.LogInformation("Steam artwork lookup returned status {StatusCode}.", (int)response.StatusCode);
            return null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    // Fixed public Steam store host; the AppID is the only caller-supplied part (spec 030).
    internal const string StoreAppDetailsUrl = "https://store.steampowered.com/api/appdetails";
    private const int MaxStoreDetailsBytes = 64 * 1024;

    internal static Uri BuildStoreGenresUri(uint appId) =>
        new($"{StoreAppDetailsUrl}?appids={appId}&filters=genres&l=english");

    public async Task<IReadOnlyList<SteamStoreGenre>?> GetStoreGenresAsync(uint appId, CancellationToken ct)
    {
        if (appId < 1) throw new ArgumentOutOfRangeException(nameof(appId));
        try
        {
            using var response = await _http.GetAsync(BuildStoreGenresUri(appId), HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                _logger.LogInformation("Steam store genre lookup returned status {StatusCode}.", (int)response.StatusCode);
                return null;
            }
            if (response.Content.Headers.ContentLength > MaxStoreDetailsBytes) return null;

            var bytes = await response.Content.ReadAsByteArrayAsync(ct);
            if (bytes.Length > MaxStoreDetailsBytes) return null;
            return ParseStoreGenres(bytes, appId);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    // {"<appId>":{"success":true,"data":{"genres":[{"id":"1","description":"Action"}]}}}
    // success:false (no store page) and data without genres are known-empty; anything else unknown.
    internal static IReadOnlyList<SteamStoreGenre>? ParseStoreGenres(ReadOnlySpan<byte> json, uint appId)
    {
        try
        {
            using var document = JsonDocument.Parse(json.ToArray());
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty(appId.ToString(System.Globalization.CultureInfo.InvariantCulture), out var app)
                || app.ValueKind != JsonValueKind.Object
                || !app.TryGetProperty("success", out var success)
                || success.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                return null;
            if (success.ValueKind == JsonValueKind.False) return [];
            if (!app.TryGetProperty("data", out var data)) return [];
            // Steam answers "data": [] when the filtered fields are all absent.
            if (data.ValueKind == JsonValueKind.Array) return data.GetArrayLength() == 0 ? [] : null;
            if (data.ValueKind != JsonValueKind.Object) return null;
            if (!data.TryGetProperty("genres", out var genres)) return [];
            if (genres.ValueKind != JsonValueKind.Array) return null;

            var result = new List<SteamStoreGenre>();
            foreach (var genre in genres.EnumerateArray())
            {
                if (genre.ValueKind != JsonValueKind.Object) continue;
                result.Add(new SteamStoreGenre(ReadText(genre, "id"), ReadText(genre, "description")));
            }
            return result;
        }
        catch (JsonException)
        {
            return null;
        }

        static string? ReadText(JsonElement element, string name) =>
            !element.TryGetProperty(name, out var value) ? null
            : value.ValueKind == JsonValueKind.String ? value.GetString()
            : value.ValueKind == JsonValueKind.Number ? value.GetRawText()
            : null;
    }

    // Fixed public Steam store service; only AppIDs are caller-supplied (spec 034). No key.
    internal const string StoreBrowseItemsUrl = "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/";
    private const int MaxStoreItemsBytes = 1024 * 1024;
    private const int StoreAppTypeDemo = 1;

    internal static Uri BuildStoreItemsUri(IReadOnlyList<uint> appIds)
    {
        var input = new
        {
            ids = appIds.Select(appId => new { appid = appId }),
            context = new { language = "english", country_code = "US" },
            data_request = new { },
        };
        return new($"{StoreBrowseItemsUrl}?input_json={Uri.EscapeDataString(JsonSerializer.Serialize(input))}");
    }

    public async Task<IReadOnlyDictionary<uint, SteamStoreAppType>> GetStoreAppTypesAsync(IReadOnlyList<uint> appIds, CancellationToken ct)
    {
        if (appIds.Count == 0 || appIds.Any(id => id < 1)) throw new ArgumentOutOfRangeException(nameof(appIds));
        try
        {
            using var response = await _http.GetAsync(BuildStoreItemsUri(appIds), HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                _logger.LogInformation("Steam store type lookup returned status {StatusCode}.", (int)response.StatusCode);
                return new Dictionary<uint, SteamStoreAppType>();
            }
            if (response.Content.Headers.ContentLength > MaxStoreItemsBytes) return new Dictionary<uint, SteamStoreAppType>();

            var bytes = await response.Content.ReadAsByteArrayAsync(ct);
            if (bytes.Length > MaxStoreItemsBytes) return new Dictionary<uint, SteamStoreAppType>();
            return ParseStoreAppTypes(bytes);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new Dictionary<uint, SteamStoreAppType>();
        }
        catch (HttpRequestException)
        {
            return new Dictionary<uint, SteamStoreAppType>();
        }
    }

    // {"response":{"store_items":[{"appid":5198350,"success":1,"type":1,...}]}}
    // type 1 is a demo; any other type of a found item is not. Items Steam did not find
    // (success != 1), items without a type and malformed payloads are left out (unknown).
    internal static IReadOnlyDictionary<uint, SteamStoreAppType> ParseStoreAppTypes(ReadOnlySpan<byte> json)
    {
        var result = new Dictionary<uint, SteamStoreAppType>();
        try
        {
            using var document = JsonDocument.Parse(json.ToArray());
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("response", out var body)
                || body.ValueKind != JsonValueKind.Object
                || !body.TryGetProperty("store_items", out var items)
                || items.ValueKind != JsonValueKind.Array)
                return result;

            foreach (var item in items.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object
                    || !item.TryGetProperty("appid", out var appIdElement) || !appIdElement.TryGetUInt32(out var appId) || appId < 1
                    || !item.TryGetProperty("success", out var success) || !success.TryGetInt32(out var successCode) || successCode != 1
                    || !item.TryGetProperty("type", out var type) || !type.TryGetInt32(out var typeCode))
                    continue;
                result[appId] = typeCode == StoreAppTypeDemo ? SteamStoreAppType.Demo : SteamStoreAppType.NotDemo;
            }
        }
        catch (JsonException)
        {
            result.Clear();
        }
        catch (InvalidOperationException)
        {
            result.Clear();
        }
        return result;
    }

    // Same fixed store service as spec 034, asking for assets (spec 037). No key.
    internal static Uri BuildStoreArtUri(IReadOnlyList<uint> appIds)
    {
        var input = new
        {
            ids = appIds.Select(appId => new { appid = appId }),
            context = new { language = "english", country_code = "US" },
            data_request = new { include_assets = true },
        };
        return new($"{StoreBrowseItemsUrl}?input_json={Uri.EscapeDataString(JsonSerializer.Serialize(input))}");
    }

    public async Task<IReadOnlyDictionary<uint, SteamStoreArt>> GetStoreArtAsync(IReadOnlyList<uint> appIds, CancellationToken ct)
    {
        if (appIds.Count == 0 || appIds.Count > 100 || appIds.Any(id => id < 1)) throw new ArgumentOutOfRangeException(nameof(appIds));
        try
        {
            using var response = await _http.GetAsync(BuildStoreArtUri(appIds), HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                _logger.LogInformation("Steam store artwork lookup returned status {StatusCode}.", (int)response.StatusCode);
                return new Dictionary<uint, SteamStoreArt>();
            }
            if (response.Content.Headers.ContentLength > MaxStoreItemsBytes) return new Dictionary<uint, SteamStoreArt>();

            var bytes = await response.Content.ReadAsByteArrayAsync(ct);
            if (bytes.Length > MaxStoreItemsBytes) return new Dictionary<uint, SteamStoreArt>();
            return ParseStoreArt(bytes);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new Dictionary<uint, SteamStoreArt>();
        }
        catch (HttpRequestException)
        {
            return new Dictionary<uint, SteamStoreArt>();
        }
    }

    // {"response":{"store_items":[{"appid":N,"success":1,"related_items":{"parent_appid":P},
    //   "assets":{"asset_url_format":"steam/apps/N/[hash/]${FILENAME}?t=T",
    //   "library_capsule_2x":"library_600x900_2x.jpg","library_capsule":"...","header":"header.jpg"}}]}}
    // Items Steam did not find, malformed fields and URLs outside the app's own asset path
    // are dropped; a malformed payload yields nothing (the caller falls back to fixed URLs).
    internal static IReadOnlyDictionary<uint, SteamStoreArt> ParseStoreArt(ReadOnlySpan<byte> json)
    {
        var result = new Dictionary<uint, SteamStoreArt>();
        try
        {
            using var document = JsonDocument.Parse(json.ToArray());
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("response", out var body)
                || body.ValueKind != JsonValueKind.Object
                || !body.TryGetProperty("store_items", out var items)
                || items.ValueKind != JsonValueKind.Array)
                return result;

            foreach (var item in items.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object
                    || !item.TryGetProperty("appid", out var appIdElement) || !appIdElement.TryGetUInt32(out var appId) || appId < 1
                    || !item.TryGetProperty("success", out var success) || !success.TryGetInt32(out var successCode) || successCode != 1)
                    continue;

                string? portrait = null, header = null;
                if (item.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Object)
                {
                    var format = StringProperty(assets, "asset_url_format");
                    portrait = SteamCoverArt.FromStoreAsset(appId, format, StringProperty(assets, "library_capsule_2x"))
                        ?? SteamCoverArt.FromStoreAsset(appId, format, StringProperty(assets, "library_capsule"));
                    header = SteamCoverArt.FromStoreAsset(appId, format, StringProperty(assets, "header"));
                }

                uint? parent = null;
                if (item.TryGetProperty("related_items", out var related) && related.ValueKind == JsonValueKind.Object
                    && related.TryGetProperty("parent_appid", out var parentElement)
                    && parentElement.TryGetUInt32(out var parentId) && parentId >= 1 && parentId != appId)
                    parent = parentId;

                if (portrait is not null || header is not null || parent is not null)
                    result[appId] = new SteamStoreArt(portrait, header, parent);
            }
        }
        catch (JsonException)
        {
            result.Clear();
        }
        catch (InvalidOperationException)
        {
            result.Clear();
        }
        return result;

        static string? StringProperty(JsonElement element, string name) =>
            element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    public async Task<IReadOnlyList<SteamOwnedGame>> GetOwnedGamesAsync(SteamOwnedGamesQuery query, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!options.LinkAvailable())
        {
            throw new SteamIntegrationNotConfiguredException();
        }
        if (!options.ImportAvailable())
        {
            throw new SteamImportNotConfiguredException();
        }

        try
        {
            using var response = await _http.GetAsync(BuildOwnedGamesUri(options, query), HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Steam owned-games request returned non-success status {StatusCode}.", (int)response.StatusCode);
                throw new SteamProviderException();
            }

            var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
            if (envelope.ValueKind != JsonValueKind.Object
                || envelope.TryGetProperty("error", out _)
                || !envelope.TryGetProperty("response", out var body)
                || body.ValueKind != JsonValueKind.Object
                || body.TryGetProperty("error", out _))
            {
                throw new SteamProviderException();
            }

            if (!body.TryGetProperty("games", out var gamesElement))
            {
                // Steam may omit games entirely for an empty/non-visible library.
                // Do not turn unknown/error payloads or a positive count into success.
                if (!body.EnumerateObject().Any()
                    || (body.EnumerateObject().All(p => p.Name == "game_count")
                        && body.TryGetProperty("game_count", out var count)
                        && count.ValueKind == JsonValueKind.Number
                        && count.TryGetInt32(out var value) && value == 0))
                    return [];

                throw new SteamProviderException();
            }

            if (gamesElement.ValueKind != JsonValueKind.Array)
                throw new SteamProviderException();

            var games = gamesElement.Deserialize<IReadOnlyList<SteamOwnedGameDto>>()!;
            if (games.Any(g => g is null)) throw new SteamProviderException();
            return games
                .Where(g => g.AppId is not null)
                .Select(g => new SteamOwnedGame(
                    g.AppId!.Value,
                    g.Name,
                    g.PlaytimeForeverMinutes,
                    g.ImgIconUrl,
                    g.ImgLogoUrl))
                .ToList();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new SteamProviderTimeoutException();
        }
        catch (HttpRequestException)
        {
            _logger.LogWarning("Steam owned-games request failed.");
            throw new SteamProviderException();
        }
        catch (JsonException)
        {
            _logger.LogWarning("Steam owned-games response JSON could not be parsed.");
            throw new SteamProviderException();
        }
    }

    internal static Uri BuildOwnedGamesUri(SteamOptions options, SteamOwnedGamesQuery query)
    {
        var input = new Dictionary<string, object?>
        {
            ["steamid"] = query.SteamId64,
            ["include_appinfo"] = true,
            ["include_played_free_games"] = true,
        };

        if (query.AppIdsFilter is { Count: > 0 })
        {
            input["appids_filter"] = query.AppIdsFilter;
        }

        var builder = new UriBuilder(options.OwnedGamesUrl);
        var parameters = new Dictionary<string, string?>
        {
            ["key"] = options.WebApiKey,
            ["format"] = "json",
            ["input_json"] = JsonSerializer.Serialize(input),
        };
        builder.Query = string.Join("&", parameters.Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value ?? string.Empty)}"));
        return builder.Uri;
    }
}

internal sealed record SteamOwnedGameDto(
    [property: JsonPropertyName("appid")] uint? AppId,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("playtime_forever")] int? PlaytimeForeverMinutes,
    [property: JsonPropertyName("img_icon_url")] string? ImgIconUrl,
    [property: JsonPropertyName("img_logo_url")] string? ImgLogoUrl);
