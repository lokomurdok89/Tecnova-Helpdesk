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

public sealed class SupportIdentityTests
{
    [Fact]
    public async Task ReservedAliasDoesNotPromoteOrReplaceAnExistingRequester()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        var legacy = new UserAccount
        {
            Id = Guid.NewGuid().ToString("N"), Email = IdentityApiFixture.SupportAlias,
            DisplayName = "Cuenta antigua", PasswordHash = ""
        };
        legacy.PasswordHash = new PasswordHasher<UserAccount>().HashPassword(legacy, fixture.SupportPassword);
        await using (var db = fixture.Open())
        {
            db.Users.Add(legacy);
            await db.SaveChangesAsync();
        }

        using var host = fixture.CreateHost();
        using var owner = host.CreateClient();
        await AuthenticateAsync(owner, fixture);
        using var rejected = await IdentityHttp.LoginAsync(owner, legacy.Email, fixture.SupportPassword);
        await IdentityHttp.AssertProblemAsync(rejected, HttpStatusCode.Unauthorized, "Correo o contraseña incorrectos");
        var id = (await CreateAsync(owner)).GetProperty("id").GetInt32();
        using var assign = await owner.PutAsync($"{TicketsPath}/{id}/support", null);
        await IdentityHttp.AssertProblemAsync(assign, HttpStatusCode.Conflict, "Soporte no disponible");

        var users = await fixture.ReadUsersAsync();
        Assert.Equal(3, users.Count);
        var stored = Assert.Single(users, user => user.Email == legacy.Email);
        Assert.Equal((legacy.Id, legacy.PasswordHash, UserRole.Requester), (stored.Id, stored.PasswordHash, stored.Role));
    }

    [Theory]
    [InlineData("DEMO.SUPPORT")]
    [InlineData(" demo.support")]
    [InlineData("demo.support ")]
    public async Task SupportAliasMustMatchExactly(string alias)
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost();
        using var support = host.CreateClient();
        using var rejected = await IdentityHttp.LoginAsync(support, alias, fixture.SupportPassword);
        await IdentityHttp.AssertProblemAsync(rejected, HttpStatusCode.Unauthorized, "Correo o contraseña incorrectos");
        await AuthenticateSupportAsync(support, fixture);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ADisabledAccountCannotUseItsPreviouslyIssuedJwt(bool disableSupport)
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost();
        using var owner = host.CreateClient();
        using var support = host.CreateClient();
        await AuthenticateAsync(owner, fixture);
        await AuthenticateSupportAsync(support, fixture);
        var id = (await CreateAsync(owner)).GetProperty("id").GetInt32();
        using var assign = await owner.PutAsync($"{TicketsPath}/{id}/support", null);
        await ReadAsync(assign, HttpStatusCode.OK);

        var blockedClient = disableSupport ? support : owner;
        var accountId = (await ReadSessionAsync(blockedClient)).GetProperty("id").GetString();
        await using (var db = fixture.Open())
        {
            await db.Users.Where(u => u.Id == accountId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(u => u.IsEnabled, false));
        }

        using var session = await blockedClient.GetAsync("/api/session");
        using var summary = await blockedClient.GetAsync("/api/dashboard");
        using var write = await blockedClient.PostAsJsonAsync(CommentsPath(id), new { comment = "No debe persistir." });
        foreach (var response in new[] { session, summary, write })
            await IdentityHttp.AssertProblemAsync(response, HttpStatusCode.Unauthorized, "Autenticación requerida");

        if (disableSupport)
        {
            using var assignDisabledSupport = await owner.PutAsync($"{TicketsPath}/{id}/support", null);
            await IdentityHttp.AssertProblemAsync(assignDisabledSupport, HttpStatusCode.Conflict, "Soporte no disponible");
        }

        await using var reopened = fixture.Open();
        Assert.Empty(await reopened.Comments.ToListAsync());
    }
}
