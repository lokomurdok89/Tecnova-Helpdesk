using Helpdesk.Api.Tests.Identity;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Xunit;
using static Helpdesk.Api.Tests.Tickets.TicketsHttp;

namespace Helpdesk.Api.Tests.Comments;

public sealed class CommentErrorsTests
{
    [Fact]
    public async Task BothOperationsHideForeignAndMissingTicketsAndDeniedPostDoesNotWrite()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost();
        using var owner = host.CreateClient();
        using var other = host.CreateClient();
        await AuthenticateAsync(owner, fixture);
        await AuthenticateAsync(other, fixture, second: true);
        var id = (await CreateAsync(owner)).GetProperty("id").GetInt32();

        foreach (var path in new[] { CommentsPath(id), CommentsPath(int.MaxValue) })
        {
            using var list = await other.GetAsync(path);
            using var create = await other.PostAsJsonAsync(path, new { comment = "No se permite guardar esto." });
            foreach (var response in new[] { list, create })
            {
                var problem = await IdentityHttp.AssertProblemAsync(response, HttpStatusCode.NotFound, "Ticket no encontrado");
                AssertFields(problem, "status", "title", "traceId");
            }
        }

        await using var db = fixture.Open();
        Assert.Equal(0, await db.Comments.CountAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-token")]
    public async Task BothOperationsRejectUnauthenticatedRequestsBeforeOpeningSqlite(string? bearer)
    {
        using var fixture = new IdentityApiFixture();
        using var host = fixture.CreateHost("Production");
        using var client = host.CreateClient();
        if (bearer is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        using var list = await client.GetAsync(CommentsPath(42));
        using var create = await client.PostAsJsonAsync(CommentsPath(42), new { comment = "No necesita llegar a SQLite." });
        await IdentityHttp.AssertProblemAsync(list, HttpStatusCode.Unauthorized, "Autenticación requerida");
        await IdentityHttp.AssertProblemAsync(create, HttpStatusCode.Unauthorized, "Autenticación requerida");
        Assert.False(File.Exists(fixture.DatabasePath));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("{\"comment\":null}")]
    [InlineData("{\"comment\":\"  \"}")]
    [InlineData("{\"comment\":\"a\"}")]
    [InlineData("{\"COMMENT\":42}")]
    public async Task InvalidCommentUsesPublicFieldAndDoesNotWrite(string json)
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost();
        using var client = host.CreateClient();
        await AuthenticateAsync(client, fixture);
        var id = (await CreateAsync(client)).GetProperty("id").GetInt32();

        using var body = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(CommentsPath(id), body);
        var problem = await IdentityHttp.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Error de validación");
        AssertFields(problem.GetProperty("errors"), "comment");
        await using var db = fixture.Open();
        Assert.Equal(0, await db.Comments.CountAsync());
    }

    [Fact]
    public async Task CommentLengthLimitsAreInclusive()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost();
        using var client = host.CreateClient();
        await AuthenticateAsync(client, fixture);
        var path = CommentsPath((await CreateAsync(client)).GetProperty("id").GetInt32());

        foreach (var length in new[] { 2, 1000 })
        {
            var comment = new string('x', length);
            using var response = await client.PostAsJsonAsync(path, new { comment });
            Assert.Equal(comment, (await ReadAsync(response, HttpStatusCode.Created)).GetProperty("comment").GetString());
        }

        using var tooLong = await client.PostAsJsonAsync(path, new { comment = new string('x', 1001) });
        var problem = await IdentityHttp.AssertProblemAsync(tooLong, HttpStatusCode.BadRequest, "Error de validación");
        AssertFields(problem.GetProperty("errors"), "comment");
        await using var db = fixture.Open();
        Assert.Equal(2, await db.Comments.CountAsync());
    }

    [Fact]
    public async Task SQLiteWriteFailureReturnsGenericProblemAndDoesNotLeaveAComment()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost();
        using var client = host.CreateClient();
        await AuthenticateAsync(client, fixture);
        var id = (await CreateAsync(client)).GetProperty("id").GetInt32();
        await using (var db = fixture.Open())
        {
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TRIGGER reject_comment BEFORE INSERT ON Comments
                BEGIN
                    SELECT RAISE(ABORT, 'synthetic comment write failure');
                END;
                """);
        }

        using var response = await client.PostAsJsonAsync(CommentsPath(id), new { comment = "No se guardará." });
        var problem = await IdentityHttp.AssertProblemAsync(response, HttpStatusCode.InternalServerError,
            "Error interno del servidor");
        AssertFields(problem, "status", "title", "traceId");
        await using var reopened = fixture.Open();
        Assert.Equal(0, await reopened.Comments.CountAsync());
    }
}
