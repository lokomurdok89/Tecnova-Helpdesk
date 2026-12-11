using Helpdesk.Api.Tests.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Xunit;
using static Helpdesk.Api.Tests.Tickets.TicketsHttp;

namespace Helpdesk.Api.Tests.Tickets;

public sealed class TicketWriteTests
{
    [Fact]
    public async Task CreateUsesServerOwnedFieldsAndReturnsRelativeLocationAndExactDetailShape()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var logs = new CapturedLogs();
        using var host = fixture.CreateHost(logs: logs);
        using var client = host.CreateClient();
        await AuthenticateAsync(client, fixture);
        var users = await fixture.ReadUsersAsync();
        var body = new
        {
            title = "Computadora de recepción",
            description = "No enciende desde el viernes.",
            priority = "Critical",
            id = 999,
            status = "Closed",
            createdBy = users[1].Id,
            createdAt = "2000-01-01T00:00:00Z",
            updatedAt = "2000-01-01T00:00:00Z"
        };

        using var response = await client.PostAsJsonAsync(TicketsPath, body);
        var created = await ReadAsync(response, HttpStatusCode.Created);
        var id = created.GetProperty("id").GetInt32();
        Assert.InRange(id, 1, 998);
        Assert.Equal($"/api/tickets/{id}", response.Headers.Location?.OriginalString);
        AssertFields(created, "id", "title", "description", "priority", "status", "createdAt", "updatedAt", "createdBy");
        Assert.Equal(body.title, created.GetProperty("title").GetString());
        Assert.Equal(body.description, created.GetProperty("description").GetString());
        Assert.Equal("Open", created.GetProperty("status").GetString());
        Assert.Equal("Critical", created.GetProperty("priority").GetString());
        Assert.Equal(users[0].Id, created.GetProperty("createdBy").GetString());
        var createdAt = created.GetProperty("createdAt").GetString();
        Assert.EndsWith("Z", createdAt);
        Assert.NotEqual(body.createdAt, createdAt);
        Assert.Equal(createdAt, created.GetProperty("updatedAt").GetString());

        using var lookup = await client.GetAsync(response.Headers.Location);
        Assert.Equal(created.GetRawText(), (await ReadAsync(lookup, HttpStatusCode.OK)).GetRawText());
        await using var db = fixture.Open();
        Assert.Empty(await db.StatusTransitions.ToListAsync());
        logs.AssertRedacted(body.title, body.description, fixture.SigningKey, client.DefaultRequestHeaders.Authorization!.Parameter!);
    }

    [Fact]
    public async Task PutRequiresAllThreeFieldsAndKeepsTheDateOnNoOp()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        var clock = new TicketTestClock();
        using var host = fixture.CreateHost(configureServices: services => services.AddSingleton<TimeProvider>(clock));
        using var client = host.CreateClient();
        await AuthenticateAsync(client, fixture);
        var original = await CreateAsync(client);
        var path = $"/api/tickets/{original.GetProperty("id").GetInt32()}";
        clock.Advance(TimeSpan.FromMinutes(2));

        using var invalid = await client.PutAsJsonAsync(path, new { title = "Solo cambia este título" });
        var errors = (await IdentityHttp.AssertProblemAsync(invalid, HttpStatusCode.BadRequest, "Error de validación"))
            .GetProperty("errors");
        AssertFields(errors, "description", "priority");
        using var afterInvalid = await client.GetAsync(path);
        Assert.Equal(original.GetRawText(), (await ReadAsync(afterInvalid, HttpStatusCode.OK)).GetRawText());

        var body = new { title = "Equipo revisado", description = "Vuelve a encender correctamente.", priority = "Low", status = "Closed" };
        using var edit = await client.PutAsJsonAsync(path, body);
        var edited = await ReadAsync(edit, HttpStatusCode.OK);
        Assert.Equal(original.GetProperty("createdAt").GetString(), edited.GetProperty("createdAt").GetString());
        Assert.Equal(original.GetProperty("createdBy").GetString(), edited.GetProperty("createdBy").GetString());
        Assert.Equal(clock.GetUtcNow().UtcDateTime, edited.GetProperty("updatedAt").GetDateTime());
        Assert.Equal("Open", edited.GetProperty("status").GetString());
        Assert.Equal("Low", edited.GetProperty("priority").GetString());
        Assert.Equal(body.title, edited.GetProperty("title").GetString());
        Assert.Equal(body.description, edited.GetProperty("description").GetString());

        clock.Advance(TimeSpan.FromMinutes(1));
        using var repeat = await client.PutAsJsonAsync(path, body);
        Assert.Equal(edited.GetRawText(), (await ReadAsync(repeat, HttpStatusCode.OK)).GetRawText());
    }

    [Theory]
    [InlineData("{\"TiTLe\":123}", "title", false)]
    [InlineData("{\"title\":\"abc\",\"description\":\"Descripción larga\",\"priority\":\"High\"}", "title", false)]
    [InlineData("{\"title\":\"Título válido\",\"description\":\"corta\",\"priority\":\"High\"}", "description", false)]
    [InlineData("{\"title\":\"Título válido\",\"description\":\"Descripción larga\",\"priority\":4}", "priority", false)]
    [InlineData("{\"title\":\"Título válido\",\"description\":\"Descripción larga\",\"priority\":\"1\"}", "priority", true)]
    public async Task InvalidWriteReturnsCanonicalFieldNameWithoutPersisting(string body, string field, bool edit)
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost();
        using var client = host.CreateClient();
        await AuthenticateAsync(client, fixture);
        var original = edit ? await CreateAsync(client) : default;
        var path = edit ? $"/api/tickets/{original.GetProperty("id").GetInt32()}" : TicketsPath;

        using var request = new HttpRequestMessage(edit ? HttpMethod.Put : HttpMethod.Post, path)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        using var response = await client.SendAsync(request);
        var errors = (await IdentityHttp.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Error de validación"))
            .GetProperty("errors");
        AssertFields(errors, field);
        await using var db = fixture.Open();
        Assert.Equal(edit ? 1 : 0, await db.Tickets.CountAsync());
        if (edit)
        {
            using var read = await client.GetAsync(path);
            Assert.Equal(original.GetRawText(), (await ReadAsync(read, HttpStatusCode.OK)).GetRawText());
        }
    }
}
