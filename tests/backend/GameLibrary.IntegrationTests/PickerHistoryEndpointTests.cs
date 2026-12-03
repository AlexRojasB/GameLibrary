using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GameLibrary.Api.RandomPicker;
using GameLibrary.Core.Data;
using GameLibrary.Core.Data.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;

namespace GameLibrary.IntegrationTests;

// Spec 032 (GL-16 persistent history): rounds, suggestions, explicit Skip, Select closes.
[Collection("Database")]
public sealed class PickerHistoryEndpointTests(RandomPickerTestFactory factory)
    : IClassFixture<RandomPickerTestFactory>, IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await using var db = Db();
        await db.Database.MigrateAsync();
    }
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task EndpointsRequireAuthenticationAndHistoryReadDoesNotCreateLibrary()
    {
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/random-picker/history")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/random-picker/rounds/All/skip", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/random-picker/rounds/All/select", new { })).StatusCode);
        var user = Guid.NewGuid().ToString();
        using var client = Client(user);
        var page = await History(client);
        Assert.Empty(page.Rounds);
        Assert.Null(page.NextCursor);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/random-picker/history?cursor=bad")).StatusCode);
        await using var db = Db();
        Assert.False(await db.Libraries.AnyAsync(l => l.UserId == user));
    }

    [Fact]
    public async Task SkipRecordsRejectionLeavingDoesNotAndSelectClosesTheRound()
    {
        var user = Guid.NewGuid().ToString();
        using var client = Client(user);
        await Create(client, "BoardGame", "One");
        await Create(client, "BoardGame", "Two");
        await Create(client, "BoardGame", "Three");
        var first = await Pick(client, "BoardGames", 0);
        var second = await Read(await Mutate(client, "BoardGames", "skip", 1));
        Assert.NotEqual(first.Result!.GameId, second.Result!.GameId);
        Assert.Equal(2, second.History.Count);

        // Leaving and returning (new client) recovers the proposal; nothing is rejected.
        using var returning = Client(user);
        var recovered = await Get(returning, "BoardGames");
        Assert.Equal(second.Result.GameId, recovered.Result!.GameId);
        var open = Assert.Single((await History(returning)).Rounds);
        Assert.Null(open.Outcome);
        Assert.Null(open.EndedAt);
        Assert.Equal(new[] { "Skipped", "Pending" }, open.Suggestions.Select(s => s.Disposition));

        var selectResponse = await Mutate(returning, "BoardGames", "select", recovered.Revision);
        Assert.True(selectResponse.IsSuccessStatusCode, await selectResponse.Content.ReadAsStringAsync());
        var selected = (await selectResponse.Content.ReadFromJsonAsync<SelectResult>())!;
        Assert.Equal(second.Result.GameId, selected.CurrentlyPlaying.BoardGame!.GameId);
        Assert.Null(selected.Round.Result);
        Assert.Empty(selected.Round.History);
        Assert.Empty(selected.Round.ShownLibraryEntryIds);

        var closed = Assert.Single((await History(client)).Rounds);
        Assert.Equal("Selected", closed.Outcome);
        Assert.NotNull(closed.EndedAt);
        Assert.Equal("BoardGames", closed.Mode);
        Assert.Equal(new[] { 1, 2 }, closed.Suggestions.Select(s => s.Attempt));
        Assert.Equal(new[] { "Skipped", "Selected" }, closed.Suggestions.Select(s => s.Disposition));
        Assert.Equal(new[] { first.Result.GameId, second.Result.GameId }, closed.Suggestions.Select(s => s.GameId));
        Assert.All(closed.Suggestions, s => Assert.NotNull(s.ResolvedAt));

        // The next Pick opens a fresh round.
        var next = await Pick(client, "BoardGames", selected.Round.Revision);
        Assert.NotNull(next.Result);
        Assert.Equal(2, (await History(client)).Rounds.Count);
    }

    [Fact]
    public async Task FilterEditsStartOverAndStaleProposalsAreDismissedNotSkipped()
    {
        using var client = Client(Guid.NewGuid().ToString());
        await Create(client, "BoardGame", "A");
        await Create(client, "BoardGame", "B");
        await Create(client, "BoardGame", "C");
        await Pick(client, "All", 0);
        var filtered = await Read(await client.PutAsJsonAsync("/random-picker/rounds/All", new
        { mode = "All", playerCount = 2, roundRevision = 1, operationId = Guid.NewGuid() }));
        Assert.Null(filtered.Result);
        var picked = await Pick(client, "All", filtered.Revision, playerCount: 2);
        // Delete the proposal: the next Pick dismisses it rather than counting a rejection.
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/board-games/{picked.Result!.GameId}")).StatusCode);
        var afterDelete = await Pick(client, "All", picked.Revision, playerCount: 2);
        var reset = await Read(await Mutate(client, "All", "reset", afterDelete.Revision));
        Assert.Empty(reset.History);

        var round = Assert.Single((await History(client)).Rounds);
        Assert.Equal("StartedOver", round.Outcome);
        Assert.Equal(new[] { "Dismissed", "Dismissed", "Dismissed" }, round.Suggestions.Select(s => s.Disposition));
        var removed = round.Suggestions[1];
        Assert.True(removed.Removed);
        Assert.Equal(picked.Result.Name, removed.Name);
        Assert.Null(removed.CoverImageUrl);

        // Start over without an open round records nothing new.
        await Read(await Mutate(client, "All", "reset", reset.Revision));
        Assert.Single((await History(client)).Rounds);
    }

    [Fact]
    public async Task SkipAndSelectNeedAProposalAndSelectRevalidatesIt()
    {
        using var client = Client(Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.BadRequest, (await Mutate(client, "All", "skip", 0)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Mutate(client, "All", "select", 0)).StatusCode);
        await Create(client, "BoardGame", "Only");
        var picked = await Pick(client, "All", 0);
        Assert.Equal(HttpStatusCode.Conflict, (await Mutate(client, "All", "skip", 0)).StatusCode);

        // Skip on the last candidate is still recorded; the round stays open with no proposal.
        var exhausted = await Read(await Mutate(client, "All", "skip", picked.Revision));
        Assert.Equal("ALL_ALREADY_SHOWN", exhausted.State);
        Assert.Null(exhausted.Result);
        Assert.Equal(HttpStatusCode.BadRequest, (await Mutate(client, "All", "select", exhausted.Revision)).StatusCode);
        var round = Assert.Single((await History(client)).Rounds);
        Assert.Null(round.Outcome);
        Assert.Equal("Skipped", Assert.Single(round.Suggestions).Disposition);

        var reset = await Read(await Mutate(client, "All", "reset", exhausted.Revision));
        var again = await Pick(client, "All", reset.Revision);
        await using (var db = Db())
            await db.LibraryEntries.Where(e => e.GameId == again.Result!.GameId)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.IsExcludedFromPicker, true));
        Assert.Equal(HttpStatusCode.Conflict, (await Mutate(client, "All", "select", again.Revision)).StatusCode);
        var slots = await client.GetFromJsonAsync<SlotsResult>("/currently-playing");
        Assert.Null(slots!.BoardGame);
    }

    [Fact]
    public async Task ReplayedSkipIsIdempotentAndHistoryIsOwnerScopedAndPaged()
    {
        using var owner = Client(Guid.NewGuid().ToString());
        using var other = Client(Guid.NewGuid().ToString());
        for (var i = 0; i < 4; i++) await Create(owner, "BoardGame", $"G{i}");
        var picked = await Pick(owner, "All", 0);
        var operation = Guid.NewGuid();
        var once = await Read(await Mutate(owner, "All", "skip", picked.Revision, operation));
        var twice = await Read(await Mutate(owner, "All", "skip", picked.Revision, operation));
        Assert.Equal(once.Revision, twice.Revision);
        Assert.Equal(once.Result!.GameId, twice.Result!.GameId);
        Assert.Equal(2, Assert.Single((await History(owner)).Rounds).Suggestions.Count);
        Assert.Empty((await History(other)).Rounds);

        // Three rounds, two per page.
        var reset = await Read(await Mutate(owner, "All", "reset", once.Revision));
        var p2 = await Pick(owner, "All", reset.Revision);
        reset = await Read(await Mutate(owner, "All", "reset", p2.Revision));
        await Pick(owner, "All", reset.Revision);
        var first = await History(owner, "?limit=2");
        Assert.Equal(2, first.Rounds.Count);
        Assert.Null(first.Rounds[0].Outcome);
        Assert.NotNull(first.NextCursor);
        var second = await History(owner, $"?limit=2&cursor={Uri.EscapeDataString(first.NextCursor!)}");
        var last = Assert.Single(second.Rounds);
        Assert.Null(second.NextCursor);
        Assert.Equal(2, last.Suggestions.Count);
        Assert.DoesNotContain(last.Id, first.Rounds.Select(r => r.Id));
    }

    [Fact]
    public async Task DatabaseAllowsOneOpenRoundPerModeAndOnePendingSuggestion()
    {
        var user = Guid.NewGuid().ToString();
        using var client = Client(user);
        await Create(client, "BoardGame", "X");
        await Pick(client, "All", 0);
        await using var db = Db();
        var round = await db.PickerHistoryRounds.Include(r => r.Suggestions).SingleAsync(r => r.Library.UserId == user);
        var duplicateOpen = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO picker_history_rounds(id,library_id,mode,started_at,filters)
            VALUES ({Guid.NewGuid()},{round.LibraryId},'All',now(),{"{}"}::jsonb)
            """));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicateOpen.SqlState);
        var pending = round.Suggestions.Single();
        var duplicatePending = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO picker_suggestions(id,round_id,library_id,attempt,library_entry_id,game_id,game_type,game_name,suggested_at,disposition)
            VALUES ({Guid.NewGuid()},{round.Id},{round.LibraryId},2,{pending.LibraryEntryId},{pending.GameId},'BoardGame','X',now(),'Pending')
            """));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicatePending.SqlState);
        var badOutcome = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE picker_history_rounds SET outcome='Selected' WHERE id={round.Id}"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, badOutcome.SqlState);
    }

    [Fact]
    public void MigrationIsAdditive()
    {
        var operations = new AddPickerHistory().UpOperations;
        Assert.Equal(new[] { "picker_history_rounds", "picker_suggestions" },
            operations.OfType<CreateTableOperation>().Select(t => t.Name));
        Assert.Equal("history_round_id", Assert.Single(operations.OfType<AddColumnOperation>()).Name);
        Assert.Empty(operations.OfType<DropColumnOperation>());
        Assert.Empty(operations.OfType<DropTableOperation>());
        Assert.Empty(operations.OfType<SqlOperation>());
    }

    private GameLibraryDbContext Db() => new(new DbContextOptionsBuilder<GameLibraryDbContext>().UseNpgsql(factory.ConnectionString).Options);
    private HttpClient Client(string user)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.CreateToken(user));
        return client;
    }
    private static async Task<PickerHistoryResponse> History(HttpClient client, string query = "")
    {
        var response = await client.GetAsync($"/random-picker/history{query}");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
        return (await response.Content.ReadFromJsonAsync<PickerHistoryResponse>())!;
    }
    private static Task<HttpResponseMessage> Mutate(HttpClient client, string mode, string action, long revision, Guid? operation = null) =>
        client.PostAsJsonAsync($"/random-picker/rounds/{mode}/{action}", new { roundRevision = revision, operationId = operation ?? Guid.NewGuid() });
    private static async Task<PickerRoundResponse> Get(HttpClient client, string mode) =>
        await Read(await client.GetAsync($"/random-picker/rounds/{mode}"));
    private static async Task<PickerRoundResponse> Read(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PickerRoundResponse>())!;
    }
    private static async Task<PickerRoundResponse> Pick(HttpClient client, string mode, long revision, int? playerCount = null)
    {
        var response = await client.PostAsJsonAsync("/random-picker/pick", new
        { mode, roundRevision = revision, operationId = Guid.NewGuid(), playerCount, shownLibraryEntryIds = Array.Empty<Guid>() });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<RandomPickerPickResponse>())!.Round!;
    }
    private static async Task Create(HttpClient client, string type, string name)
    {
        var response = await client.PostAsJsonAsync("/board-games", new
        { name, acquisitionStatus = "Owned", minimumPlayers = 1, maximumPlayers = 4, rating = 4 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
    private sealed record Slot(Guid GameId);
    private sealed record SlotsResult(Slot? VideoGame, Slot? BoardGame);
    private sealed record SelectResult(PickerRoundResponse Round, SlotsResult CurrentlyPlaying);
}
