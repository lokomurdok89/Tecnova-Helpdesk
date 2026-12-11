using Helpdesk.Api.Tests.Identity;
using Helpdesk.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using static Helpdesk.Api.Tests.Tickets.TicketsHttp;

namespace Helpdesk.Api.Tests.Collaboration;

public sealed class SupportJourneyTests
{
    [Fact]
    public async Task AssignmentAllowsOnlyCollaborationAndRevocationImmediatelyRemovesIt()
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
        var actor = await ReadSessionAsync(support);
        AssertFields(actor, "id", "displayName", "role");
        Assert.Equal("Support", actor.GetProperty("role").GetString());
        Assert.Equal("Requester", (await ReadSessionAsync(owner)).GetProperty("role").GetString());

        var ticket = await CreateAsync(owner);
        var id = ticket.GetProperty("id").GetInt32();
        var path = $"{TicketsPath}/{id}";
        var assignment = path + "/support";
        var conversation = CommentsPath(id);
        var extended = conversation + "?includeAuthorKind=true";
        var comment = new { comment = "Se verificó la incidencia.", createdBy = "fake", authorKind = "Requester" };
        await AssertHiddenAsync(other, path, assignment, conversation);
        await AssertHiddenAsync(support, path, assignment, conversation);
        using (var deniedPost = await support.PostAsJsonAsync(conversation, comment))
            await IdentityHttp.AssertProblemAsync(deniedPost, HttpStatusCode.NotFound, "Ticket no encontrado");
        using (var unknownAssign = await support.PutAsync($"{TicketsPath}/{int.MaxValue}/support", null))
            await IdentityHttp.AssertProblemAsync(unknownAssign, HttpStatusCode.NotFound, "Ticket no encontrado");
        using (var unauthorizedAssign = await support.PutAsync(assignment, null))
            await IdentityHttp.AssertProblemAsync(unauthorizedAssign, HttpStatusCode.NotFound, "Ticket no encontrado");
        using (var deniedCreate = await support.PostAsJsonAsync(TicketsPath,
            new { title = "No se debe crear", description = "El usuario no tiene permiso.", priority = "High" }))
            await IdentityHttp.AssertProblemAsync(deniedCreate, HttpStatusCode.Forbidden, "Acceso denegado");

        using (var assign = await owner.PutAsync(assignment, null))
            AssertPermissions(await ReadAsync(assign, HttpStatusCode.OK), assigned: true, owner: true);
        using (var repeat = await owner.PutAsync(assignment, null))
            AssertPermissions(await ReadAsync(repeat, HttpStatusCode.OK), assigned: true, owner: true);
        using (var access = await support.GetAsync(assignment))
            AssertPermissions(await ReadAsync(access, HttpStatusCode.OK), assigned: true, owner: false);
        using (var detail = await support.GetAsync(path))
            Assert.Equal(id, (await ReadAsync(detail, HttpStatusCode.OK)).GetProperty("id").GetInt32());

        using (var edit = await support.PutAsJsonAsync(path,
            new { title = "No se debe editar", description = "El usuario no tiene permiso.", priority = "High" }))
            await IdentityHttp.AssertProblemAsync(edit, HttpStatusCode.Forbidden, "Acceso denegado");
        using (var transition = await support.PatchAsJsonAsync(StatusPath(id), new { status = "Closed" }))
            await IdentityHttp.AssertProblemAsync(transition, HttpStatusCode.Forbidden, "Acceso denegado");
        using (var selfAssign = await support.PutAsync(assignment, null))
            await IdentityHttp.AssertProblemAsync(selfAssign, HttpStatusCode.Forbidden, "Acceso denegado");
        using (var revoke = await support.DeleteAsync(assignment))
            await IdentityHttp.AssertProblemAsync(revoke, HttpStatusCode.Forbidden, "Acceso denegado");

        using (var close = await owner.PatchAsJsonAsync(StatusPath(id), new { status = "Closed" }))
            await ReadAsync(close, HttpStatusCode.OK);
        using (var created = await support.PostAsJsonAsync(extended, comment))
        {
            var stored = await ReadAsync(created, HttpStatusCode.Created);
            Assert.Equal(actor.GetProperty("id").GetString(), stored.GetProperty("createdBy").GetString());
            Assert.Equal("Support", stored.GetProperty("authorKind").GetString());
        }

        using (var legacy = await owner.GetAsync(conversation))
            AssertFields(Assert.Single((await ReadAsync(legacy, HttpStatusCode.OK)).EnumerateArray()),
                "id", "ticketId", "comment", "createdAt", "createdBy");
        using (var revoke = await owner.DeleteAsync(assignment))
            AssertPermissions(await ReadAsync(revoke, HttpStatusCode.OK), assigned: false, owner: true);
        using (var repeat = await owner.DeleteAsync(assignment))
            AssertPermissions(await ReadAsync(repeat, HttpStatusCode.OK), assigned: false, owner: true);
        await AssertHiddenAsync(support, path, assignment, conversation);
        using (var rejected = await support.PostAsJsonAsync(extended, comment))
            await IdentityHttp.AssertProblemAsync(rejected, HttpStatusCode.NotFound, "Ticket no encontrado");
        await using (var db = fixture.Open())
        {
            var supportId = actor.GetProperty("id").GetString();
            await db.Users.Where(account => account.Id == supportId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.Role, UserRole.Requester));
        }

        using (var staleSession = await support.GetAsync("/api/session"))
            await IdentityHttp.AssertProblemAsync(staleSession, HttpStatusCode.Unauthorized, "Autenticación requerida");
        using (var existing = await owner.GetAsync(extended))
            Assert.Equal("Support", Assert.Single((await ReadAsync(existing, HttpStatusCode.OK)).EnumerateArray())
                .GetProperty("authorKind").GetString());

        await using var reopened = fixture.Open();
        var persisted = await reopened.Tickets.AsNoTracking().SingleAsync();
        Assert.Null(persisted.SupportUserId);
        Assert.Equal(3, await reopened.StatusTransitions.CountAsync());
        Assert.Equal(UserRole.Support, (await reopened.Comments.AsNoTracking().SingleAsync()).AuthorKind);
    }

    private static async Task AssertHiddenAsync(HttpClient client, params string[] paths)
    {
        foreach (var path in paths)
        {
            using var response = await client.GetAsync(path);
            await IdentityHttp.AssertProblemAsync(response, HttpStatusCode.NotFound, "Ticket no encontrado");
        }
    }

    private static void AssertPermissions(JsonElement dto, bool assigned, bool owner)
    {
        AssertFields(dto, "assigned", "canEdit", "canChangeStatus", "canManageSupport", "canComment");
        Assert.Equal(assigned, dto.GetProperty("assigned").GetBoolean());
        Assert.Equal(owner, dto.GetProperty("canEdit").GetBoolean());
        Assert.Equal(owner, dto.GetProperty("canChangeStatus").GetBoolean());
        Assert.Equal(owner, dto.GetProperty("canManageSupport").GetBoolean());
        Assert.True(dto.GetProperty("canComment").GetBoolean());
    }
}
