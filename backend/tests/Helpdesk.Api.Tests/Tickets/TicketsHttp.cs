using Helpdesk.Api.Tests.Identity;
using Helpdesk.Domain.Tickets;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Helpdesk.Api.Tests.Tickets;

internal static class TicketsHttp
{
    public const string TicketsPath = "/api/tickets";

    public static Task AuthenticateSupportAsync(HttpClient client, IdentityApiFixture fixture) =>
        AuthenticateAsync(client, IdentityApiFixture.SupportAlias, fixture.SupportPassword);

    public static Task AuthenticateAsync(HttpClient client, IdentityApiFixture fixture, bool second = false)
    {
        var email = second ? IdentityApiFixture.SecondEmail : IdentityApiFixture.FirstEmail;
        var password = second ? fixture.SecondPassword : fixture.FirstPassword;
        return AuthenticateAsync(client, email, password);
    }

    public static async Task AuthenticateAsync(HttpClient client, string email, string password)
    {
        using var response = await IdentityHttp.LoginAsync(client, email, password);
        var login = await ReadAsync(response, HttpStatusCode.OK);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.GetProperty("accessToken").GetString());
    }

    public static async Task<JsonElement> ReadSessionAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/session");
        return await ReadAsync(response, HttpStatusCode.OK);
    }

    public static async Task<JsonElement> DashboardAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/dashboard");
        return await ReadAsync(response, HttpStatusCode.OK);
    }

    public static async Task<JsonElement> CreateAsync(HttpClient client, string title = "Printer offline",
        string description = "The printer is not responding.", string priority = "High")
    {
        using var response = await client.PostAsJsonAsync(TicketsPath, new { title, description, priority });
        return await ReadAsync(response, HttpStatusCode.Created);
    }

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static void AssertFields(JsonElement json, params string[] fields) =>
        Assert.Equal(fields.Order(StringComparer.Ordinal), json.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));

    public static string StatusPath(int id) => $"/api/tickets/{id}/status";

    public static string CommentsPath(int id) => $"/api/tickets/{id}/comments";

    public static async Task<TicketStatusTransition[]> ReadTransitionsAsync(IdentityApiFixture fixture, int ticketId)
    {
        await using var db = fixture.Open();
        return await db.StatusTransitions.AsNoTracking().Where(step => step.TicketId == ticketId)
            .OrderBy(step => step.Sequence).ToArrayAsync();
    }
}
