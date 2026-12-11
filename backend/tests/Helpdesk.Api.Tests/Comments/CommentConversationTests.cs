using Helpdesk.Api.Tests.Identity;
using Helpdesk.Api.Tests.Tickets;
using Helpdesk.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using static Helpdesk.Api.Tests.Tickets.TicketsHttp;

namespace Helpdesk.Api.Tests.Comments;

public sealed class CommentConversationTests
{
    [Fact]
    public async Task OwnerGetsAnEmptyArrayThenSavesWithServerIdentityAndUtcEvenWhenClosed()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        var clock = new TicketTestClock();
        using var host = fixture.CreateHost(configureServices: services => services.AddSingleton<TimeProvider>(clock));
        using var owner = host.CreateClient();
        using var other = host.CreateClient();
        await AuthenticateAsync(owner, fixture);
        await AuthenticateAsync(other, fixture, second: true);
        var ticket = await CreateAsync(owner);
        var id = Id(ticket);
        var otherTicket = await CreateAsync(other);
        var path = CommentsPath(id);
        using var before = await owner.GetAsync(path);
        Assert.Empty((await ReadAsync(before, HttpStatusCode.OK)).EnumerateArray());
        using var closed = await owner.PatchAsJsonAsync(StatusPath(id), new { status = "Closed" });
        var previous = await ReadAsync(closed, HttpStatusCode.OK);
        clock.Advance(TimeSpan.FromMinutes(1));
        const string comment = "  Ya funciona después del reinicio.  ";
        var forged = new
        {
            id = -1, ticketId = Id(otherTicket), comment, createdBy = otherTicket.GetProperty("createdBy").GetString(),
            createdAt = "2030-01-01T00:00:00Z"
        };

        using var response = await owner.PostAsJsonAsync(path, forged);
        var stored = await ReadAsync(response, HttpStatusCode.Created);
        AssertFields(stored, "id", "ticketId", "comment", "createdAt", "createdBy");
        Assert.True(Id(stored) > 0);
        Assert.Equal(id, stored.GetProperty("ticketId").GetInt32());
        Assert.Equal(comment, stored.GetProperty("comment").GetString());
        Assert.Equal(ticket.GetProperty("createdBy").GetString(), stored.GetProperty("createdBy").GetString());
        Assert.EndsWith("Z", stored.GetProperty("createdAt").GetString());
        Assert.Equal(clock.GetUtcNow().UtcDateTime, stored.GetProperty("createdAt").GetDateTime());

        using var conversation = await owner.GetAsync(path);
        var listed = Assert.Single((await ReadAsync(conversation, HttpStatusCode.OK)).EnumerateArray());
        Assert.Equal(stored.GetRawText(), listed.GetRawText());
        using var unchanged = await owner.GetAsync($"{TicketsPath}/{id}");
        Assert.Equal(previous.GetRawText(), (await ReadAsync(unchanged, HttpStatusCode.OK)).GetRawText());
        await using var db = fixture.Open();
        var row = await db.Comments.AsNoTracking().SingleAsync();
        Assert.Equal((Id(stored), id, comment, clock.GetUtcNow(), ticket.GetProperty("createdBy").GetString()),
            (row.Id, row.TicketId, row.Text, row.CreatedAt, row.CreatedBy));
    }

    [Fact]
    public async Task ConversationUsesTimeThenIdAndPermissionOfParentRatherThanCommentAuthor()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        var clock = new TicketTestClock();
        using var host = fixture.CreateHost(configureServices: services => services.AddSingleton<TimeProvider>(clock));
        using var owner = host.CreateClient();
        using var other = host.CreateClient();
        await AuthenticateAsync(owner, fixture);
        await AuthenticateAsync(other, fixture, second: true);
        var id = Id(await CreateAsync(owner));
        var otherTicket = await CreateAsync(other);
        var path = CommentsPath(id);
        var tiedFirst = await PostAsync(owner, path, "primero");
        var tiedSecond = await PostAsync(owner, path, "segundo");
        await PostAsync(other, CommentsPath(Id(otherTicket)), "otro ticket");

        int earliestId;
        await using (var db = fixture.Open())
        {
            var earliest = new TicketComment
            {
                TicketId = id, Text = "anterior", CreatedAt = clock.GetUtcNow().AddMinutes(-1),
                CreatedBy = otherTicket.GetProperty("createdBy").GetString()!
            };
            db.Comments.Add(earliest);
            await db.SaveChangesAsync();
            earliestId = earliest.Id;
        }

        using var response = await owner.GetAsync(path);
        var comments = (await ReadAsync(response, HttpStatusCode.OK)).EnumerateArray().ToArray();
        Assert.Equal(new[] { earliestId, Id(tiedFirst), Id(tiedSecond) }, comments.Select(Id));
        Assert.Equal(otherTicket.GetProperty("createdBy").GetString(), comments[0].GetProperty("createdBy").GetString());
        using var denied = await other.GetAsync(path);
        await IdentityHttp.AssertProblemAsync(denied, HttpStatusCode.NotFound, "Ticket no encontrado");
    }

    private static async Task<JsonElement> PostAsync(HttpClient client, string path, string comment)
    {
        using var response = await client.PostAsJsonAsync(path, new { comment });
        return await ReadAsync(response, HttpStatusCode.Created);
    }

    private static int Id(JsonElement item) => item.GetProperty("id").GetInt32();
}
