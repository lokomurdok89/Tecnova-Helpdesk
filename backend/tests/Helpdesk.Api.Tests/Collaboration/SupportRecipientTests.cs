using Helpdesk.Api.Tests.Identity;
using Helpdesk.Domain.Identity;
using Helpdesk.Infrastructure.Persistence.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using Xunit;
using static Helpdesk.Api.Tests.Tickets.TicketsHttp;

namespace Helpdesk.Api.Tests.Collaboration;

public sealed class SupportRecipientTests
{
    private const string OperationsEmail = "soporte.operaciones@example.test";

    [Fact]
    public async Task UniqueEnabledSupportWithAnotherEmailWorksInProductionAndLosesAccessOnRevocation()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        var requesterId = await AddUserAsync(fixture, IdentityApiFixture.FirstEmail, UserRole.Requester, fixture.FirstPassword);
        var supportId = await AddUserAsync(fixture, OperationsEmail, UserRole.Support, fixture.SupportPassword);
        var disabledId = await AddUserAsync(fixture, "soporte.pausado@example.test", UserRole.Support,
            IdentityApiFixture.RandomSecret(), enabled: false);

        // Fixture demo settings are present, but Production must not seed any of the demo identities.
        using var host = fixture.CreateHost("Production");
        using var requester = host.CreateClient();
        using var support = host.CreateClient();
        await AuthenticateAsync(requester, fixture);
        await AuthenticateAsync(support, OperationsEmail.ToUpperInvariant(), fixture.SupportPassword);
        var session = await ReadSessionAsync(support);
        Assert.Equal(supportId, session.GetProperty("id").GetString());
        Assert.Equal("Support", session.GetProperty("role").GetString());
        var users = await fixture.ReadUsersAsync();
        Assert.Equal(new[] { requesterId, supportId, disabledId }.Order(), users.Select(user => user.Id).Order());
        Assert.False(Assert.Single(users, user => user.Id == disabledId).IsEnabled);

        var ticketId = (await CreateAsync(requester)).GetProperty("id").GetInt32();
        var assignment = SupportPath(ticketId);
        var comments = CommentsPath(ticketId) + "?includeAuthorKind=true";
        using (var hidden = await support.GetAsync(comments))
            await IdentityHttp.AssertProblemAsync(hidden, HttpStatusCode.NotFound, "Ticket no encontrado");
        using (var assigned = await requester.PutAsync(assignment, null))
            Assert.True((await ReadAsync(assigned, HttpStatusCode.OK)).GetProperty("assigned").GetBoolean());
        await using (var db = fixture.Open())
            Assert.Equal(supportId, (await db.Tickets.AsNoTracking().SingleAsync()).SupportUserId);
        Assert.Equal(1, (await DashboardAsync(support)).GetProperty("total").GetInt32());

        using (var posted = await support.PostAsJsonAsync(comments, new { comment = "La operación ya responde." }))
        {
            var published = await ReadAsync(posted, HttpStatusCode.Created);
            Assert.Equal(supportId, published.GetProperty("createdBy").GetString());
            Assert.Equal("Support", published.GetProperty("authorKind").GetString());
        }

        using (var revoked = await requester.DeleteAsync(assignment))
            Assert.False((await ReadAsync(revoked, HttpStatusCode.OK)).GetProperty("assigned").GetBoolean());
        using (var denied = await support.GetAsync(comments))
            await IdentityHttp.AssertProblemAsync(denied, HttpStatusCode.NotFound, "Ticket no encontrado");
        Assert.Equal(0, (await DashboardAsync(support)).GetProperty("total").GetInt32());
        using var history = await requester.GetAsync(comments);
        Assert.Equal("Support", Assert.Single((await ReadAsync(history, HttpStatusCode.OK)).EnumerateArray())
            .GetProperty("authorKind").GetString());
    }

    [Theory]
    [InlineData(0, "Soporte no disponible")]
    [InlineData(2, "No existe un destinatario único de soporte")]
    [InlineData(3, "No existe un destinatario único de soporte")]
    public async Task AssignmentConflictDoesNotChooseARecipientOrModifyATicket(int enabledCount, string title)
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        await AddUserAsync(fixture, IdentityApiFixture.FirstEmail, UserRole.Requester, fixture.FirstPassword);
        await AddUserAsync(fixture, "soporte.fuera@example.test", UserRole.Support, fixture.SupportPassword, enabled: false);
        for (var index = 0; index < enabledCount; index++)
        {
            await AddUserAsync(fixture, $"agente{index}@example.test", UserRole.Support, IdentityApiFixture.RandomSecret());
        }

        using var host = fixture.CreateHost("Production");
        using var requester = host.CreateClient();
        await AuthenticateAsync(requester, fixture);
        var ticket = await CreateAsync(requester);
        var ticketId = ticket.GetProperty("id").GetInt32();
        using var response = await requester.PutAsync(SupportPath(ticketId), null);
        var problem = await IdentityHttp.AssertProblemAsync(response, HttpStatusCode.Conflict, title);
        AssertFields(problem, "status", "title", "traceId");
        await using var db = fixture.Open();
        var saved = await db.Tickets.AsNoTracking().SingleAsync();
        Assert.Null(saved.SupportUserId);
        Assert.Equal(ticket.GetProperty("updatedAt").GetDateTime(), saved.UpdatedAt.UtcDateTime);
        Assert.Empty(await db.StatusTransitions.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task MultipleCandidatesPreserveAnExistingAssignmentButDoNotPreventRevocation()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        await AddUserAsync(fixture, IdentityApiFixture.FirstEmail, UserRole.Requester, fixture.FirstPassword);
        var originalSupport = await AddUserAsync(fixture, OperationsEmail, UserRole.Support, fixture.SupportPassword);
        using var host = fixture.CreateHost("Production");
        using var requester = host.CreateClient();
        await AuthenticateAsync(requester, fixture);
        var ticketId = (await CreateAsync(requester)).GetProperty("id").GetInt32();
        var path = SupportPath(ticketId);
        using (var assigned = await requester.PutAsync(path, null))
            await ReadAsync(assigned, HttpStatusCode.OK);

        await AddUserAsync(fixture, "otra.cuenta@example.test", UserRole.Support, IdentityApiFixture.RandomSecret());
        using (var conflict = await requester.PutAsync(path, null))
            await IdentityHttp.AssertProblemAsync(conflict, HttpStatusCode.Conflict, "No existe un destinatario único de soporte");
        await using (var db = fixture.Open())
            Assert.Equal(originalSupport, (await db.Tickets.AsNoTracking().SingleAsync()).SupportUserId);

        using var revoked = await requester.DeleteAsync(path);
        Assert.False((await ReadAsync(revoked, HttpStatusCode.OK)).GetProperty("assigned").GetBoolean());
    }

    [Fact]
    public async Task RegisteredNonEmailIdentifiersDoNotBecomeNewLoginAliases()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        const string alias = "not-an-email";
        await AddUserAsync(fixture, alias, UserRole.Support, fixture.SupportPassword);
        using var host = fixture.CreateHost("Production");
        using var client = host.CreateClient();
        using var response = await IdentityHttp.LoginAsync(client, alias, fixture.SupportPassword);
        await IdentityHttp.AssertProblemAsync(response, HttpStatusCode.Unauthorized, "Correo o contraseña incorrectos");
    }

    private static string SupportPath(int ticketId) => $"{TicketsPath}/{ticketId}/support";

    private static async Task<string> AddUserAsync(IdentityApiFixture fixture, string email, UserRole role, string password,
        bool enabled = true)
    {
        await using var db = fixture.Open();
        var account = new UserAccount
        {
            Id = Guid.NewGuid().ToString("N"), Email = email, DisplayName = "Cuenta sintética",
            PasswordHash = "", Role = role, IsEnabled = enabled
        };
        account.PasswordHash = new PasswordHasher<UserAccount>().HashPassword(account, password);
        db.Users.Add(account);
        await db.SaveChangesAsync();
        return account.Id;
    }
}
