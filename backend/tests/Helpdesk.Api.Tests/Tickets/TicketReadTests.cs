using Helpdesk.Api.Tests.Identity;
using Helpdesk.Domain.Tickets;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using static Helpdesk.Api.Tests.Tickets.TicketsHttp;

namespace Helpdesk.Api.Tests.Tickets;

public sealed class TicketReadTests
{
    [Fact]
    public async Task ListCombinesOwnershipFiltersAndUnicodePartialSearchBeforePaging()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        var clock = new TicketTestClock();
        using var host = fixture.CreateHost(configureServices: services => services.AddSingleton<TimeProvider>(clock));
        using var owner = host.CreateClient();
        using var other = host.CreateClient();
        await AuthenticateAsync(owner, fixture);
        await AuthenticateAsync(other, fixture, second: true);
        var older = await CreateAsync(owner, "La conexión remota", "Solo se interrumpe por la mañana.");
        clock.Advance(TimeSpan.FromMinutes(1));
        var tiedEarlierId = await CreateAsync(owner, "Dispositivo WiFi", "La CONEXIÓN queda disponible al  80%.");
        var tiedLaterId = await CreateAsync(owner, "Conexión con VPN", "No se puede acceder al sistema interno.");
        await CreateAsync(owner, "Conexión de prioridad baja", "Su estado actual no es crítico.", "Low");
        var rejectedStatus = await CreateAsync(owner, "Conexión ya resuelta", "Quedó reparada al reiniciar.");
        await CreateAsync(other, "Conexión de otra persona", "Esta coincidencia no debe aparecer.");
        await using (var db = fixture.Open())
        {
            var ticket = (await db.Tickets.FindAsync(rejectedStatus.GetProperty("id").GetInt32()))!;
            db.StatusTransitions.AddRange(ticket.ChangeStatus(TicketStatus.Resolved, ticket.CreatedBy, clock.GetUtcNow()));
            await db.SaveChangesAsync();
        }

        var query = $"{TicketsPath}?status=Open&priority=High&q={Uri.EscapeDataString("EXIÓN")}&pageSize=2";
        using var first = await owner.GetAsync(query);
        var firstPage = await ReadAsync(first, HttpStatusCode.OK);
        AssertFields(firstPage, "items", "page", "pageSize", "total");
        Assert.Equal(1, firstPage.GetProperty("page").GetInt32());
        Assert.Equal(2, firstPage.GetProperty("pageSize").GetInt32());
        Assert.Equal(3, firstPage.GetProperty("total").GetInt32());
        Assert.Equal(new[] { Id(tiedLaterId), Id(tiedEarlierId) }, ItemIds(firstPage));
        foreach (var item in firstPage.GetProperty("items").EnumerateArray())
        {
            AssertFields(item, "id", "title", "priority", "status", "createdAt");
            Assert.Equal("High", item.GetProperty("priority").GetString());
            Assert.Equal("Open", item.GetProperty("status").GetString());
            Assert.EndsWith("Z", item.GetProperty("createdAt").GetString());
        }

        using var next = await owner.GetAsync(query + "&page=2");
        var secondPage = await ReadAsync(next, HttpStatusCode.OK);
        Assert.Equal(3, secondPage.GetProperty("total").GetInt32());
        Assert.Equal(2, secondPage.GetProperty("page").GetInt32());
        Assert.Equal(new[] { Id(older) }, ItemIds(secondPage));

        using var distant = await owner.GetAsync(query + "&page=2147483647");
        var distantPage = await ReadAsync(distant, HttpStatusCode.OK);
        Assert.Equal(3, distantPage.GetProperty("total").GetInt32());
        Assert.Empty(ItemIds(distantPage));

        using var wildcard = await owner.GetAsync($"{TicketsPath}?q=%25");
        var literal = await ReadAsync(wildcard, HttpStatusCode.OK);
        Assert.Equal(20, literal.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, literal.GetProperty("total").GetInt32());
        Assert.Equal(new[] { Id(tiedEarlierId) }, ItemIds(literal));

        using var whitespace = await owner.GetAsync($"{TicketsPath}?q=%20%20");
        Assert.Equal(new[] { Id(tiedEarlierId) }, ItemIds(await ReadAsync(whitespace, HttpStatusCode.OK)));
    }

    [Theory]
    [InlineData("status=9", "status")]
    [InlineData("status=", "status")]
    [InlineData("priority=Low%2CHigh", "priority")]
    [InlineData("priority=Unknown", "priority")]
    [InlineData("page=0", "page")]
    [InlineData("page=1.5", "page")]
    [InlineData("pageSize=101", "pageSize")]
    [InlineData("pageSize=0", "pageSize")]
    public async Task InvalidListParameterReturns400WithItsContractField(string query, string field)
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost();
        using var client = host.CreateClient();
        await AuthenticateAsync(client, fixture);

        using var response = await client.GetAsync($"{TicketsPath}?{query}");
        var problem = await IdentityHttp.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Error de validación");
        AssertFields(problem.GetProperty("errors"), field);
    }

    [Fact]
    public async Task NonOwnerAndNonexistentTicketReturnSame404AndCannotEdit()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost();
        using var owner = host.CreateClient();
        using var other = host.CreateClient();
        await AuthenticateAsync(owner, fixture);
        await AuthenticateAsync(other, fixture, second: true);
        var created = await CreateAsync(owner);
        var ownPath = $"/api/tickets/{Id(created)}";
        var body = new { title = "Edición no autorizada", description = "Esto nunca se debe persistir.", priority = "Low" };

        foreach (var path in new[] { ownPath, "/api/tickets/2147483647" })
        {
            using var detail = await other.GetAsync(path);
            var getProblem = await IdentityHttp.AssertProblemAsync(detail, HttpStatusCode.NotFound, "Ticket no encontrado");
            AssertFields(getProblem, "status", "title", "traceId");
            using var edit = await other.PutAsJsonAsync(path, body);
            var putProblem = await IdentityHttp.AssertProblemAsync(edit, HttpStatusCode.NotFound, "Ticket no encontrado");
            AssertFields(putProblem, "status", "title", "traceId");
        }

        using var unchanged = await owner.GetAsync(ownPath);
        Assert.Equal(created.GetRawText(), (await ReadAsync(unchanged, HttpStatusCode.OK)).GetRawText());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-token")]
    public async Task UnauthenticatedTicketsAreRejectedBeforeOpeningSqlite(string? bearer)
    {
        using var fixture = new IdentityApiFixture();
        using var host = fixture.CreateHost("Production");
        using var client = host.CreateClient();
        if (bearer is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        var data = new { title = "Impresora sin conexión", description = "El recurso no está disponible.", priority = "High" };
        using var list = await client.GetAsync(TicketsPath);
        using var detail = await client.GetAsync($"{TicketsPath}/42");
        using var create = await client.PostAsJsonAsync(TicketsPath, data);
        using var edit = await client.PutAsJsonAsync($"{TicketsPath}/42", data);
        foreach (var response in new[] { list, detail, create, edit })
        {
            await IdentityHttp.AssertProblemAsync(response, HttpStatusCode.Unauthorized, "Autenticación requerida");
        }

        Assert.False(File.Exists(fixture.DatabasePath));
    }

    private static int Id(JsonElement item) => item.GetProperty("id").GetInt32();
    private static int[] ItemIds(JsonElement page) => page.GetProperty("items").EnumerateArray().Select(Id).ToArray();
}
