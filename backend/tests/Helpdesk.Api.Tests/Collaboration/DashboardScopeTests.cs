using Helpdesk.Api.Tests.Identity;
using Helpdesk.Api.Tests.Tickets;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using static Helpdesk.Api.Tests.Tickets.TicketsHttp;

namespace Helpdesk.Api.Tests.Collaboration;

public sealed class DashboardScopeTests
{
    [Fact]
    public async Task AggregationsAndRecentTicketsUseScopedRowsNotTheCurrentListPage()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        var clock = new TicketTestClock();
        using var host = fixture.CreateHost(configureServices: services => services.AddSingleton<TimeProvider>(clock));
        using var owner = host.CreateClient();
        using var other = host.CreateClient();
        using var support = host.CreateClient();
        await AuthenticateAsync(owner, fixture);
        await AuthenticateAsync(other, fixture, second: true);
        await AuthenticateSupportAsync(support, fixture);

        AssertDashboard(await DashboardAsync(support), 0, 0);
        var owned = new List<int>();
        for (var index = 0; index < 6; index++)
        {
            var ticket = await CreateAsync(owner, title: $"Tickets visibles {index}", priority: index < 2 ? "Critical" : "High");
            owned.Add(ticket.GetProperty("id").GetInt32());
        }

        await CreateAsync(other, priority: "Critical");
        using var closed = await owner.PatchAsJsonAsync(StatusPath(owned[0]), new { status = "Closed" });
        await ReadAsync(closed, HttpStatusCode.OK);
        using var inProgress = await owner.PatchAsJsonAsync(StatusPath(owned[1]), new { status = "InProgress" });
        await ReadAsync(inProgress, HttpStatusCode.OK);

        foreach (var id in owned.Take(2))
        {
            using var assigned = await owner.PutAsync($"{TicketsPath}/{id}/support", null);
            await ReadAsync(assigned, HttpStatusCode.OK);
        }

        using var listed = await support.GetAsync(TicketsPath + "?q=visibles&pageSize=1");
        var list = await ReadAsync(listed, HttpStatusCode.OK);
        Assert.Equal(2, list.GetProperty("total").GetInt32());
        Assert.Single(list.GetProperty("items").EnumerateArray());
        var summary = await DashboardAsync(support);
        AssertDashboard(summary, 2, 1, owned[1], owned[0]);
        Assert.Equal(2, summary.GetProperty("byPriority").GetProperty("Critical").GetInt32());
        Assert.Equal(1, summary.GetProperty("byStatus").GetProperty("InProgress").GetInt32());
        Assert.Equal(1, summary.GetProperty("byStatus").GetProperty("Closed").GetInt32());

        AssertDashboard(await DashboardAsync(owner), 6, 1, owned.Skip(1).Reverse().ToArray());
        var otherSummary = await DashboardAsync(other);
        Assert.Equal(1, otherSummary.GetProperty("total").GetInt32());
        using var revoked = await owner.DeleteAsync($"{TicketsPath}/{owned[1]}/support");
        await ReadAsync(revoked, HttpStatusCode.OK);
        AssertDashboard(await DashboardAsync(support), 1, 0, owned[0]);
    }

    private static void AssertDashboard(JsonElement json, int count, int critical, params int[] recent)
    {
        AssertFields(json, "total", "activeCritical", "byStatus", "byPriority", "recentTickets");
        Assert.Equal(count, json.GetProperty("total").GetInt32());
        Assert.Equal(critical, json.GetProperty("activeCritical").GetInt32());
        var byStatus = json.GetProperty("byStatus");
        var byPriority = json.GetProperty("byPriority");
        AssertFields(byStatus, "Open", "InProgress", "Resolved", "Closed");
        AssertFields(byPriority, "Low", "Medium", "High", "Critical");
        Assert.Equal(count, byStatus.EnumerateObject().Sum(field => field.Value.GetInt32()));
        Assert.Equal(count, byPriority.EnumerateObject().Sum(field => field.Value.GetInt32()));
        var items = json.GetProperty("recentTickets").EnumerateArray().ToArray();
        Assert.Equal(recent, items.Select(item => item.GetProperty("id").GetInt32()));
        Assert.All(items, item => AssertFields(item, "id", "title", "priority", "status", "createdAt"));
    }
}
