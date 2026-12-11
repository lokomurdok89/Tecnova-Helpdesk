using Helpdesk.Api.Tests.Identity;
using Helpdesk.Domain.Tickets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using Xunit;
using static Helpdesk.Api.Tests.Tickets.TicketsHttp;

namespace Helpdesk.Api.Tests.Tickets;

public sealed class TicketStatusTransactionTests
{
    [Fact]
    public async Task FailureOnLaterStepRollsBackTicketAndTheEarlierNewStep()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        var clock = new TicketTestClock();
        using var host = fixture.CreateHost(configureServices: services => services.AddSingleton<TimeProvider>(clock));
        using var client = host.CreateClient();
        await AuthenticateAsync(client, fixture);
        var original = await CreateAsync(client);
        var id = original.GetProperty("id").GetInt32();
        clock.Advance(TimeSpan.FromMinutes(1));
        using var initial = await client.PatchAsJsonAsync(StatusPath(id), new { status = "InProgress" });
        var before = await ReadAsync(initial, HttpStatusCode.OK);
        var earlier = Assert.Single(await ReadTransitionsAsync(fixture, id));

        await using (var db = fixture.Open())
        {
            // The third step only fails if the second step already exists inside the write transaction.
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TRIGGER reject_later_status_step
                BEFORE INSERT ON TicketStatusTransitions
                WHEN NEW.Sequence = 3 AND EXISTS (
                    SELECT 1 FROM TicketStatusTransitions WHERE TicketId = NEW.TicketId AND Sequence = 2
                )
                BEGIN
                    SELECT RAISE(ABORT, 'synthetic later transition failure');
                END;
                """);
        }

        clock.Advance(TimeSpan.FromMinutes(1));
        using var failure = await client.PatchAsJsonAsync(StatusPath(id), new { status = "Closed" });
        var problem = await IdentityHttp.AssertProblemAsync(failure, HttpStatusCode.InternalServerError, "Error interno del servidor");
        AssertFields(problem, "status", "title", "traceId");

        await using var reopened = fixture.Open();
        var actual = await reopened.Tickets.AsNoTracking().SingleAsync(ticket => ticket.Id == id);
        Assert.Equal(TicketStatus.InProgress, actual.Status);
        Assert.Equal(before.GetProperty("updatedAt").GetDateTime(), actual.UpdatedAt.UtcDateTime);
        Assert.Equal(1, actual.LastStatusSequence);
        Assert.Equal(earlier, Assert.Single(await ReadTransitionsAsync(fixture, id)));
    }
}
