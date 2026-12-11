using Helpdesk.Api.Tests.Identity;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using static Helpdesk.Api.Tests.Tickets.TicketsHttp;

namespace Helpdesk.Api.Tests.OpenApi;

public sealed class SwaggerContentTypeTests
{
    private const string DocumentPath = "/swagger/v1/swagger.json";

    [Fact]
    public async Task DocumentedContentTypesMatchRuntimeWithoutClaimingPlainText()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost();
        using var client = host.CreateClient();
        await AuthenticateAsync(client, fixture);
        var id = (await CreateAsync(client)).GetProperty("id").GetInt32();
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/plain"));

        using var documentResponse = await client.GetAsync(DocumentPath);
        var paths = (await ReadAsync(documentResponse, HttpStatusCode.OK)).GetProperty("paths");
        var operations = paths.GetProperty("/api/tickets/{id}/comments");
        using var created = await client.PostAsJsonAsync(CommentsPath(id), new { comment = "Se revisó la conexión." });
        using var list = await client.GetAsync(CommentsPath(id));
        using var invalid = await client.PostAsJsonAsync(CommentsPath(id), new { comment = "x" });
        AssertMediaType(operations, "post", "201", created);
        AssertMediaType(operations, "get", "200", list);
        AssertMediaType(operations, "post", "400", invalid);
    }

    private static void AssertMediaType(JsonElement operations, string method, string status, HttpResponseMessage actual)
    {
        Assert.Equal(status, ((int)actual.StatusCode).ToString());
        var content = operations.GetProperty(method).GetProperty("responses").GetProperty(status).GetProperty("content");
        Assert.Equal(Assert.Single(content.EnumerateObject()).Name, actual.Content.Headers.ContentType?.MediaType);
    }
}
