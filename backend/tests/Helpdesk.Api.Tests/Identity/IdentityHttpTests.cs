using Helpdesk.Application.Abstractions.Authentication;
using Helpdesk.Infrastructure.Persistence.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Text;
using Xunit;
using static Helpdesk.Api.Tests.Identity.IdentityHttp;

namespace Helpdesk.Api.Tests.Identity;

public sealed class IdentityHttpTests
{
    [Fact]
    public async Task DevelopmentSeedsThreeUsersAndDemoRestartDoesNotReplacePasswords()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        Assert.Empty(await fixture.ReadUsersAsync());

        using (var host = fixture.CreateHost("Development"))
        using (var client = host.CreateClient())
        using (var response = await client.GetAsync("/health/live"))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var before = await fixture.ReadUsersAsync();
        Assert.Equal(new[] { IdentityApiFixture.FirstEmail, IdentityApiFixture.SecondEmail, IdentityApiFixture.SupportAlias },
            before.Select(user => user.Email));
        var passwords = new[] { fixture.FirstPassword, fixture.SecondPassword, fixture.SupportPassword };
        var hasher = new PasswordHasher<UserAccount>();
        for (var index = 0; index < before.Count; index++)
        {
            Assert.NotEqual(passwords[index], before[index].PasswordHash);
            Assert.Equal(PasswordVerificationResult.Success,
                hasher.VerifyHashedPassword(before[index], before[index].PasswordHash, passwords[index]));
        }

        var replacementPassword = IdentityApiFixture.RandomSecret();
        using (var host = fixture.CreateHost("Demo", overrides: new() { ["DemoUsers:First:Password"] = replacementPassword }))
        using (var client = host.CreateClient())
        {
            using var valid = await LoginAsync(client, IdentityApiFixture.FirstEmail, fixture.FirstPassword);
            Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
            using var invalid = await LoginAsync(client, IdentityApiFixture.FirstEmail, replacementPassword);
            await AssertProblemAsync(invalid, HttpStatusCode.Unauthorized, "Correo o contraseña incorrectos");
        }

        var after = await fixture.ReadUsersAsync();
        Assert.Equal(before.Select(user => (user.Id, user.Email, user.PasswordHash)),
            after.Select(user => (user.Id, user.Email, user.PasswordHash)));
    }

    [Fact]
    public async Task ProductionDoesNotSeedEvenWithDemoCredentialsConfiguredAndDoesNotExposeTheProbe()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost("Production");
        using var client = host.CreateClient();
        using var denied = await LoginAsync(client, IdentityApiFixture.FirstEmail, fixture.FirstPassword);
        await AssertProblemAsync(denied, HttpStatusCode.Unauthorized, "Correo o contraseña incorrectos");
        using var probe = await client.GetAsync("/__tests/identity/unknown");
        Assert.Equal(HttpStatusCode.NotFound, probe.StatusCode);
        Assert.Empty(await fixture.ReadUsersAsync());
    }

    [Theory]
    [InlineData("{}", "email,password")]
    [InlineData("{\"password\":\"synthetic-value\"}", "email")]
    [InlineData("{\"email\":\"user@example.test\"}", "password")]
    [InlineData("{\"email\":123,\"password\":\"synthetic-value\"}", "email")]
    [InlineData("{\"eMaIl\":123,\"password\":\"synthetic-value\"}", "email")]
    [InlineData("{\"email\":\"user@example.test\",\"pAssWord\":123}", "password")]
    [InlineData("{\"email\":\" \",\"password\":\"\"}", "email,password")]
    [InlineData("", "email,password")]
    public async Task IncompleteOrMalformedLoginReturnsValidationBeforeTouchingSqlite(string json, string fields)
    {
        using var fixture = new IdentityApiFixture();
        using var logs = new CapturedLogs();
        using var host = fixture.CreateHost("Production", logs: logs);
        using var client = host.CreateClient();
        using var input = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/api/auth/login", input);
        var body = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Error de validación");
        var errors = body.GetProperty("errors").EnumerateObject().OrderBy(error => error.Name).ToArray();
        Assert.Equal(fields.Split(','), errors.Select(error => error.Name));
        Assert.All(errors, error => Assert.NotEmpty(error.Value.EnumerateArray()));
        Assert.False(File.Exists(fixture.DatabasePath), "Input validation should stop before the SQLite file is opened.");
        logs.AssertRedacted("user@example.test", "synthetic-value", fixture.SigningKey);
        logs.AssertTrace(LogLevel.Warning, body.GetProperty("traceId").GetString());
    }

    [Fact]
    public async Task UnknownEmailAndWrongPasswordReturnTheSamePublicProblem()
    {
        using var fixture = new IdentityApiFixture();
        using var logs = new CapturedLogs();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost(logs: logs);
        using var client = host.CreateClient();

        using var unknown = await LoginAsync(client, "unknown@example.test", fixture.FirstPassword);
        using var wrong = await LoginAsync(client, IdentityApiFixture.FirstEmail, fixture.SecondPassword);
        foreach (var response in new[] { unknown, wrong })
        {
            var problem = await AssertProblemAsync(response, HttpStatusCode.Unauthorized, "Correo o contraseña incorrectos");
            Assert.Equal(new[] { "status", "title", "traceId" }, problem.EnumerateObject().Select(property => property.Name).Order());
            logs.AssertTrace(LogLevel.Warning, problem.GetProperty("traceId").GetString());
        }

        logs.AssertRedacted("unknown@example.test", IdentityApiFixture.FirstEmail, fixture.FirstPassword,
            fixture.SecondPassword, fixture.SigningKey);
    }

    [Fact]
    public async Task UnmigratedDatabaseIsNotTouchedAtStartupAndItsFailureIsNotExposed()
    {
        using var fixture = new IdentityApiFixture();
        using var logs = new CapturedLogs();
        using var host = fixture.CreateHost("Production", logs: logs);
        using var client = host.CreateClient();
        using var live = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.False(File.Exists(fixture.DatabasePath));

        using var response = await LoginAsync(client, IdentityApiFixture.FirstEmail, fixture.FirstPassword);
        var body = await AssertProblemAsync(response, HttpStatusCode.InternalServerError, "Error interno del servidor");
        Assert.Equal(new[] { "status", "title", "traceId" }, body.EnumerateObject().Select(property => property.Name).Order());
        logs.AssertRedacted(IdentityApiFixture.FirstEmail, fixture.FirstPassword, fixture.SigningKey);
        logs.AssertTrace(LogLevel.Error, body.GetProperty("traceId").GetString());
    }

    [Fact]
    public async Task UnexpectedFailureDoesNotExposeSyntheticCredentialsFromTheException()
    {
        using var fixture = new IdentityApiFixture();
        using var logs = new CapturedLogs();
        using var host = fixture.CreateHost("Production", logs: logs,
            configureServices: services => services.AddScoped<IUserCredentialsVerifier, FailingCredentialsVerifier>());
        using var client = host.CreateClient();
        using var response = await LoginAsync(client, IdentityApiFixture.FirstEmail, fixture.FirstPassword);

        var body = await AssertProblemAsync(response, HttpStatusCode.InternalServerError, "Error interno del servidor");
        Assert.Equal(new[] { "status", "title", "traceId" }, body.EnumerateObject().Select(property => property.Name).Order());
        Assert.False(body.GetRawText().Contains(fixture.FirstPassword), "The response exposes a synthetic password.");
        Assert.False(body.GetRawText().Contains(IdentityApiFixture.FirstEmail), "The response exposes a synthetic email.");
        logs.AssertRedacted(IdentityApiFixture.FirstEmail, fixture.FirstPassword, fixture.SigningKey);
        logs.AssertTrace(LogLevel.Error, body.GetProperty("traceId").GetString());
    }
}
