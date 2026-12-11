using Helpdesk.Infrastructure.Persistence.Models;
using Microsoft.AspNetCore.Identity;
using System.Text.Json;
using Xunit;

namespace Helpdesk.Api.Tests.Identity;

public sealed class IdentitySeedingTests
{
    [Fact]
    public async Task DemoSeedsAllThreeDocumentedLoginsFromItsSettingsFile()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost("Demo", useFixtureUsers: false);
        using var client = host.CreateClient();

        using var settings = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "appsettings.Demo.json"));
        using var defaults = JsonDocument.Parse(settings);
        var accounts = defaults.RootElement.GetProperty("DemoUsers");
        var password = accounts.GetProperty("First").GetProperty("Password").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(password));
        Assert.True(accounts.GetProperty("Second").GetProperty("Password").GetString() == password);
        Assert.True(accounts.GetProperty("Support").GetProperty("Password").GetString() == password);

        foreach (var login in new[] { "primera@example.test", "segunda@example.test", IdentityApiFixture.SupportAlias })
        {
            using var response = await IdentityHttp.LoginAsync(client, login, password);
            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task PartialDatabaseOnlyRequiresPasswordForTheMissingAccount()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        var before = await InsertFirstAccountAsync(fixture);
        using var host = fixture.CreateHost("Demo", overrides: new() { ["DemoUsers:First:Password"] = null });
        using var client = host.CreateClient();

        var users = await fixture.ReadUsersAsync();
        Assert.Equal(3, users.Count);
        var existing = Assert.Single(users, user => user.Email == before.Email);
        Assert.Equal((before.Id, before.PasswordHash), (existing.Id, existing.PasswordHash));
        var created = Assert.Single(users, user => user.Email == IdentityApiFixture.SecondEmail);
        Assert.Equal(PasswordVerificationResult.Success, new PasswordHasher<UserAccount>()
            .VerifyHashedPassword(created, created.PasswordHash, fixture.SecondPassword));
    }

    [Fact]
    public async Task CompleteDatabaseRestartsWithoutPasswordsAndPreservesIdsAndHashes()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using (var host = fixture.CreateHost())
        using (host.CreateClient()) { }

        var before = await fixture.ReadUsersAsync();
        Assert.Equal(3, before.Count);
        using (var host = fixture.CreateHost("Demo", overrides: new()
        {
            ["DemoUsers:First:Password"] = null,
            ["DemoUsers:Second:Password"] = null,
            ["DemoUsers:Support:Password"] = null
        }))
        using (host.CreateClient()) { }

        var after = await fixture.ReadUsersAsync();
        Assert.Equal(before.Select(user => (user.Id, user.Email, user.PasswordHash)),
            after.Select(user => (user.Id, user.Email, user.PasswordHash)));
    }

    [Fact]
    public async Task MissingPasswordForNewAccountFailsWithoutTouchingExistingAccount()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        var before = await InsertFirstAccountAsync(fixture);
        using var host = fixture.CreateHost("Demo", overrides: new()
        {
            ["DemoUsers:First:Password"] = null,
            ["DemoUsers:Second:Password"] = null
        });

        var failure = Assert.Throws<InvalidOperationException>(() => host.CreateClient());
        Assert.Equal("Configure DemoUsers:Second:Password.", failure.Message);
        var after = Assert.Single(await fixture.ReadUsersAsync());
        Assert.Equal((before.Id, before.Email, before.PasswordHash), (after.Id, after.Email, after.PasswordHash));
    }

    private static async Task<UserAccount> InsertFirstAccountAsync(IdentityApiFixture fixture)
    {
        await using var db = fixture.Open();
        var user = new UserAccount
        {
            Id = Guid.NewGuid().ToString("N"),
            Email = IdentityApiFixture.FirstEmail,
            DisplayName = "Existing demo user",
            PasswordHash = ""
        };
        user.PasswordHash = new PasswordHasher<UserAccount>().HashPassword(user, fixture.FirstPassword);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }
}
