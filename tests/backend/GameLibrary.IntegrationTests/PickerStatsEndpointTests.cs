using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GameLibrary.Api.RandomPicker;
using GameLibrary.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace GameLibrary.IntegrationTests;

// Spec 035 (GL-22): read-only Picker statistics over the spec 032 history tables.
[Collection("Database")]
public sealed class PickerStatsEndpointTests(RandomPickerTestFactory factory)
    : IClassFixture<RandomPickerTestFactory>, IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await using var db = Db();
        await db.Database.MigrateAsync();
    }
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task RequiresAuthenticationAndEmptyUserGetsZerosWithoutCreatingALibrary()
    {
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/random-picker/stats")).StatusCode);
        var user = Guid.NewGuid().ToString();
        using var client = Client(user);
        var stats = await Stats(client);
        Assert.Equal(0, stats.Rounds);
        Assert.Equal(0, stats.Suggestions);
        Assert.Null(stats.SkipRate);
        Assert.Null(stats.AverageAttemptsPerDecision);
        Assert.Null(stats.FirstPickRate);
        Assert.Empty(stats.MostSuggested);
        Assert.Empty(stats.MostSkipped);
        Assert.Empty(stats.MostSelected);
        await using var db = Db();
        Assert.False(await db.Libraries.AnyAsync(l => l.UserId == user));
    }

    [Fact]
    public async Task ComputesRatesFromVerdictsOnlyAndRanksGames()
    {
        var user = Guid.NewGuid().ToString();
        using var client = Client(user);
        using var other = Client(Guid.NewGuid().ToString());
        await Create(other, "Elsewhere");
        foreach (var name in new[] { "A", "B", "C" }) await Create(client, name);

        // Round 1: Skip, Skip, Select on attempt 3.
        var r = await Pick(client, 0);
        r = await Read(await Mutate(client, "skip", r.Revision));
        r = await Read(await Mutate(client, "skip", r.Revision));
        var thirdName = r.Result!.Name;
        r = (await (await Mutate(client, "select", r.Revision)).Content.ReadFromJsonAsync<SelectResult>())!.Round;
        // Round 2: Select on attempt 1.
        r = await Pick(client, r.Revision);
        var firstName = r.Result!.Name;
        r = (await (await Mutate(client, "select", r.Revision)).Content.ReadFromJsonAsync<SelectResult>())!.Round;
        // Round 3: Pick then Start over (Dismissed, not a rejection).
        r = await Pick(client, r.Revision);
        r = await Read(await Mutate(client, "reset", r.Revision));
        // Round 4: left open with one Pending suggestion.
        await Pick(client, r.Revision);

        var stats = await Stats(client);
        Assert.Equal(4, stats.Rounds);
        Assert.Equal(2, stats.DecidedRounds);
        Assert.Equal(1, stats.StartedOverRounds);
        Assert.Equal(1, stats.OpenRounds);
        Assert.Equal(6, stats.Suggestions);
        Assert.Equal(2, stats.Skips);
        Assert.Equal(2, stats.Selections);
        Assert.Equal(0.5, stats.SkipRate);           // 2 skipped / (2 skipped + 2 selected)
        Assert.Equal(2.0, stats.AverageAttemptsPerDecision); // (3 + 1) / 2
        Assert.Equal(0.5, stats.FirstPickRate);

        Assert.Equal(6, stats.MostSuggested.Sum(g => g.Suggested));
        Assert.True(stats.MostSuggested.Count <= 3);
        Assert.Equal(stats.MostSuggested.Select(g => g.Suggested).OrderByDescending(x => x), stats.MostSuggested.Select(g => g.Suggested));
        Assert.Equal(2, stats.MostSkipped.Sum(g => g.Skipped));
        Assert.All(stats.MostSkipped, g => Assert.True(g.Skipped > 0));
        Assert.All(stats.MostSelected, g => Assert.True(g.Selected > 0));
        Assert.Equal(2, stats.MostSelected.Sum(g => g.Selected));
        Assert.Contains(thirdName, stats.MostSelected.Select(g => g.Name));
        Assert.Contains(firstName, stats.MostSelected.Select(g => g.Name));
        Assert.DoesNotContain("Elsewhere", stats.MostSuggested.Select(g => g.Name));
        Assert.All(stats.MostSuggested, g => Assert.False(g.Removed));
    }

    [Fact]
    public async Task ListsKeepTopFiveBreakingTiesByName()
    {
        using var client = Client(Guid.NewGuid().ToString());
        for (var i = 6; i >= 0; i--) await Create(client, $"G{i}");
        var r = await Pick(client, 0);
        for (var i = 0; i < 6; i++) r = await Read(await Mutate(client, "skip", r.Revision));

        var stats = await Stats(client);
        Assert.Equal(7, stats.Suggestions);
        Assert.Equal(1.0, stats.SkipRate);
        Assert.Null(stats.AverageAttemptsPerDecision);
        Assert.Empty(stats.MostSelected);
        // Every game was suggested once: the tie is broken by name.
        Assert.Equal(new[] { "G0", "G1", "G2", "G3", "G4" }, stats.MostSuggested.Select(g => g.Name));
        Assert.Equal(5, stats.MostSkipped.Count);
        var skippedNames = stats.MostSkipped.Select(g => g.Name).ToArray();
        Assert.DoesNotContain(r.Result!.Name, skippedNames); // still Pending, never skipped
        Assert.Equal(skippedNames.OrderBy(n => n, StringComparer.Ordinal), skippedNames);
        Assert.All(stats.MostSkipped, g => Assert.Equal(1, g.Skipped));
    }

    [Fact]
    public async Task RemovedGameAppearsWithStoredName()
    {
        using var client = Client(Guid.NewGuid().ToString());
        await Create(client, "Gone");
        await Create(client, "Kept");
        var r = await Pick(client, 0);
        var first = r.Result!;
        r = await Read(await Mutate(client, "skip", r.Revision));
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/board-games/{first.GameId}")).StatusCode);

        var skipped = Assert.Single((await Stats(client)).MostSkipped);
        Assert.Equal(first.LibraryEntryId, skipped.LibraryEntryId);
        Assert.Equal(first.Name, skipped.Name);
        Assert.True(skipped.Removed);
        Assert.Null(skipped.CoverImageUrl);
        Assert.Equal("BoardGame", skipped.GameType);
    }

    private GameLibraryDbContext Db() => new(new DbContextOptionsBuilder<GameLibraryDbContext>().UseNpgsql(factory.ConnectionString).Options);
    private HttpClient Client(string user)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.CreateToken(user));
        return client;
    }
    private static async Task<PickerStatsResponse> Stats(HttpClient client)
    {
        var response = await client.GetAsync("/random-picker/stats");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
        return (await response.Content.ReadFromJsonAsync<PickerStatsResponse>())!;
    }
    private static Task<HttpResponseMessage> Mutate(HttpClient client, string action, long revision) =>
        client.PostAsJsonAsync($"/random-picker/rounds/All/{action}", new { roundRevision = revision, operationId = Guid.NewGuid() });
    private static async Task<PickerRoundResponse> Read(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PickerRoundResponse>())!;
    }
    private static async Task<PickerRoundResponse> Pick(HttpClient client, long revision)
    {
        var response = await client.PostAsJsonAsync("/random-picker/pick", new
        { mode = "All", roundRevision = revision, operationId = Guid.NewGuid(), shownLibraryEntryIds = Array.Empty<Guid>() });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<RandomPickerPickResponse>())!.Round!;
    }
    private static async Task Create(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/board-games", new
        { name, acquisitionStatus = "Owned", minimumPlayers = 1, maximumPlayers = 4, rating = 4 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
    private sealed record SelectResult(PickerRoundResponse Round);
}
