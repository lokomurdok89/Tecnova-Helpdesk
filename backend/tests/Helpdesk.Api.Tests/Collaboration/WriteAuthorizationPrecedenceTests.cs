using Helpdesk.Api.Tests.Identity;
using Helpdesk.Domain.Tickets;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Xunit;
using static Helpdesk.Api.Tests.Tickets.TicketsHttp;

namespace Helpdesk.Api.Tests.Collaboration;

public sealed class WriteAuthorizationPrecedenceTests
{
    [Fact]
    public async Task AuthorizationPrecedesSemanticValidationAndDeniedRequestsDoNotMutateTheTicket()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost();
        using var owner = host.CreateClient();
        using var other = host.CreateClient();
        using var support = host.CreateClient();
        await AuthenticateAsync(owner, fixture);
        await AuthenticateAsync(other, fixture, second: true);
        await AuthenticateSupportAsync(support, fixture);
        var ticket = await CreateAsync(owner);
        var id = ticket.GetProperty("id").GetInt32();
        var resource = $"{TicketsPath}/{id}";
        var details = new { title = "x", description = "La descripción cumple la validación.", priority = "High" };
        var create = (HttpMethod.Post, TicketsPath, (object)details, "title");
        var edit = (HttpMethod.Put, resource, (object)details, "title");
        var status = (HttpMethod.Patch, StatusPath(id), (object)new { status = "Unknown" }, "status");
        var comment = (HttpMethod.Post, CommentsPath(id), (object)new { comment = "x" }, "comment");

        await AssertProblemsAsync(owner, HttpStatusCode.BadRequest, "Error de validación", create, edit, status, comment);
        await AssertProblemsAsync(other, HttpStatusCode.NotFound, "Ticket no encontrado", edit, status, comment);
        await AssertProblemsAsync(other, HttpStatusCode.NotFound, "Ticket no encontrado",
            (HttpMethod.Post, CommentsPath(int.MaxValue), comment.Item3, "comment"));
        using (var assigned = await owner.PutAsync(resource + "/support", null))
            await ReadAsync(assigned, HttpStatusCode.OK);

        await AssertProblemsAsync(support, HttpStatusCode.Forbidden, "Acceso denegado", create, edit, status);
        await AssertProblemsAsync(support, HttpStatusCode.BadRequest, "Error de validación", comment);
        using (var broken = new StringContent("{", Encoding.UTF8, "application/json"))
        using (var malformed = await support.PostAsync(TicketsPath, broken))
            await IdentityHttp.AssertProblemAsync(malformed, HttpStatusCode.BadRequest, "Error de validación");

        using (var revoked = await owner.DeleteAsync(resource + "/support"))
            await ReadAsync(revoked, HttpStatusCode.OK);
        await AssertProblemsAsync(support, HttpStatusCode.NotFound, "Ticket no encontrado", edit, status, comment);

        var ownerId = (await ReadSessionAsync(owner)).GetProperty("id").GetString();
        var supportId = (await ReadSessionAsync(support)).GetProperty("id").GetString();
        await using (var db = fixture.Open())
        {
            await db.Users.Where(account => account.Id == ownerId || account.Id == supportId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.IsEnabled, false));
        }

        foreach (var disabled in new[] { owner, support })
        {
            await AssertProblemsAsync(disabled, HttpStatusCode.Unauthorized, "Autenticación requerida",
                create, edit, status, comment);
        }

        await using var reopened = fixture.Open();
        var persisted = await reopened.Tickets.AsNoTracking().SingleAsync();
        Assert.Equal(TicketStatus.Open, persisted.Status);
        Assert.Equal(ticket.GetProperty("title").GetString(), persisted.Title);
        Assert.Equal(ticket.GetProperty("description").GetString(), persisted.Description);
        Assert.Equal(ticket.GetProperty("priority").GetString(), persisted.Priority.ToString());
        Assert.Equal(ticket.GetProperty("updatedAt").GetDateTime(), persisted.UpdatedAt.UtcDateTime);
        Assert.Null(persisted.SupportUserId);
        Assert.Empty(await reopened.StatusTransitions.ToListAsync());
        Assert.Empty(await reopened.Comments.ToListAsync());
    }

    private static async Task AssertProblemsAsync(HttpClient client, HttpStatusCode status, string title,
        params (HttpMethod Method, string Path, object Body, string Field)[] requests)
    {
        foreach (var (method, path, body, field) in requests)
        {
            using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
            using var response = await client.SendAsync(request);
            var problem = await IdentityHttp.AssertProblemAsync(response, status, title);
            if (status == HttpStatusCode.BadRequest)
            {
                AssertFields(problem.GetProperty("errors"), field);
            }
            else
            {
                AssertFields(problem, "status", "title", "traceId");
            }
        }
    }
}
