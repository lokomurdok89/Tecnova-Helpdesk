using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Xunit;
using static Helpdesk.Api.Tests.Identity.IdentityHttp;

namespace Helpdesk.Api.Tests.Identity;

public sealed class IdentityJwtTests
{
    [Theory]
    [InlineData(30, false)]
    [InlineData(7, true)]
    public async Task AllAccountsReceiveSignedTokensWithTheirOwnSubjectAndEffectiveUtcExpiry(int minutes, bool configure)
    {
        using var fixture = new IdentityApiFixture();
        using var logs = new CapturedLogs();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost(probe: true, overrides: configure ? new() { ["Jwt:LifetimeMinutes"] = "7" } : null,
            logs: logs);
        using var client = host.CreateClient();
        var rows = await fixture.ReadUsersAsync();
        Assert.NotEqual(rows[0].Id, rows[1].Id);

        foreach (var (user, password) in rows.Zip(new[] { fixture.FirstPassword, fixture.SecondPassword, fixture.SupportPassword }))
        {
            var login = user.Email == IdentityApiFixture.SupportAlias ? user.Email : user.Email.ToUpperInvariant();
            using var response = await LoginAsync(client, login, password);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(2, json.RootElement.EnumerateObject().Count());
            var value = json.RootElement.GetProperty("accessToken").GetString()!;
            var expiresAt = json.RootElement.GetProperty("expiresAt").GetString()!;
            var token = new JsonWebToken(value);
            Assert.EndsWith("Z", expiresAt);
            Assert.Equal(token.ValidTo, json.RootElement.GetProperty("expiresAt").GetDateTime());
            Assert.Equal(TimeSpan.FromMinutes(minutes), token.ValidTo - token.IssuedAt);
            Assert.Equal(user.Id, token.Subject);
            Assert.False(token.TryGetClaim(JwtRegisteredClaimNames.Email, out _));

            using var protectedResponse = await GetResourceAsync(client, user.Id, value);
            Assert.Equal(HttpStatusCode.OK, protectedResponse.StatusCode);
            using var subject = JsonDocument.Parse(await protectedResponse.Content.ReadAsStringAsync());
            Assert.Equal(user.Id, subject.RootElement.GetProperty("subject").GetString());
            logs.AssertRedacted(user.Email, password, fixture.SigningKey, value);
            logs.AssertTrace(LogLevel.Information);
        }
    }

    [Fact]
    public async Task MissingInvalidAndExpiredBearerTokensAreRejectedBeforeReadingResources()
    {
        using var fixture = new IdentityApiFixture();
        using var logs = new CapturedLogs();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost(probe: true, logs: logs);
        using var client = host.CreateClient();
        var probe = host.Services.GetRequiredService<ResourceProbe>();
        var user = (await fixture.ReadUsersAsync())[0];
        var now = DateTime.UtcNow;
        var wrongKey = IdentityApiFixture.RandomSecret();
        var tokens = new[]
        {
            null,
            "not-a-jwt",
            CreateToken(wrongKey, user.Id, now.AddMinutes(2)),
            CreateToken(fixture.SigningKey, user.Id, now.AddSeconds(-15)),
            CreateToken(fixture.SigningKey, user.Id, now.AddMinutes(2), audience: "wrong-audience"),
            CreateToken(fixture.SigningKey, subject: null, now.AddMinutes(2))
        };

        foreach (var token in tokens)
        {
            await AssertRejectedAsync(client, user.Id, token, logs);
        }

        logs.AssertRedacted(fixture.SigningKey, wrongKey);
        Assert.Equal(0, probe.Reads);
        using var accepted = await GetResourceAsync(client, user.Id, CreateToken(fixture.SigningKey, user.Id, now.AddMinutes(2)));
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(1, probe.Reads);
    }

    [Theory]
    [InlineData("wrong-issuer", 0)]
    [InlineData("Helpdesk.Api", 1)]
    public async Task WrongIssuerOrFutureNotBeforeIsRejectedBeforeReadingResources(string issuer, int notBeforeMinutes)
    {
        using var fixture = new IdentityApiFixture();
        using var logs = new CapturedLogs();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost(probe: true, logs: logs);
        using var client = host.CreateClient();
        var user = (await fixture.ReadUsersAsync())[0];
        var now = DateTime.UtcNow;
        var token = CreateToken(fixture.SigningKey, user.Id, now.AddMinutes(2), issuer: issuer,
            notBefore: now.AddMinutes(notBeforeMinutes));

        await AssertRejectedAsync(client, user.Id, token, logs);
        logs.AssertRedacted(fixture.SigningKey);
        Assert.Equal(0, host.Services.GetRequiredService<ResourceProbe>().Reads);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-base64")]
    public void MissingOrInvalidSigningKeyPreventsStartup(string? signingKey) => AssertSigningKeyRejected(signingKey);

    [Fact]
    public void ValidBase64KeyShorterThan32BytesPreventsStartup() =>
        AssertSigningKeyRejected(IdentityApiFixture.RandomSecret(31));

    [Theory]
    [InlineData("0")]
    [InlineData("not-a-number")]
    public void NonPositiveOrMalformedLifetimePreventsStartup(string lifetime)
    {
        using var fixture = new IdentityApiFixture();
        using var host = fixture.CreateHost("Production", overrides: new() { ["Jwt:LifetimeMinutes"] = lifetime });

        var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());
        Assert.Contains("Jwt:LifetimeMinutes", error.Message);
    }

    private static void AssertSigningKeyRejected(string? signingKey)
    {
        using var fixture = new IdentityApiFixture();
        using var logs = new CapturedLogs();
        using var host = fixture.CreateHost("Production", overrides: new() { ["Jwt:SigningKey"] = signingKey }, logs: logs);

        var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());
        Assert.Contains("Jwt:SigningKey", error.Message);
        if (signingKey is not null)
        {
            Assert.False(error.ToString().Contains(signingKey), "The startup exception exposes key material.");
            logs.AssertRedacted(signingKey);
        }
    }

    private static async Task AssertRejectedAsync(HttpClient client, string id, string? token, CapturedLogs logs)
    {
        using var denied = await GetResourceAsync(client, id, token);
        var body = await AssertProblemAsync(denied, HttpStatusCode.Unauthorized, "Autenticación requerida");
        var challenge = Assert.Single(denied.Headers.WwwAuthenticate);
        Assert.Equal("Bearer", challenge.Scheme);
        Assert.Null(challenge.Parameter);
        logs.AssertTrace(LogLevel.Warning, body.GetProperty("traceId").GetString());
        if (token is not null)
        {
            Assert.False(body.GetRawText().Contains(token), "The response exposes a rejected token.");
            logs.AssertRedacted(token);
        }
    }

    private static async Task<HttpResponseMessage> GetResourceAsync(HttpClient client, string id, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/__tests/identity/{id}");
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request);
    }

    private static string CreateToken(string signingKey, string? subject, DateTime expiresAt, string audience = "Helpdesk.Client",
        string issuer = "Helpdesk.Api", DateTime? notBefore = null) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Subject = subject is null ? null : new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, subject)]),
            IssuedAt = expiresAt.AddMinutes(-3),
            NotBefore = notBefore ?? expiresAt.AddMinutes(-3),
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Convert.FromBase64String(signingKey)), SecurityAlgorithms.HmacSha256)
        });
}
