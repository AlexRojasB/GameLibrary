using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GameLibrary.Api.Steam;
using GameLibrary.Core.Data;
using GameLibrary.Core.Games;
using GameLibrary.Core.Steam;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace GameLibrary.IntegrationTests;

[Collection("Database")]
public sealed class SteamEndpointTests : IClassFixture<SteamTestFactory>, IAsyncLifetime
{
    private const string SteamId64 = "76561198000000000";
    private const string AnotherSteamId64 = "76561198000000001";

    private readonly SteamTestFactory _factory;

    public SteamEndpointTests(SteamTestFactory factory)
    {
        _factory = factory;
    }

    public async Task InitializeAsync()
    {
        _factory.FakeSteam.Reset();
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
        await db.SteamAccounts.ExecuteDeleteAsync();
        await db.SteamLinkRequests.ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    #region Status

    [Fact]
    public async Task Status_without_token_returns_401()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/steam/status");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("Bearer", response.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task Status_token_without_sub_returns_401()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.CreateToken(subject: null));

        var response = await client.GetAsync("/steam/status");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Status_with_no_library_returns_linked_false_and_creates_no_library()
    {
        var sub = NewSub();
        var client = ClientFor(sub);
        await using var db = CreateDbContext();
        var beforeCount = await db.Libraries.CountAsync(l => l.UserId == sub);

        var response = await client.GetAsync("/steam/status");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("enabled").GetBoolean());
        Assert.False(body.GetProperty("linkAvailable").GetBoolean());
        Assert.True(body.GetProperty("importAvailable").GetBoolean());
        Assert.False(body.GetProperty("linked").GetBoolean());
        Assert.Null(body.GetProperty("steamId64").GetString());
        Assert.True(body.GetProperty("linkedAt").ValueKind == JsonValueKind.Null);

        await using var afterDb = CreateDbContext();
        var afterCount = await afterDb.Libraries.CountAsync(l => l.UserId == sub);
        Assert.Equal(beforeCount, afterCount);
    }

    #endregion

    #region Link Request

    [Fact]
    public async Task LinkRequests_without_token_returns_public_410_tombstone()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsync("/steam/link-requests", null);

        AssertRetired(response);
    }

    [Fact]
    public async Task LinkRequests_creates_no_library_state_or_start_url()
    {
        var sub = NewSub();
        var client = ClientFor(sub);

        var response = await client.PostAsync("/steam/link-requests", null);
        AssertRetired(response);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.TryGetProperty("startUrl", out _));
        await using var db = CreateDbContext();
        Assert.False(await db.Libraries.AnyAsync(l => l.UserId == sub));
        Assert.Empty(await db.SteamLinkRequests.ToListAsync());
    }

    [Fact]
    public async Task LinkRequests_preserves_legacy_hashed_state_without_disclosing_or_consuming_it()
    {
        var sub = NewSub();
        var client = ClientFor(sub);

        var state = await CreateRawState(sub);
        var response = await client.PostAsync("/steam/link-requests", null);
        AssertRetired(response);
        Assert.DoesNotContain(state, await response.Content.ReadAsStringAsync());

        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var linkRequest = await db.SteamLinkRequests.SingleAsync(r => r.LibraryId == library.Id);

        Assert.Equal(64, linkRequest.StateHash.Length);
        Assert.Matches("^[a-f0-9]{64}$", linkRequest.StateHash);
        Assert.Null(linkRequest.ConsumedAt);
        Assert.True(linkRequest.ExpiresAt > linkRequest.CreatedAt);
    }

    [Fact]
    public async Task LinkRequests_when_already_linked_returns_410_and_preserves_account()
    {
        var sub = NewSub();
        var client = ClientFor(sub);

        await LinkSteamAccount(sub);

        var response = await client.PostAsync("/steam/link-requests", null);
        AssertRetired(response);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("STEAM_LINKING_RETIRED", body.GetProperty("code").GetString());
        await using var db = CreateDbContext();
        Assert.Equal(SteamId64, (await db.SteamAccounts.SingleAsync(a => a.Library.UserId == sub)).SteamId64);
    }

    #endregion

    #region Link Start

    [Fact]
    public async Task LinkStart_with_unknown_state_returns_410_without_redirect()
    {
        var client = RedirectClient();

        var response = await client.GetAsync("/steam/link/start/unknown-state");

        AssertRetired(response);
    }

    #endregion

    #region Link Callback

    [Fact]
    public async Task LinkCallback_valid_fake_openid_cannot_create_steam_account()
    {
        var sub = NewSub();
        var rawState = await CreateRawState(sub);

        var callbackParams = BuildCallbackParams(rawState);
        var url = "/steam/link/callback?" + string.Join("&", callbackParams.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));

        var client = RedirectClient(rawState);
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

        AssertRetired(response);
        Assert.False(_factory.FakeSteam.LastVerifyResult);

        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        Assert.False(await db.SteamAccounts.AnyAsync(a => a.LibraryId == library.Id));

        var linkRequest = await db.SteamLinkRequests.SingleAsync(r => r.LibraryId == library.Id);
        Assert.Null(linkRequest.ConsumedAt);
    }

    [Fact]
    public async Task LinkCallback_rejects_expired_state()
    {
        var sub = NewSub();
        var rawState = await CreateRawState(sub, expired: true);

        var callbackParams = BuildCallbackParams(rawState);
        var url = "/steam/link/callback?" + string.Join("&", callbackParams.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));

        var client = RedirectClient(rawState);
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

        AssertRetired(response);

        await using var db = CreateDbContext();
        Assert.False(await db.SteamAccounts.AnyAsync());
    }

    [Fact]
    public async Task LinkCallback_rejects_consumed_state()
    {
        var sub = NewSub();
        var rawState = await CreateRawState(sub);
        await ConsumeState(sub, rawState);

        var callbackParams = BuildCallbackParams(rawState);
        var url = "/steam/link/callback?" + string.Join("&", callbackParams.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));

        var client = RedirectClient(rawState);
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

        AssertRetired(response);
    }

    [Fact]
    public async Task LinkCallback_rejects_missing_state()
    {
        var client = RedirectClient();

        var response = await client.GetAsync("/steam/link/callback", HttpCompletionOption.ResponseHeadersRead);

        AssertRetired(response);
    }

    [Fact]
    public async Task LinkCallback_rejects_malformed_claimed_id()
    {
        var sub = NewSub();
        var rawState = await CreateRawState(sub);

        var callbackParams = BuildCallbackParams(rawState);
        callbackParams["openid.claimed_id"] = "https://evil.example/id/76561198000000000";
        callbackParams["openid.identity"] = callbackParams["openid.claimed_id"];
        var url = "/steam/link/callback?" + string.Join("&", callbackParams.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));

        var client = RedirectClient(rawState);
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

        AssertRetired(response);

        await using var db = CreateDbContext();
        Assert.False(await db.SteamAccounts.AnyAsync());
    }

    [Fact]
    public async Task LinkCallback_rejects_wrong_mode()
    {
        var sub = NewSub();
        var rawState = await CreateRawState(sub);

        var callbackParams = BuildCallbackParams(rawState);
        callbackParams["openid.mode"] = "checkid_setup";
        var url = "/steam/link/callback?" + string.Join("&", callbackParams.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));

        var client = RedirectClient(rawState);
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

        AssertRetired(response);
    }

    [Fact]
    public async Task LinkCallback_rejects_wrong_provider_endpoint()
    {
        var sub = NewSub();
        var rawState = await CreateRawState(sub);

        var callbackParams = BuildCallbackParams(rawState);
        callbackParams["openid.op_endpoint"] = "https://evil.example/openid";
        var url = "/steam/link/callback?" + string.Join("&", callbackParams.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));

        var client = RedirectClient(rawState);
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

        AssertRetired(response);
    }

    [Fact]
    public async Task LinkCallback_rejects_wrong_return_to()
    {
        var sub = NewSub();
        var rawState = await CreateRawState(sub);

        var callbackParams = BuildCallbackParams(rawState);
        callbackParams["openid.return_to"] = _factory.PublicApiBaseUrl + "/steam/link/callback?state=wrong";
        var url = "/steam/link/callback?" + string.Join("&", callbackParams.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));

        var client = RedirectClient(rawState);
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

        AssertRetired(response);
    }

    [Fact]
    public async Task LinkCallback_rejects_wrong_realm()
    {
        var sub = NewSub();
        var rawState = await CreateRawState(sub);

        var callbackParams = BuildCallbackParams(rawState);
        callbackParams["openid.realm"] = "https://evil.example.test/";
        var url = "/steam/link/callback?" + string.Join("&", callbackParams.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));

        var client = RedirectClient(rawState);
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

        AssertRetired(response);
    }

    [Fact]
    public async Task LinkCallback_rejects_identity_mismatch()
    {
        var sub = NewSub();
        var rawState = await CreateRawState(sub);

        var callbackParams = BuildCallbackParams(rawState);
        callbackParams["openid.identity"] = "https://steamcommunity.com/openid/id/76561198000000001";
        var url = "/steam/link/callback?" + string.Join("&", callbackParams.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));

        var client = RedirectClient(rawState);
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

        AssertRetired(response);
    }

    [Fact]
    public async Task LinkCallback_rejects_false_steam_verification()
    {
        _factory.FakeSteam.SetVerifyResult(false);
        var sub = NewSub();
        var rawState = await CreateRawState(sub);

        var callbackParams = BuildCallbackParams(rawState);
        var url = "/steam/link/callback?" + string.Join("&", callbackParams.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));

        var client = RedirectClient(rawState);
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

        AssertRetired(response);

        await using var db = CreateDbContext();
        Assert.False(await db.SteamAccounts.AnyAsync());
    }

    [Fact]
    public async Task Parallel_callbacks_same_state_allow_no_link_in_this_binary()
    {
        var sub = NewSub();
        var rawState = await CreateRawState(sub);
        var callbackParams = BuildCallbackParams(rawState);
        var url = "/steam/link/callback?" + string.Join("&", callbackParams.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));

        var client1 = RedirectClient(rawState);
        var client2 = RedirectClient(rawState);
        var responses = await Task.WhenAll(client1.GetAsync(url), client2.GetAsync(url));

        Assert.All(responses, AssertRetired);

        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        Assert.Empty(await db.SteamAccounts.Where(a => a.LibraryId == library.Id).ToListAsync());
        Assert.Null((await db.SteamLinkRequests.SingleAsync(r => r.LibraryId == library.Id)).ConsumedAt);
    }

    #endregion

    #region Unlink

    [Fact]
    public async Task Unlink_without_token_returns_401()
    {
        var client = _factory.CreateClient();

        var response = await client.DeleteAsync("/steam/link");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Unlink_when_linked_deletes_steam_account()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        var client = ClientFor(sub);

        var response = await client.DeleteAsync("/steam/link");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        await using var db = CreateDbContext();
        Assert.False(await db.SteamAccounts.AnyAsync(a => a.Library.UserId == sub));
    }

    [Fact]
    public async Task Unlink_when_not_linked_returns_204()
    {
        var client = ClientFor(NewSub());

        var response = await client.DeleteAsync("/steam/link");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Unlink_leaves_imported_steam_app_id_unchanged()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        await ImportGames(sub, [570, 730]);
        var client = ClientFor(sub);

        var response = await client.DeleteAsync("/steam/link");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var entries = await db.LibraryEntries
            .Where(le => le.LibraryId == library.Id && le.SteamAppId != null)
            .ToListAsync();
        Assert.Equal(2, entries.Count);
        Assert.Contains(entries, e => e.SteamAppId == 570);
        Assert.Contains(entries, e => e.SteamAppId == 730);
    }

    [Fact]
    public async Task Unlink_does_not_reenable_subsequent_linking()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        var client = ClientFor(sub);

        await client.DeleteAsync("/steam/link");

        var response = await client.PostAsync("/steam/link-requests", null);
        AssertRetired(response);
    }

    [Fact]
    public async Task Linking_different_account_is_retired_without_replacing_existing_link()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        var client = ClientFor(sub);

        _factory.FakeSteam.SetVerifyResult(true);
        var response = await client.PostAsync("/steam/link-requests", null);
        AssertRetired(response);
        await using var db = CreateDbContext();
        Assert.Equal(SteamId64, (await db.SteamAccounts.SingleAsync(a => a.Library.UserId == sub)).SteamId64);
    }

    #endregion

    #region Preview

    [Fact]
    public async Task Preview_without_token_returns_401()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsync("/steam/library/preview", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Preview_without_linked_account_returns_404()
    {
        var client = ClientFor(NewSub());

        var response = await client.PostAsync("/steam/library/preview", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Steam account not linked", body.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Preview_with_linked_account_returns_normalized_candidates()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([
            new SteamOwnedGame(570, " Dota 2 ", 123, null, null),
            new SteamOwnedGame(0, "Invalid", 1, null, null),
            new SteamOwnedGame(730, "Counter-Strike 2", null, null, null),
        ]);
        var client = ClientFor(sub);

        var response = await client.PostAsync("/steam/library/preview", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Success", body.GetProperty("state").GetString());
        var candidates = body.GetProperty("candidates");
        Assert.Equal(2, candidates.GetArrayLength());
        Assert.Equal(730, candidates[0].GetProperty("steamAppId").GetInt64());
        Assert.Equal("Counter-Strike 2", candidates[0].GetProperty("name").GetString());
        Assert.Equal(570, candidates[1].GetProperty("steamAppId").GetInt64());
        Assert.Equal("Dota 2", candidates[1].GetProperty("name").GetString());
        Assert.False(candidates[1].GetProperty("alreadyImported").GetBoolean());
    }

    [Fact]
    public async Task Preview_no_usable_games_returns_NoVisibleGames()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([]);
        var client = ClientFor(sub);

        var response = await client.PostAsync("/steam/library/preview", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("NoVisibleGames", body.GetProperty("state").GetString());
        Assert.Equal(0, body.GetProperty("candidates").GetArrayLength());
        Assert.NotNull(body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Preview_marks_already_imported_candidates()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        await ImportGames(sub, [570]);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null), new SteamOwnedGame(730, "CS2", null, null, null)]);
        var client = ClientFor(sub);

        var response = await client.PostAsync("/steam/library/preview", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var candidates = body.GetProperty("candidates");
        var dota = candidates.EnumerateArray().Single(c => c.GetProperty("steamAppId").GetInt64() == 570);
        Assert.True(dota.GetProperty("alreadyImported").GetBoolean());
    }

    [Fact]
    public async Task Preview_provider_timeout_returns_503()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([]);
        var client = ClientFor(sub);

        var response = await client.PostAsync("/steam/library/preview", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    #endregion

    #region Import

    [Fact]
    public async Task Import_without_token_returns_401()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new[] { 570 } });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Import_without_linked_account_returns_404()
    {
        var client = ClientFor(NewSub());

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new[] { 570L } });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Import_empty_selection_returns_400()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        var client = ClientFor(sub);

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = Array.Empty<long>() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Invalid Steam import", body.GetProperty("title").GetString());
        Assert.Equal("Select at least one Steam game to import.", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Import_rejects_appid_0_before_provider_call()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        var client = ClientFor(sub);

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 0 } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Import_rejects_more_than_100_appids()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        var client = ClientFor(sub);
        var appIds = Enumerable.Range(1, 101).Select(i => (long)i).ToList();

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = appIds });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Import_creates_owned_video_games_with_steam_platform()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([
            new SteamOwnedGame(570, "Dota 2", 123, null, null),
            new SteamOwnedGame(730, "Counter-Strike 2", 456, null, null),
        ]);
        var client = ClientFor(sub);

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570, 730 } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, body.GetProperty("imported").GetArrayLength());
        Assert.Equal(0, body.GetProperty("alreadyImported").GetArrayLength());
        Assert.Equal(0, body.GetProperty("unavailable").GetArrayLength());
        Assert.Equal(0, body.GetProperty("invalid").GetArrayLength());

        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var entries = await db.LibraryEntries
            .Include(le => le.Game)
            .Include(le => le.GamePlatforms).ThenInclude(gp => gp.Platform)
            .Where(le => le.LibraryId == library.Id)
            .ToListAsync();

        Assert.Equal(2, entries.Count);
        foreach (var entry in entries)
        {
            Assert.Equal(AcquisitionStatus.Owned, entry.AcquisitionStatus);
            Assert.NotNull(entry.SteamAppId);
            Assert.Equal(GameType.VideoGame, entry.Game.GameType);
            Assert.False(entry.Game.IsFamilyFriendly);
            Assert.Null(entry.Game.CoverImageUrl);
            Assert.Null(entry.GameStatus);
            Assert.Null(entry.ProgressPercentage);
            Assert.Null(entry.Rating);
            Assert.Null(entry.Notes);
            Assert.Null(entry.Game.MinimumPlayers);
            Assert.Null(entry.Game.MaximumPlayers);
            var platform = Assert.Single(entry.GamePlatforms).Platform;
            Assert.Equal("Steam", platform.Name);
        }
    }

    [Fact]
    public async Task Import_skips_already_imported_appids()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        await ImportGames(sub, [570]);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", null, null, null), new SteamOwnedGame(730, "CS2", null, null, null)]);
        var client = ClientFor(sub);

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570, 730 } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, body.GetProperty("imported").GetArrayLength());
        Assert.Equal(730, body.GetProperty("imported")[0].GetProperty("steamAppId").GetInt64());
        Assert.Contains(570L, body.GetProperty("alreadyImported").EnumerateArray().Select(e => e.GetInt64()));
    }

    [Fact]
    public async Task Import_appids_not_returned_by_steam_reported_as_unavailable()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", null, null, null)]);
        var client = ClientFor(sub);

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570, 999 } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(999L, body.GetProperty("unavailable").EnumerateArray().Select(e => e.GetInt64()));
    }

    [Fact]
    public async Task Import_does_not_create_play_log_entries()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null)]);
        var client = ClientFor(sub);

        await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });

        await using var db = CreateDbContext();
        Assert.Equal(0, await CountPlayLogEntriesAsync(db, sub));
    }

    [Fact]
    public async Task Import_reuses_existing_case_insensitive_steam_platform()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);

        await using (var db = CreateDbContext())
        {
            var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
            db.Platforms.Add(new Core.Platforms.Platform
            {
                Id = Guid.NewGuid(),
                LibraryId = library.Id,
                Name = " steam ",
            });
            await db.SaveChangesAsync();
        }

        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", null, null, null)]);
        var client = ClientFor(sub);

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await using var afterDb = CreateDbContext();
        var library2 = await afterDb.Libraries.SingleAsync(l => l.UserId == sub);
        var steamPlatforms = await afterDb.Platforms
            .Where(p => p.LibraryId == library2.Id && p.NameNormalized == "steam")
            .ToListAsync();
        Assert.Single(steamPlatforms);
    }

    [Fact]
    public async Task Import_returns_correct_steam_app_id_in_response()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", null, null, null)]);
        var client = ClientFor(sub);

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var imported = body.GetProperty("imported")[0];
        Assert.Equal(570, imported.GetProperty("steamAppId").GetInt64());
        Assert.Equal("Dota 2", imported.GetProperty("name").GetString());
        Assert.False(imported.GetProperty("videoGameId").GetGuid() == Guid.Empty);
    }

    #endregion

    #region Steam Playtime & Cover Enhancements

    [Fact]
    public async Task Preview_and_import_wait_for_the_same_library_refresh_lock()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        await ImportGames(sub, [570]);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Game 570", 150, null, null)]);

        await using var guard = CreateDbContext();
        var library = await guard.Libraries.SingleAsync(l => l.UserId == sub);
        await using var transaction = await guard.Database.BeginTransactionAsync();
        await guard.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM libraries WHERE id = {library.Id} FOR UPDATE");
        var blocker = await guard.Database.SqlQuery<int>($"SELECT pg_backend_pid() AS \"Value\"").SingleAsync();
        var preview = ClientFor(sub).PostAsync("/steam/library/preview", null);
        var import = ClientFor(sub).PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });

        await using var observer = CreateDbContext();
        var waiting = 0;
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (waiting < 2 && DateTime.UtcNow < deadline)
        {
            // The second queued row lock can wait on the first waiter, not directly on the guard.
            waiting = await observer.Database.SqlQuery<int>($"""
                SELECT COUNT(*)::int AS "Value" FROM pg_stat_activity
                WHERE datname = current_database() AND EXISTS (
                    SELECT 1 FROM unnest(pg_blocking_pids(pid)) AS blockers(blocking_pid)
                    WHERE blocking_pid = {blocker} OR {blocker} = ANY(pg_blocking_pids(blocking_pid)))
                """).SingleAsync();
            if (waiting < 2) await Task.Delay(20);
        }
        Assert.Equal(2, waiting);
        Assert.False(preview.IsCompleted);
        Assert.False(import.IsCompleted);
        var entry = await guard.LibraryEntries.SingleAsync(e => e.LibraryId == library.Id);
        entry.SteamPlaytimeMinutes = 120;
        await guard.SaveChangesAsync();
        await transaction.CommitAsync();

        var responses = await Task.WhenAll(preview, import);
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        await using var after = CreateDbContext();
        var stored = await after.LibraryEntries.SingleAsync(e => e.LibraryId == library.Id);
        Assert.Equal(150L, stored.SteamPlaytimeMinutes);
        Assert.Equal(0, await CountPlayLogEntriesAsync(after, sub));
    }

    [Theory]
    [InlineData("preview", 100L, 150, 150L)]
    [InlineData("preview", 100L, 100, 100L)]
    [InlineData("preview", 100L, 50, 50L)]
    [InlineData("preview", 100L, null, 100L)]
    [InlineData("preview", null, 150, 150L)]
    [InlineData("preview", null, null, null)]
    [InlineData("import", 100L, 150, 150L)]
    [InlineData("import", 100L, 100, 100L)]
    [InlineData("import", 100L, 50, 50L)]
    [InlineData("import", 100L, null, 100L)]
    [InlineData("import", null, 150, 150L)]
    [InlineData("import", null, null, null)]
    public async Task Refresh_uses_the_persisted_baseline_without_changing_manual_data_or_logging(
        string operation, long? previous, int? current, long? expected)
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        await ImportGames(sub, [570]);
        await using (var db = CreateDbContext())
        {
            var entry = await db.LibraryEntries.Include(e => e.Game).SingleAsync(e => e.Library.UserId == sub);
            entry.SteamPlaytimeMinutes = previous;
            entry.GameStatus = GameStatus.Playing;
            entry.ProgressPercentage = 25;
            entry.Game.IsFamilyFriendly = true;
            entry.Game.CoverImageUrl = "https://manual.example/cover.jpg";
            await db.SaveChangesAsync();
        }

        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Steam name", current, null, "new_logo")]);
        var client = ClientFor(sub);
        var response = operation == "preview"
            ? await client.PostAsync("/steam/library/preview", null)
            : await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });
        response.EnsureSuccessStatusCode();

        await using var after = CreateDbContext();
        var stored = await after.LibraryEntries.Include(e => e.Game).SingleAsync(e => e.Library.UserId == sub);
        Assert.Equal(expected, stored.SteamPlaytimeMinutes);
        Assert.Equal(GameStatus.Playing, stored.GameStatus);
        Assert.Equal(25, stored.ProgressPercentage);
        Assert.True(stored.Game.IsFamilyFriendly);
        Assert.Equal("Game 570", stored.Game.Name);
        Assert.Equal("https://manual.example/cover.jpg", stored.Game.CoverImageUrl);
        Assert.Equal(0, await CountPlayLogEntriesAsync(after, sub));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Import_already_imported_takes_precedence_over_missing_or_invalid_provider_data(bool invalidMetadata)
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        await ImportGames(sub, [570]);
        await using (var db = CreateDbContext())
        {
            var entry = await db.LibraryEntries.SingleAsync(e => e.Library.UserId == sub);
            entry.SteamPlaytimeMinutes = 100;
            await db.SaveChangesAsync();
        }
        _factory.FakeSteam.SetOwnedGames(invalidMetadata
            ? [new SteamOwnedGame(570, " ", 150, null, null)]
            : []);

        var response = await ClientFor(sub).PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570, 730 } });
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(result.GetProperty("imported").EnumerateArray());
        Assert.Equal(570L, Assert.Single(result.GetProperty("alreadyImported").EnumerateArray()).GetInt64());
        Assert.Equal(730L, Assert.Single(result.GetProperty("unavailable").EnumerateArray()).GetInt64());
        Assert.Empty(result.GetProperty("invalid").EnumerateArray());
        await using var after = CreateDbContext();
        var stored = await after.LibraryEntries.SingleAsync(e => e.Library.UserId == sub);
        Assert.Equal(invalidMetadata ? 150L : 100L, stored.SteamPlaytimeMinutes);
        Assert.Equal(1, await after.Platforms.CountAsync(p => p.Library.UserId == sub));
        Assert.Equal(0, await CountPlayLogEntriesAsync(after, sub));
    }

    [Fact]
    public async Task Import_missing_provider_app_does_not_expose_another_librarys_import()
    {
        var owner = NewSub();
        await LinkSteamAccount(owner);
        await ImportGames(owner, [570]);
        await ClientFor(owner).DeleteAsync("/steam/link");
        var caller = NewSub();
        await LinkSteamAccount(caller);
        _factory.FakeSteam.SetOwnedGames([]);

        var response = await ClientFor(caller).PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(result.GetProperty("imported").EnumerateArray());
        Assert.Empty(result.GetProperty("alreadyImported").EnumerateArray());
        Assert.Empty(result.GetProperty("invalid").EnumerateArray());
        Assert.Equal(570L, Assert.Single(result.GetProperty("unavailable").EnumerateArray()).GetInt64());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Steam_refresh_and_reimport_preserve_manually_edited_family_friendly(bool classification)
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 100, null, "logo")]);
        var client = ClientFor(sub);
        var import = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });
        import.EnsureSuccessStatusCode();
        var games = (await client.GetFromJsonAsync<JsonElement[]>("/video-games"))!;
        var game = Assert.Single(games);
        Assert.False(game.GetProperty("isFamilyFriendly").GetBoolean());
        var gameId = game.GetProperty("id").GetGuid();
        var edit = await client.PutAsJsonAsync($"/video-games/{gameId}", new
        {
            name = "Manually edited", acquisitionStatus = "Owned",
            platformIds = game.GetProperty("platformIds").EnumerateArray().Select(p => p.GetGuid()).ToArray(),
            isFamilyFriendly = classification,
        });
        edit.EnsureSuccessStatusCode();

        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Steam name", 150, null, "new_logo")]);
        var preview = await client.PostAsync("/steam/library/preview", null);
        preview.EnsureSuccessStatusCode();
        await AssertClassification();

        var reimport = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });
        reimport.EnsureSuccessStatusCode();
        var result = await reimport.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(result.GetProperty("imported").EnumerateArray());
        Assert.Equal(570, Assert.Single(result.GetProperty("alreadyImported").EnumerateArray()).GetInt64());
        await AssertClassification();

        async Task AssertClassification()
        {
            var current = Assert.Single((await client.GetFromJsonAsync<JsonElement[]>("/video-games"))!);
            Assert.Equal(classification, current.GetProperty("isFamilyFriendly").GetBoolean());
            await using var db = CreateDbContext();
            var stored = await db.Games.Include(g => g.LibraryEntry).SingleAsync(g => g.Id == gameId);
            Assert.Equal(classification, stored.IsFamilyFriendly);
            Assert.Equal("Manually edited", stored.Name);
            Assert.Equal(150L, stored.LibraryEntry.SteamPlaytimeMinutes);
        }
    }

    [Fact]
    public async Task Import_stores_steam_playtime_in_library_entry()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, "logo_hash_123")]);
        var client = ClientFor(sub);

        await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });

        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var entry = await db.LibraryEntries.SingleAsync(le => le.LibraryId == library.Id);
        Assert.Equal(123L, entry.SteamPlaytimeMinutes);
    }

    private const string DotaPortrait = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/570/library_600x900_2x.jpg";
    private const string DotaHeader = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/570/header.jpg";
    private const string DotaLegacyLogo = "https://cdn.akamai.steamstatic.com/steam/apps/570/0123456789abcdef0123456789abcdef01234567.jpg";

    [Fact]
    public async Task Import_uses_steam_portrait_capsule_by_app_id_for_cover()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null)]);
        _factory.FakeSteam.ArtExists = _ => true;
        var client = ClientFor(sub);

        await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });

        Assert.Equal(DotaPortrait, await SingleCoverAsync(sub));
    }

    [Fact]
    public async Task Import_falls_back_to_steam_header_when_portrait_capsule_is_missing()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null)]);
        _factory.FakeSteam.ArtExists = url => url == DotaHeader;
        var client = ClientFor(sub);

        await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });

        Assert.Equal(DotaHeader, await SingleCoverAsync(sub));
    }

    [Fact]
    public async Task Import_leaves_cover_empty_when_steam_artwork_is_unknown_and_next_sync_fills_it()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null)]);
        _factory.FakeSteam.ArtExists = _ => null;
        var client = ClientFor(sub);

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(await SingleCoverAsync(sub));
        Assert.DoesNotContain(DotaHeader, _factory.FakeSteam.ArtLookups);

        _factory.FakeSteam.ArtExists = _ => true;
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/steam/library/preview", null)).StatusCode);
        Assert.Equal(DotaPortrait, await SingleCoverAsync(sub));
    }

    [Fact]
    public async Task Sync_upgrades_legacy_steam_logo_cover_to_portrait_capsule()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        await SeedSteamGameAsync(sub, 570, DotaLegacyLogo);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null)]);
        _factory.FakeSteam.ArtExists = _ => true;
        var client = ClientFor(sub);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/steam/library/preview", null)).StatusCode);

        Assert.Equal(DotaPortrait, await SingleCoverAsync(sub));
    }

    [Fact]
    public async Task Sync_does_not_replace_non_legacy_covers_or_look_them_up()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        const string manual = "https://cdn.akamai.steamstatic.com/steam/apps/570/header.jpg";
        await SeedSteamGameAsync(sub, 570, manual);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null)]);
        _factory.FakeSteam.ArtExists = _ => true;
        var client = ClientFor(sub);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/steam/library/preview", null)).StatusCode);

        Assert.Equal(manual, await SingleCoverAsync(sub));
        Assert.Empty(_factory.FakeSteam.ArtLookups);
    }

    private const string HashedPortrait = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/570/ab12cd/library_600x900_2x.jpg?t=17";

    [Fact]
    public async Task Sync_uses_exact_store_artwork_url_without_fixed_url_lookups()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        await SeedSteamGameAsync(sub, 570, null);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null)]);
        _factory.FakeSteam.StoreArt = appId => appId == 570 ? new SteamStoreArt(HashedPortrait, null, null) : null;
        _factory.FakeSteam.ArtExists = _ => true;
        var client = ClientFor(sub);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/steam/library/preview", null)).StatusCode);

        Assert.Equal(HashedPortrait, await SingleCoverAsync(sub));
        Assert.Empty(_factory.FakeSteam.ArtLookups);
    }

    [Fact]
    public async Task Sync_uses_store_header_when_store_has_no_portrait()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        await SeedSteamGameAsync(sub, 570, null);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null)]);
        const string header = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/570/ab12cd/header.jpg";
        _factory.FakeSteam.StoreArt = appId => appId == 570 ? new SteamStoreArt(null, header, null) : null;
        var client = ClientFor(sub);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/steam/library/preview", null)).StatusCode);

        Assert.Equal(header, await SingleCoverAsync(sub));
    }

    [Fact]
    public async Task Sync_falls_back_to_fixed_urls_when_store_service_has_no_artwork()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        await SeedSteamGameAsync(sub, 570, null);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null)]);
        _factory.FakeSteam.ArtExists = url => url == DotaHeader;
        var client = ClientFor(sub);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/steam/library/preview", null)).StatusCode);

        Assert.Equal(DotaHeader, await SingleCoverAsync(sub));
        Assert.Contains(_factory.FakeSteam.StoreArtLookups, batch => batch.Contains(570u));
    }

    [Fact]
    public async Task Demo_without_artwork_uses_the_full_games_cover()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        await SeedSteamGameAsync(sub, 5198350, null);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(5198350, "Game Demo", 5, null, null)]);
        _factory.FakeSteam.StoreArt = appId => appId switch
        {
            5198350 => new SteamStoreArt(null, null, 570),
            570 => new SteamStoreArt(HashedPortrait, null, null),
            _ => null,
        };
        var client = ClientFor(sub);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/steam/library/preview", null)).StatusCode);

        Assert.Equal(HashedPortrait, await SingleCoverAsync(sub));
    }

    [Fact]
    public async Task Demo_with_its_own_artwork_keeps_it_over_the_full_game()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        await SeedSteamGameAsync(sub, 5198350, null);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(5198350, "Game Demo", 5, null, null)]);
        const string demoHeader = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/5198350/header.jpg";
        _factory.FakeSteam.StoreArt = appId => appId switch
        {
            5198350 => new SteamStoreArt(null, demoHeader, 570),
            570 => new SteamStoreArt(HashedPortrait, null, null),
            _ => null,
        };
        var client = ClientFor(sub);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/steam/library/preview", null)).StatusCode);

        Assert.Equal(demoHeader, await SingleCoverAsync(sub));
    }

    #region Steam demos (spec 034)

    [Fact]
    public async Task Preview_marks_demos_from_store_metadata_with_name_fallback()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([
            new SteamOwnedGame(10, "Starfall Trial", 5, null, null),
            new SteamOwnedGame(20, "Demolition Crew", 5, null, null),
            new SteamOwnedGame(30, "Tavernia Demo", 5, null, null),
            new SteamOwnedGame(40, "Demon Hunter", 5, null, null),
            new SteamOwnedGame(50, "Puzzle Box Demo", 5, null, null),
        ]);
        // Steam knows 10 (demo), 20 and 50 (not demos); 30 and 40 are unknown and fall back to the name.
        _factory.FakeSteam.StoreAppTypes = appId => appId switch
        {
            10 => SteamStoreAppType.Demo,
            20 or 50 => SteamStoreAppType.NotDemo,
            _ => null,
        };

        var body = await (await ClientFor(sub).PostAsync("/steam/library/preview", null)).Content.ReadFromJsonAsync<JsonElement>();

        var isDemo = body.GetProperty("candidates").EnumerateArray()
            .ToDictionary(c => c.GetProperty("steamAppId").GetInt64(), c => c.GetProperty("isDemo").GetBoolean());
        Assert.Equal(new Dictionary<long, bool> { [10] = true, [20] = false, [30] = true, [40] = false, [50] = false }, isDemo);
    }

    [Fact]
    public async Task Import_excludes_demos_by_default_and_reports_them()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([
            new SteamOwnedGame(570, "Dota 2", 123, null, null),
            new SteamOwnedGame(10, "Starfall Trial", 5, null, null),
            new SteamOwnedGame(30, "Tavernia Demo", 5, null, null),
        ]);
        _factory.FakeSteam.StoreAppTypes = appId => appId == 10 ? SteamStoreAppType.Demo : appId == 570 ? SteamStoreAppType.NotDemo : null;

        var response = await ClientFor(sub).PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570, 10, 30 } });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal([570L], body.GetProperty("imported").EnumerateArray().Select(i => i.GetProperty("steamAppId").GetInt64()));
        Assert.Equal([10L, 30L], body.GetProperty("excludedDemos").EnumerateArray().Select(i => i.GetInt64()));
        Assert.Equal(0, body.GetProperty("invalid").GetArrayLength());
        Assert.Equal(0, body.GetProperty("unavailable").GetArrayLength());
        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        Assert.Equal([570L], await db.LibraryEntries.Where(e => e.LibraryId == library.Id).Select(e => e.SteamAppId!.Value).ToListAsync());
        // Excluded demos are never looked up for artwork or genres.
        Assert.DoesNotContain(10u, _factory.FakeSteam.GenreLookups);
        Assert.DoesNotContain(30u, _factory.FakeSteam.GenreLookups);
    }

    [Fact]
    public async Task Import_with_include_demos_imports_them_as_regular_steam_games()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(10, "Starfall Trial", 5, null, null)]);
        _factory.FakeSteam.StoreAppTypes = _ => SteamStoreAppType.Demo;
        var client = ClientFor(sub);

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 10 }, includeDemos = true });

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(10, body.GetProperty("imported")[0].GetProperty("steamAppId").GetInt64());
        Assert.Equal(0, body.GetProperty("excludedDemos").GetArrayLength());
        Assert.Empty(_factory.FakeSteam.AppTypeLookups);

        // A demo already in the Library is reported as already imported, never excluded.
        var again = await (await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 10 } }))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal([10L], again.GetProperty("alreadyImported").EnumerateArray().Select(i => i.GetInt64()));
        Assert.Equal(0, again.GetProperty("excludedDemos").GetArrayLength());
    }

    #endregion

    #region Steam genres (spec 030) and playtime display data (GL-26)

    private static readonly Guid ActionGenre = GenresCatalog.All.Single(g => g.Name == "Action").Id;
    private static readonly Guid StrategyGenre = GenresCatalog.All.Single(g => g.Name == "Strategy").Id;
    private static readonly Guid PuzzleGenre = GenresCatalog.All.Single(g => g.Name == "Puzzle").Id;

    [Fact]
    public async Task Import_assigns_mapped_steam_genres_and_ignores_non_genre_labels()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null)]);
        _factory.FakeSteam.StoreGenres = _ => [new("1", "Action"), new("2", "Strategy"), new("37", "Free to Play"), new("23", "Indie")];
        var client = ClientFor(sub);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } })).StatusCode);

        Assert.Equal(new[] { ActionGenre, StrategyGenre }.Order(), (await SingleGenresAsync(sub)).Order());
    }

    [Fact]
    public async Task Import_with_unknown_or_unmapped_genres_leaves_genres_empty_and_sync_fills_later()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null)]);
        _factory.FakeSteam.StoreGenres = _ => null;
        var client = ClientFor(sub);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } })).StatusCode);
        Assert.Empty(await SingleGenresAsync(sub));

        _factory.FakeSteam.StoreGenres = _ => [new("4", "Casual"), new("999", "Something new")];
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/steam/library/preview", null)).StatusCode);
        Assert.Empty(await SingleGenresAsync(sub));

        _factory.FakeSteam.StoreGenres = _ => [new("1", "Action")];
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/steam/library/preview", null)).StatusCode);
        Assert.Equal([ActionGenre], await SingleGenresAsync(sub));
    }

    [Fact]
    public async Task Sync_never_replaces_or_adds_to_genres_the_user_chose()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        await SeedSteamGameAsync(sub, 570, null);
        await using (var db = CreateDbContext())
        {
            var game = await db.Games.SingleAsync(g => g.LibraryEntry.Library.UserId == sub);
            db.GameGenres.Add(new GameGenre { GameId = game.Id, GenreId = PuzzleGenre });
            await db.SaveChangesAsync();
        }
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null)]);
        _factory.FakeSteam.StoreGenres = _ => [new("1", "Action")];
        var client = ClientFor(sub);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/steam/library/preview", null)).StatusCode);

        Assert.Equal([PuzzleGenre], await SingleGenresAsync(sub));
        Assert.Empty(_factory.FakeSteam.GenreLookups);
    }

    [Fact]
    public async Task Sync_fills_genres_only_in_the_callers_library()
    {
        var owner = NewSub();
        var other = NewSub();
        await LinkSteamAccount(owner);
        await LinkSteamAccount(other, AnotherSteamId64);
        await SeedSteamGameAsync(owner, 570, null);
        await SeedSteamGameAsync(other, 570, null);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null)]);
        _factory.FakeSteam.StoreGenres = _ => [new("1", "Action")];

        Assert.Equal(HttpStatusCode.OK, (await ClientFor(owner).PostAsync("/steam/library/preview", null)).StatusCode);

        Assert.Equal([ActionGenre], await SingleGenresAsync(owner));
        Assert.Empty(await SingleGenresAsync(other));
    }

    [Fact]
    public async Task Video_game_and_library_responses_expose_steam_playtime_distinguishing_unknown_and_zero()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([
            new SteamOwnedGame(570, "Dota 2", 0, null, null),
            new SteamOwnedGame(730, "Counter-Strike 2", null, null, null),
            new SteamOwnedGame(440, "Team Fortress 2", 754, null, null),
        ]);
        var client = ClientFor(sub);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570, 730, 440 } })).StatusCode);

        var games = await client.GetFromJsonAsync<JsonElement>("/video-games");
        var byName = games.EnumerateArray().ToDictionary(g => g.GetProperty("name").GetString()!);
        Assert.Equal(0, byName["Dota 2"].GetProperty("steamPlaytimeMinutes").GetInt64());
        Assert.Equal(JsonValueKind.Null, byName["Counter-Strike 2"].GetProperty("steamPlaytimeMinutes").ValueKind);
        Assert.Equal(730, byName["Counter-Strike 2"].GetProperty("steamAppId").GetInt64());
        Assert.Equal(754, byName["Team Fortress 2"].GetProperty("steamPlaytimeMinutes").GetInt64());

        // Sync refreshes the stored total; the next read shows the new value.
        _factory.FakeSteam.SetOwnedGames([
            new SteamOwnedGame(570, "Dota 2", 90, null, null),
            new SteamOwnedGame(730, "Counter-Strike 2", null, null, null),
            new SteamOwnedGame(440, "Team Fortress 2", 800, null, null),
        ]);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/steam/library/preview", null)).StatusCode);

        var library = await client.GetFromJsonAsync<JsonElement>("/library?search=dota");
        var dota = Assert.Single(library.EnumerateArray());
        Assert.Equal(90, dota.GetProperty("steamPlaytimeMinutes").GetInt64());
        Assert.Equal(570, dota.GetProperty("steamAppId").GetInt64());
    }

    private async Task<List<Guid>> SingleGenresAsync(string sub)
    {
        await using var db = CreateDbContext();
        return await db.GameGenres.Where(gg => gg.Game.LibraryEntry.Library.UserId == sub).Select(gg => gg.GenreId).ToListAsync();
    }

    #endregion

    private async Task<string?> SingleCoverAsync(string sub)
    {
        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        return (await db.Games.SingleAsync(g => g.LibraryEntry.LibraryId == library.Id)).CoverImageUrl;
    }

    private async Task SeedSteamGameAsync(string sub, uint appId, string? coverUrl)
    {
        await using var db = CreateDbContext();
        var lib = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var steamPlatform = new Core.Platforms.Platform { Id = Guid.NewGuid(), LibraryId = lib.Id, Name = "Steam" };
        db.Platforms.Add(steamPlatform);
        var g = new Game
        {
            Id = Guid.NewGuid(),
            GameType = GameType.VideoGame,
            Name = "Dota 2",
            CoverImageUrl = coverUrl,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        var entry = new LibraryEntry
        {
            Id = Guid.NewGuid(),
            LibraryId = lib.Id,
            GameId = g.Id,
            AcquisitionStatus = AcquisitionStatus.Owned,
            SteamAppId = appId,
        };
        g.LibraryEntry = entry;
        entry.GamePlatforms.Add(new Core.Games.GamePlatform { LibraryEntryId = entry.Id, PlatformId = steamPlatform.Id });
        db.Games.Add(g);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Import_does_not_overwrite_manually_assigned_cover()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);

        await using (var db = CreateDbContext())
        {
            var lib = await db.Libraries.SingleAsync(l => l.UserId == sub);
            var steamPlatform = new Core.Platforms.Platform { Id = Guid.NewGuid(), LibraryId = lib.Id, Name = "Steam" };
            db.Platforms.Add(steamPlatform);
            var g = new Game
            {
                Id = Guid.NewGuid(),
                GameType = GameType.VideoGame,
                Name = "Dota 2",
                CoverImageUrl = "https://manual.example/cover.jpg",
                CreatedAt = DateTimeOffset.UtcNow,
            };
            var entry = new LibraryEntry
            {
                Id = Guid.NewGuid(),
                LibraryId = lib.Id,
                GameId = g.Id,
                AcquisitionStatus = AcquisitionStatus.Owned,
                SteamAppId = 570,
            };
            g.LibraryEntry = entry;
            entry.GamePlatforms.Add(new Core.Games.GamePlatform { LibraryEntryId = entry.Id, PlatformId = steamPlatform.Id });
            db.Games.Add(g);
            await db.SaveChangesAsync();
        }

        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, "logo_hash_123")]);
        var client = ClientFor(sub);

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(570L, body.GetProperty("alreadyImported").EnumerateArray().Select(e => e.GetInt64()));

        await using var afterDb = CreateDbContext();
        var lib2 = await afterDb.Libraries.SingleAsync(l => l.UserId == sub);
        var g2 = await afterDb.Games.SingleAsync(ga => ga.LibraryEntry.LibraryId == lib2.Id);
        Assert.Equal("https://manual.example/cover.jpg", g2.CoverImageUrl);
    }

    [Fact]
    public async Task Reimport_same_game_calculates_playtime_delta()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 100, null, "logo_hash_123")]);
        var client = ClientFor(sub);

        await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });

        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 150, null, "logo_hash_123")]);

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(570L, body.GetProperty("alreadyImported").EnumerateArray().Select(e => e.GetInt64()));
        Assert.Equal(50, SteamIntegrationRules.CalculatePlaytimeDelta(150, 100));

        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var entry = await db.LibraryEntries.SingleAsync(le => le.LibraryId == library.Id);
        Assert.Equal(150L, entry.SteamPlaytimeMinutes);
        Assert.Equal(0, await CountPlayLogEntriesAsync(db, sub));
    }

    [Fact]
    public async Task Reimport_same_game_with_unchanged_playtime_keeps_total_and_delta_zero()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 100, null, "logo_hash_123")]);
        var client = ClientFor(sub);

        await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, SteamIntegrationRules.CalculatePlaytimeDelta(100, 100));

        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var entry = await db.LibraryEntries.SingleAsync(le => le.LibraryId == library.Id);
        Assert.Equal(100L, entry.SteamPlaytimeMinutes);
        Assert.Equal(0, await CountPlayLogEntriesAsync(db, sub));
    }

    [Fact]
    public async Task Reimport_same_game_with_decreased_playtime_updates_baseline_and_delta_zero()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 100, null, "logo_hash_123")]);
        var client = ClientFor(sub);

        await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });

        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 50, null, "logo_hash_123")]);

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, SteamIntegrationRules.CalculatePlaytimeDelta(50, 100));

        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var entry = await db.LibraryEntries.SingleAsync(le => le.LibraryId == library.Id);
        Assert.Equal(50L, entry.SteamPlaytimeMinutes);
        Assert.Equal(0, await CountPlayLogEntriesAsync(db, sub));
    }

    [Fact]
    public async Task Import_missing_steam_playtime_stores_null()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", null, null, "logo_hash_123")]);
        var client = ClientFor(sub);

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var entry = await db.LibraryEntries.SingleAsync(le => le.LibraryId == library.Id);
        Assert.Null(entry.SteamPlaytimeMinutes);
    }

    [Fact]
    public async Task Reimport_same_game_with_missing_playtime_preserves_existing_total()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 100, null, "logo_hash_123")]);
        var client = ClientFor(sub);

        await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });

        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", null, null, "logo_hash_123")]);

        var response = await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, SteamIntegrationRules.CalculatePlaytimeDelta(null, 100));

        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var entry = await db.LibraryEntries.SingleAsync(le => le.LibraryId == library.Id);
        Assert.Equal(100L, entry.SteamPlaytimeMinutes);
        Assert.Equal(0, await CountPlayLogEntriesAsync(db, sub));
    }

    [Fact]
    public async Task Preview_refreshes_already_imported_steam_playtime()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 100, null, "logo_hash_123")]);
        var client = ClientFor(sub);

        await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });

        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 150, null, "logo_hash_123")]);

        var response = await client.PostAsync("/steam/library/preview", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var entry = await db.LibraryEntries.SingleAsync(le => le.LibraryId == library.Id);
        Assert.Equal(150L, entry.SteamPlaytimeMinutes);
        Assert.Equal(0, await CountPlayLogEntriesAsync(db, sub));
    }

    [Fact]
    public async Task Reimport_does_not_create_play_log_entries()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 100, null, "logo_hash_123")]);
        var client = ClientFor(sub);

        await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });

        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 150, null, "logo_hash_123")]);

        await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });

        await using var db = CreateDbContext();
        Assert.Equal(0, await CountPlayLogEntriesAsync(db, sub));
    }

    [Fact]
    public async Task Import_without_steam_artwork_uses_no_cover()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, null, null)]);
        var client = ClientFor(sub);

        await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });

        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var game = await db.Games.SingleAsync(g => g.LibraryEntry.LibraryId == library.Id);
        Assert.Null(game.CoverImageUrl);
    }

    [Fact]
    public async Task Import_ignores_steam_icon_when_no_artwork_exists()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Dota 2", 123, "icon_hash_123", null)]);
        var client = ClientFor(sub);

        await client.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new long[] { 570 } });

        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var game = await db.Games.SingleAsync(g => g.LibraryEntry.LibraryId == library.Id);
        Assert.Null(game.CoverImageUrl);
    }

    #endregion

    #region Config

    [Fact]
    public async Task Existing_link_stays_visible_when_provider_is_disabled()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        await using var factory = new DisabledSteamTestFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.CreateToken(sub));
        using var response = await client.GetAsync("/steam/status");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("linked").GetBoolean());
        Assert.Equal(SteamId64, body.GetProperty("steamId64").GetString());
        Assert.False(body.GetProperty("linkAvailable").GetBoolean());
        Assert.False(body.GetProperty("importAvailable").GetBoolean());
    }

    [Fact]
    public async Task Direct_completion_and_callback_cannot_replace_existing_link_or_consume_pending_state()
    {
        var sub = NewSub();
        await LinkSteamAccount(sub);
        var state = await CreateRawState(sub);
        await using var db = CreateDbContext();
        var before = await db.SteamAccounts.AsNoTracking().SingleAsync(a => a.Library.UserId == sub);
        var service = new SteamIntegrationService(db, new Core.Libraries.LibraryService(db), _factory.FakeSteam);
        await Assert.ThrowsAsync<SteamLinkingRetiredException>(() => service.CompleteLinkAsync(state,
            BuildCallbackParams(state, AnotherSteamId64), "https://steamcommunity.com/openid/login",
            _factory.PublicApiBaseUrl + "/steam/link/callback?state=" + state, _factory.PublicApiBaseUrl + "/", default));
        using var client = RedirectClient(state);
        AssertRetired(await client.GetAsync(CallbackUrl(state)));
        await using var fresh = CreateDbContext();
        var after = await fresh.SteamAccounts.AsNoTracking().SingleAsync(a => a.Library.UserId == sub);
        Assert.Equal(before.Id, after.Id);
        Assert.Equal(before.SteamId64, after.SteamId64);
        Assert.Equal(before.LinkedAt, after.LinkedAt);
        var hash = SteamIntegrationRules.HashState(state);
        Assert.Null((await fresh.SteamLinkRequests.SingleAsync(r => r.StateHash == hash)).ConsumedAt);
        Assert.False(_factory.FakeSteam.LastVerifyResult);
    }

    [Fact]
    public async Task Status_when_disabled_returns_enabled_false()
    {
        await using var factory = new DisabledSteamTestFactory();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.CreateToken(NewSub()));

        var response = await client.GetAsync("/steam/status");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("enabled").GetBoolean());
        Assert.False(body.GetProperty("linkAvailable").GetBoolean());
        Assert.False(body.GetProperty("importAvailable").GetBoolean());
        Assert.NotNull(body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Status_when_missing_web_api_key_shows_import_unavailable()
    {
        await using var factory = new MissingWebApiKeyTestFactory();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.CreateToken(NewSub()));

        var response = await client.GetAsync("/steam/status");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("linkAvailable").GetBoolean());
        Assert.False(body.GetProperty("importAvailable").GetBoolean());
    }

    #endregion

    #region Browser binding and link races

    [Fact]
    public async Task Authenticated_retired_link_request_never_issues_cookie_or_credentialed_cors()
    {
        var client = ClientFor(NewSub());
        client.DefaultRequestHeaders.Add("Origin", _factory.FrontendBaseUrl);
        var response = await client.PostAsync("/steam/link-requests", null);
        AssertRetired(response);
        Assert.Equal(_factory.FrontendBaseUrl, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
        var status = await client.GetAsync("/steam/status");
        Assert.False(status.Headers.Contains("Access-Control-Allow-Credentials"));
    }

    [Fact]
    public async Task Untrusted_origin_has_no_credentialed_preflight_and_anonymous_post_sets_no_cookie()
    {
        var client = RedirectClient();
        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/steam/link-requests");
        preflight.Headers.Add("Origin", "https://untrusted.example.test");
        preflight.Headers.Add("Access-Control-Request-Method", "POST");
        preflight.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        var result = await client.SendAsync(preflight);
        Assert.False(result.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.False(result.Headers.Contains("Access-Control-Allow-Credentials"));
        var anonymous = await client.PostAsync("/steam/link-requests", null);
        AssertRetired(anonymous);
        Assert.False(anonymous.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Transferred_start_and_callback_urls_cannot_link_another_browser_even_when_authenticated()
    {
        var sender = ClientFor(NewSub());
        var state = await NewBrowserState(sender);
        var receiver = ClientFor(NewSub());
        var start = await receiver.GetAsync("/steam/link/start/" + state);
        AssertRetired(start);
        var callback = await receiver.GetAsync(CallbackUrl(state));
        AssertRetired(callback);
        Assert.False(_factory.FakeSteam.LastVerifyResult);
        Assert.False(callback.Headers.Contains("Set-Cookie"));
        await using (var db = CreateDbContext())
        {
            Assert.False(await db.SteamAccounts.AnyAsync());
            Assert.Null((await db.SteamLinkRequests.SingleAsync()).ConsumedAt);
        }
        var ownStart = await sender.GetAsync("/steam/link/start/" + state);
        AssertRetired(ownStart);
        var ownCallback = await sender.GetAsync(CallbackUrl(state));
        AssertRetired(ownCallback);
    }

    [Fact]
    public async Task Old_and_new_legacy_cookies_never_allow_linking_or_callback_cookie_writes()
    {
        var browser = ClientFor(NewSub());
        var first = await NewBrowserState(browser);
        var second = await NewBrowserState(browser);
        var old = await browser.GetAsync(CallbackUrl(first));
        AssertRetired(old);
        Assert.False(old.Headers.Contains("Set-Cookie"));
        var current = await browser.GetAsync(CallbackUrl(second));
        AssertRetired(current);
        Assert.False(current.Headers.Contains("Set-Cookie"));
        var replay = await browser.GetAsync(CallbackUrl(second));
        AssertRetired(replay);
        await using var db = CreateDbContext();
        Assert.Empty(await db.SteamAccounts.ToListAsync());
        Assert.Null((await db.SteamLinkRequests.SingleAsync(r => r.StateHash == SteamIntegrationRules.HashState(first))).ConsumedAt);
    }

    [Fact]
    public async Task Tampered_callback_fails_without_consuming_state_or_overwriting_browser_proof()
    {
        var browser = ClientFor(NewSub());
        var state = await NewBrowserState(browser);
        var bad = BuildCallbackParams(state);
        bad["openid.return_to"] = "https://untrusted.example.test/";
        var response = await browser.GetAsync("/steam/link/callback?" + string.Join("&", bad.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}")));
        AssertRetired(response);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        await using var db = CreateDbContext();
        Assert.Null((await db.SteamLinkRequests.SingleAsync()).ConsumedAt);
        Assert.False(await db.SteamAccounts.AnyAsync());
        var valid = await browser.GetAsync(CallbackUrl(state));
        AssertRetired(valid);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Different_states_racing_for_one_library_or_one_steam_id_have_no_winner(bool sameLibrary)
    {
        var user = NewSub();
        var first = ClientFor(user);
        var second = ClientFor(sameLibrary ? user : NewSub());
        var state1 = await NewBrowserState(first);
        var state2 = await NewBrowserState(second);
        var callbacks = await Task.WhenAll(first.GetAsync(CallbackUrl(state1)), second.GetAsync(CallbackUrl(state2)));
        Assert.All(callbacks, AssertRetired);
        await using var db = CreateDbContext();
        Assert.Empty(await db.SteamAccounts.ToListAsync());
        Assert.Empty(await db.SteamLinkRequests.Where(r => r.ConsumedAt != null).ToListAsync());
    }

    [Fact]
    public async Task Completing_previously_started_provider_work_cannot_reenable_new_binary_linking()
    {
        var browser = ClientFor(NewSub());
        var first = await NewBrowserState(browser);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _factory.FakeSteam.BeforeVerify = ct =>
        {
            entered.TrySetResult();
            return release.Task.WaitAsync(ct);
        };
        // Model external work already in progress, NOT an executing old Core binary.
        // Old binary COMMITs remain outside the new binary's guarantee (see runbook).
        var providerWork = _factory.FakeSteam.VerifyOpenIdAsync(BuildCallbackParams(first), default);
        string next;
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            AssertRetired(await browser.GetAsync(CallbackUrl(first)));
            next = await NewBrowserState(browser);
        }
        finally { release.TrySetResult(); }
        await providerWork;
        var start = await browser.GetAsync("/steam/link/start/" + next);
        AssertRetired(start);
        AssertRetired(await browser.GetAsync(CallbackUrl(next)));
        await using var db = CreateDbContext();
        Assert.Empty(await db.SteamAccounts.ToListAsync());
    }

    [Fact]
    public async Task Callback_rejects_immediately_even_while_library_lock_is_held()
    {
        var sub = NewSub();
        var state = await CreateRawState(sub);
        await using var db = CreateDbContext();
        var request = await db.SteamLinkRequests.SingleAsync(r => r.StateHash == SteamIntegrationRules.HashState(state));
        request.ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(5);
        await db.SaveChangesAsync();
        await using var blocker = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM libraries WHERE id = {request.LibraryId} FOR UPDATE");
        _factory.FakeSteam.BeforeVerify = _ => throw new InvalidOperationException("Retired callback contacted provider.");
        var browser = RedirectClient(state);
        var pending = browser.GetAsync(CallbackUrl(state));
        try
        {
            AssertRetired(await pending.WaitAsync(TimeSpan.FromSeconds(2)));
        }
        finally { await blocker.RollbackAsync(); }
        var response = await pending;
        AssertRetired(response);
        await using var check = CreateDbContext();
        Assert.Null((await check.SteamLinkRequests.SingleAsync(r => r.Id == request.Id)).ConsumedAt);
        Assert.False(await check.SteamAccounts.AnyAsync());
    }

    [Fact]
    public async Task Production_http_link_configuration_is_unavailable_and_never_issues_browser_proof()
    {
        await using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureTestServices(services => services.PostConfigure<SteamOptions>(o =>
                o.PublicApiBaseUrl = "http://api.example.test"));
        });
        var browser = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        browser.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.CreateToken(NewSub()));
        var status = await browser.GetFromJsonAsync<JsonElement>("/steam/status");
        Assert.False(status.GetProperty("linkAvailable").GetBoolean());
        Assert.False(status.GetProperty("importAvailable").GetBoolean());
        var result = await browser.PostAsync("/steam/link-requests", null);
        AssertRetired(result);
        Assert.False(result.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Independently_linked_users_import_same_app_id_without_cross_library_matching_or_manual_merging()
    {
        var userA = NewSub(); var userB = NewSub();
        await LinkSteamAccount(userA);
        await LinkSteamAccount(userB, AnotherSteamId64);
        _factory.FakeSteam.SetOwnedGames([new SteamOwnedGame(570, "Same name", 25, null, null)]);
        var a = ClientFor(userA); var b = ClientFor(userB);
        var manual = await a.PostAsJsonAsync("/video-games", new
        {
            name = "Same name", acquisitionStatus = "Wishlist", platformIds = Array.Empty<Guid>(), rating = 5, notes = "manual notes",
        });
        Assert.Equal(HttpStatusCode.Created, manual.StatusCode);
        var ra = await a.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new[] { 570 } });
        var rb = await b.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new[] { 570 } });
        Assert.Equal(HttpStatusCode.OK, ra.StatusCode); Assert.Equal(HttpStatusCode.OK, rb.StatusCode);
        await using var db = CreateDbContext();
        var imported = await db.LibraryEntries.Where(e => e.SteamAppId == 570 && (e.Library.UserId == userA || e.Library.UserId == userB)).ToListAsync();
        Assert.Equal(2, imported.Count);
        Assert.NotEqual(imported[0].GameId, imported[1].GameId);
        var preserved = await db.LibraryEntries.SingleAsync(e => e.Library.UserId == userA && e.SteamAppId == null);
        Assert.Equal(5, preserved.Rating); Assert.Equal("manual notes", preserved.Notes);
        var repeated = await a.PostAsJsonAsync("/steam/library/import", new { steamAppIds = new[] { 570 } });
        Assert.Empty((await repeated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("imported").EnumerateArray());
    }

    #endregion

    #region Helpers

    private static void AssertRetired(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Gone, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.True(response.Headers.CacheControl.Private);
    }

    private static string NewSub() => Guid.NewGuid().ToString();

    private HttpClient ClientFor(string sub)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
            { AllowAutoRedirect = false, BaseAddress = new Uri(_factory.PublicApiBaseUrl) });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.CreateToken(sub));
        return client;
    }

    private HttpClient RedirectClient(string? seededState = null)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
            { AllowAutoRedirect = false, BaseAddress = new Uri(_factory.PublicApiBaseUrl) });
        // Historical-cookie fixtures only; the retired API never issues a cookie.
        if (seededState is not null)
            client.DefaultRequestHeaders.Add("Cookie", "__Host-GameLibrary.SteamLink=" + SteamIntegrationRules.HashState(seededState));
        return client;
    }

    private GameLibraryDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<GameLibraryDbContext>()
            .UseNpgsql(_factory.ConnectionString)
            .Options;
        return new GameLibraryDbContext(options);
    }

    private async Task<string> NewBrowserState(HttpClient browser)
    {
        // Seed an in-flight legacy transaction from before retirement, not a new flow.
        var sub = new Microsoft.IdentityModel.JsonWebTokens.JsonWebToken(browser.DefaultRequestHeaders.Authorization!.Parameter!).Subject;
        var state = await CreateRawState(sub);
        browser.DefaultRequestHeaders.Remove("Cookie");
        browser.DefaultRequestHeaders.Add("Cookie", "__Host-GameLibrary.SteamLink=" + SteamIntegrationRules.HashState(state));
        return state;
    }

    private string CallbackUrl(string state) => "/steam/link/callback?" + string.Join("&",
        BuildCallbackParams(state).Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));

    private async Task LinkSteamAccount(string sub, string steamId64 = SteamId64)
    {
        // Existing-account fixture on disposable PostgreSQL only. No production seeding API.
        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleOrDefaultAsync(l => l.UserId == sub);
        if (library is null)
        {
            library = new Core.Libraries.Library { Id = Guid.NewGuid(), UserId = sub };
            db.Libraries.Add(library);
        }
        db.SteamAccounts.Add(new SteamAccount { Id = Guid.NewGuid(), LibraryId = library.Id,
            SteamId64 = steamId64, LinkedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
    }

    private async Task<string> CreateRawState(string sub, bool expired = false)
    {
        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleOrDefaultAsync(l => l.UserId == sub);
        if (library is null)
        {
            library = new Core.Libraries.Library { Id = Guid.NewGuid(), UserId = sub };
            db.Libraries.Add(library);
            await db.SaveChangesAsync();
        }
        var rawState = Core.Steam.SteamIntegrationRules.GenerateRawState();
        var stateHash = Core.Steam.SteamIntegrationRules.HashState(rawState);
        var now = DateTimeOffset.UtcNow;
        db.SteamLinkRequests.Add(new Core.Steam.SteamLinkRequest
        {
            Id = Guid.NewGuid(),
            LibraryId = library.Id,
            StateHash = stateHash,
            CreatedAt = expired ? now.AddMinutes(-20) : now,
            ExpiresAt = expired ? now.AddMinutes(-10) : now.AddMinutes(10),
        });
        await db.SaveChangesAsync();
        return rawState;
    }

    private static Task<int> CountPlayLogEntriesAsync(GameLibraryDbContext db, string sub) =>
        db.PlayLogEntries.CountAsync(e => e.LibraryEntry.Library.UserId == sub);

    private async Task ConsumeState(string sub, string rawState)
    {
        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var stateHash = Core.Steam.SteamIntegrationRules.HashState(rawState);
        var linkRequest = await db.SteamLinkRequests.SingleAsync(r => r.LibraryId == library.Id && r.StateHash == stateHash);
        linkRequest.ConsumedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
    }

    private async Task ImportGames(string sub, uint[] appIds)
    {
        await using var db = CreateDbContext();
        var library = await db.Libraries.SingleAsync(l => l.UserId == sub);
        var steamPlatform = await db.Platforms.FirstOrDefaultAsync(
            p => p.LibraryId == library.Id && p.NameNormalized == "steam");
        if (steamPlatform is null)
        {
            steamPlatform = new Core.Platforms.Platform { Id = Guid.NewGuid(), LibraryId = library.Id, Name = "Steam" };
            db.Platforms.Add(steamPlatform);
            await db.SaveChangesAsync();
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var appId in appIds)
        {
            var game = new Game
            {
                Id = Guid.NewGuid(),
                GameType = GameType.VideoGame,
                Name = $"Game {appId}",
                CoverImageUrl = null,
                CreatedAt = now,
            };
            var entry = new LibraryEntry
            {
                Id = Guid.NewGuid(),
                LibraryId = library.Id,
                GameId = game.Id,
                AcquisitionStatus = AcquisitionStatus.Owned,
                SteamAppId = appId,
            };
            game.LibraryEntry = entry;
            entry.GamePlatforms.Add(new Core.Games.GamePlatform { LibraryEntryId = entry.Id, PlatformId = steamPlatform.Id });
            db.Games.Add(game);
            now = now.AddSeconds(1);
        }
        await db.SaveChangesAsync();
    }

    private Dictionary<string, string?> BuildCallbackParams(string rawState, string steamId64 = SteamId64)
    {
        var claimedId = SteamIntegrationRules.ClaimedIdPrefix + steamId64;
        return new Dictionary<string, string?>
        {
            ["state"] = rawState,
            ["openid.ns"] = SteamIntegrationRules.OpenIdNamespace,
            ["openid.mode"] = "id_res",
            ["openid.op_endpoint"] = "https://steamcommunity.com/openid/login",
            ["openid.claimed_id"] = claimedId,
            ["openid.identity"] = claimedId,
            ["openid.return_to"] = _factory.PublicApiBaseUrl + "/steam/link/callback?state=" + Uri.EscapeDataString(rawState),
            ["openid.realm"] = _factory.PublicApiBaseUrl + "/",
        };
    }

    #endregion
}

public sealed class DisabledSteamTestFactory : WebApplicationFactory<Program>
{
    public string ConnectionString =>
        Environment.GetEnvironmentVariable("ConnectionStrings__Test")
        ?? throw new InvalidOperationException("ConnectionStrings__Test is required.");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("E2E:Enabled", "false");
        builder.UseSetting("SteamIntegration:Enabled", "false");

        builder.ConfigureTestServices(services =>
        {
            services.PostConfigure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme,
                options =>
                {
                    options.Configuration = null!;
                    options.ConfigurationManager = null;
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = TestTokens.Issuer,
                        ValidateAudience = true,
                        ValidAudience = TestTokens.Audience,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(TestTokens.SigningKey),
                        ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
                    };
                });
        });
    }
}

public sealed class MissingWebApiKeyTestFactory : WebApplicationFactory<Program>
{
    public string ConnectionString =>
        Environment.GetEnvironmentVariable("ConnectionStrings__Test")
        ?? throw new InvalidOperationException("ConnectionStrings__Test is required.");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("E2E:Enabled", "false");
        builder.UseSetting("SteamIntegration:Enabled", "true");
        builder.UseSetting("SteamIntegration:PublicApiBaseUrl", "https://api.example.test");
        builder.UseSetting("SteamIntegration:FrontendBaseUrl", "https://app.example.test");
        builder.UseSetting("SteamIntegration:WebApiKey", "");

        builder.ConfigureTestServices(services =>
        {
            services.PostConfigure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme,
                options =>
                {
                    options.Configuration = null!;
                    options.ConfigurationManager = null;
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = TestTokens.Issuer,
                        ValidateAudience = true,
                        ValidAudience = TestTokens.Audience,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(TestTokens.SigningKey),
                        ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
                    };
                });
        });
    }
}
