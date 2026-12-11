using Helpdesk.Api.Tests.Identity;
using Helpdesk.Domain.Tickets;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Xunit;
using static Helpdesk.Api.Tests.Tickets.TicketsHttp;

namespace Helpdesk.Api.Tests.Tickets;

public sealed class TicketStatusTests
{
    [Fact]
    public async Task CompoundAdvancePersistsEveryStepWithServerActorAndRepeatingClosedDoesNotWrite()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        var clock = new TicketTestClock();
        using var host = fixture.CreateHost(configureServices: services => services.AddSingleton<TimeProvider>(clock));
        using var client = host.CreateClient();
        await AuthenticateAsync(client, fixture);
        var original = await CreateAsync(client);
        var id = original.GetProperty("id").GetInt32();
        var actor = original.GetProperty("createdBy").GetString()!;
        clock.Advance(TimeSpan.FromMinutes(2));
        var changedAt = clock.GetUtcNow();

        using var change = await client.PatchAsJsonAsync(StatusPath(id), new { status = "Closed", changedBy = "not-the-owner" });
        var closed = await ReadAsync(change, HttpStatusCode.OK);
        AssertFields(closed, "id", "title", "description", "priority", "status", "createdAt", "updatedAt", "createdBy");
        Assert.Equal("Closed", closed.GetProperty("status").GetString());
        Assert.Equal(actor, closed.GetProperty("createdBy").GetString());
        Assert.Equal(changedAt.UtcDateTime, closed.GetProperty("updatedAt").GetDateTime());
        var history = new[]
        {
            new TicketStatusTransition(id, 1, TicketStatus.Open, TicketStatus.InProgress, changedAt, actor),
            new TicketStatusTransition(id, 2, TicketStatus.InProgress, TicketStatus.Resolved, changedAt, actor),
            new TicketStatusTransition(id, 3, TicketStatus.Resolved, TicketStatus.Closed, changedAt, actor)
        };
        Assert.Equal(history, await ReadTransitionsAsync(fixture, id));

        clock.Advance(TimeSpan.FromMinutes(1));
        using var repeat = await client.PatchAsJsonAsync(StatusPath(id), new { status = "Closed" });
        Assert.Equal(closed.GetRawText(), (await ReadAsync(repeat, HttpStatusCode.OK)).GetRawText());
        using var forbidden = await client.PatchAsJsonAsync(StatusPath(id), new { status = "Resolved" });
        var conflict = await IdentityHttp.AssertProblemAsync(forbidden, HttpStatusCode.Conflict, "Transición de estado no permitida");
        AssertFields(conflict, "status", "title", "traceId");
        using var persisted = await client.GetAsync($"{TicketsPath}/{id}");
        Assert.Equal(closed.GetRawText(), (await ReadAsync(persisted, HttpStatusCode.OK)).GetRawText());
        Assert.Equal(history, await ReadTransitionsAsync(fixture, id));
    }

    [Fact]
    public async Task ResolvedCanReturnToInProgressButCannotReopenAsOpen()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        var clock = new TicketTestClock();
        using var host = fixture.CreateHost(configureServices: services => services.AddSingleton<TimeProvider>(clock));
        using var client = host.CreateClient();
        await AuthenticateAsync(client, fixture);
        var original = await CreateAsync(client);
        var id = original.GetProperty("id").GetInt32();
        using var resolve = await client.PatchAsJsonAsync(StatusPath(id), new { status = "Resolved" });
        var resolved = await ReadAsync(resolve, HttpStatusCode.OK);
        Assert.Equal("Resolved", resolved.GetProperty("status").GetString());
        var before = await ReadTransitionsAsync(fixture, id);
        Assert.Equal(2, before.Length);

        clock.Advance(TimeSpan.FromMinutes(1));
        using var reopen = await client.PatchAsJsonAsync(StatusPath(id), new { status = "InProgress" });
        var resumed = await ReadAsync(reopen, HttpStatusCode.OK);
        Assert.Equal("InProgress", resumed.GetProperty("status").GetString());
        Assert.Equal(clock.GetUtcNow().UtcDateTime, resumed.GetProperty("updatedAt").GetDateTime());
        var history = before.Append(new TicketStatusTransition(id, 3, TicketStatus.Resolved, TicketStatus.InProgress,
            clock.GetUtcNow(), original.GetProperty("createdBy").GetString()!)).ToArray();
        Assert.Equal(history, await ReadTransitionsAsync(fixture, id));

        clock.Advance(TimeSpan.FromMinutes(1));
        using var forbidden = await client.PatchAsJsonAsync(StatusPath(id), new { status = "Open" });
        await IdentityHttp.AssertProblemAsync(forbidden, HttpStatusCode.Conflict, "Transición de estado no permitida");
        using var persisted = await client.GetAsync($"{TicketsPath}/{id}");
        Assert.Equal(resumed.GetRawText(), (await ReadAsync(persisted, HttpStatusCode.OK)).GetRawText());
        Assert.Equal(history, await ReadTransitionsAsync(fixture, id));
    }

    [Fact]
    public async Task ForeignAndMissingTicketsReturnSame404AndDoNotWrite()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost();
        using var owner = host.CreateClient();
        using var other = host.CreateClient();
        await AuthenticateAsync(owner, fixture);
        await AuthenticateAsync(other, fixture, second: true);
        var original = await CreateAsync(owner);
        var id = original.GetProperty("id").GetInt32();

        foreach (var target in new[] { id, int.MaxValue })
        {
            using var patch = await other.PatchAsJsonAsync(StatusPath(target), new { status = "Closed" });
            var problem = await IdentityHttp.AssertProblemAsync(patch, HttpStatusCode.NotFound, "Ticket no encontrado");
            AssertFields(problem, "status", "title", "traceId");
        }

        using var persisted = await owner.GetAsync($"{TicketsPath}/{id}");
        Assert.Equal(original.GetRawText(), (await ReadAsync(persisted, HttpStatusCode.OK)).GetRawText());
        Assert.Empty(await ReadTransitionsAsync(fixture, id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-token")]
    public async Task MissingOrInvalidBearerCannotChangeStatusOrOpenSqlite(string? token)
    {
        using var fixture = new IdentityApiFixture();
        using var host = fixture.CreateHost("Production");
        using var client = host.CreateClient();
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        using var patch = await client.PatchAsJsonAsync(StatusPath(42), new { status = "Closed" });
        await IdentityHttp.AssertProblemAsync(patch, HttpStatusCode.Unauthorized, "Autenticación requerida");
        Assert.False(File.Exists(fixture.DatabasePath));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"status\":\"Reopened\"}")]
    [InlineData("{\"status\":\"3\"}")]
    [InlineData("{\"sTaTuS\":3}")]
    public async Task InvalidStatusReturns400AndDoesNotChangeTicket(string body)
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost();
        using var client = host.CreateClient();
        await AuthenticateAsync(client, fixture);
        var original = await CreateAsync(client);
        var id = original.GetProperty("id").GetInt32();

        using var message = new HttpRequestMessage(HttpMethod.Patch, StatusPath(id))
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        using var patch = await client.SendAsync(message);
        var invalid = await IdentityHttp.AssertProblemAsync(patch, HttpStatusCode.BadRequest, "Error de validación");
        AssertFields(invalid.GetProperty("errors"), "status");
        using var persisted = await client.GetAsync($"{TicketsPath}/{id}");
        Assert.Equal(original.GetRawText(), (await ReadAsync(persisted, HttpStatusCode.OK)).GetRawText());
        Assert.Empty(await ReadTransitionsAsync(fixture, id));
    }
}
