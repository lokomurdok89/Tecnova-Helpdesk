using Helpdesk.Api.Tests.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using Xunit;
using static Helpdesk.Api.Tests.Tickets.TicketsHttp;

namespace Helpdesk.Api.Tests.Collaboration;

public sealed class CollaborationTransactionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CommentAuthorizationHoldsTheWriterLockUntilTheCommentCommits(bool asSupport)
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        var clock = new BlockingCommentClock();
        using var host = fixture.CreateHost(configureServices: services => services.AddSingleton<TimeProvider>(clock));
        using var owner = host.CreateClient();
        using var support = host.CreateClient();
        await AuthenticateAsync(owner, fixture);
        await AuthenticateSupportAsync(support, fixture);
        var ticketId = (await CreateAsync(owner)).GetProperty("id").GetInt32();
        using var assigned = await owner.PutAsync($"{TicketsPath}/{ticketId}/support", null);
        await ReadAsync(assigned, HttpStatusCode.OK);

        var writer = asSupport ? support : owner;
        var commentPath = CommentsPath(ticketId);
        clock.Arm();
        var writing = Task.Run(() => writer.PostAsJsonAsync(commentPath, new { comment = "Escritura autorizada antes de revocar." }));
        try
        {
            // The clock is read only after the handler has resolved the enabled actor and verified ticket visibility.
            await clock.Entered.WaitAsync(TimeSpan.FromSeconds(10));
            await using var competitor = fixture.Open();
            var connection = (SqliteConnection)competitor.Database.GetDbConnection();
            connection.DefaultTimeout = 1;
            await connection.OpenAsync();
            var busy = Assert.Throws<SqliteException>(() =>
            {
                using var competingWrite = connection.BeginTransaction(deferred: false);
            });
            Assert.Equal(5, busy.SqliteErrorCode);
        }
        finally
        {
            clock.Release();
        }

        using var written = await writing;
        await ReadAsync(written, HttpStatusCode.Created);
        if (asSupport)
        {
            using var revoked = await owner.DeleteAsync($"{TicketsPath}/{ticketId}/support");
            await ReadAsync(revoked, HttpStatusCode.OK);
        }
        else
        {
            var user = (await ReadSessionAsync(owner)).GetProperty("id").GetString();
            await using var db = fixture.Open();
            await db.Users.Where(account => account.Id == user)
                .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.IsEnabled, false));
        }

        using var denied = await writer.PostAsJsonAsync(commentPath, new { comment = "Escritura posterior que no procede." });
        Assert.Equal(asSupport ? HttpStatusCode.NotFound : HttpStatusCode.Unauthorized, denied.StatusCode);
        await using var reopened = fixture.Open();
        Assert.Single(await reopened.Comments.ToListAsync());
    }
}
