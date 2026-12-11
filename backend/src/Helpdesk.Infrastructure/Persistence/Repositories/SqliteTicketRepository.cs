using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Application.Models.Authentication;
using Helpdesk.Application.Models.Tickets;
using Helpdesk.Domain.Identity;
using Helpdesk.Domain.Tickets;
using Helpdesk.Infrastructure.Persistence.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Infrastructure.Persistence.Repositories;

internal sealed class SqliteTicketRepository(HelpdeskDbContext db) : ITicketRepository
{
    public async Task AddAsync(Ticket ticket, CancellationToken cancellationToken)
    {
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<Ticket?> FindVisibleAsync(int id, CurrentAccount actor, CancellationToken cancellationToken) =>
        Visible(actor).SingleOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);

    public async Task<TicketPage> ListVisibleAsync(CurrentAccount actor, TicketStatus? status, TicketPriority? priority,
        string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = Visible(actor).AsNoTracking();
        if (status is not null)
        {
            query = query.Where(ticket => ticket.Status == status.Value);
        }

        if (priority is not null)
        {
            query = query.Where(ticket => ticket.Priority == priority.Value);
        }

        if (!string.IsNullOrEmpty(search))
        {
            SqliteTicketSearch.Register((SqliteConnection)db.Database.GetDbConnection());
            query = query.Where(ticket => SqliteTicketSearch.Contains(ticket.Title, search) ||
                SqliteTicketSearch.Contains(ticket.Description, search));
        }

        var total = await query.CountAsync(cancellationToken);
        var skip = (page - 1L) * pageSize;
        if (skip >= total)
        {
            return new TicketPage([], page, pageSize, total);
        }

        var items = await Project(RecentFirst(query).Skip((int)skip).Take(pageSize)).ToListAsync(cancellationToken);
        return new TicketPage(items, page, pageSize, total);
    }

    public async Task<TicketDashboard> DashboardAsync(CurrentAccount actor, CancellationToken cancellationToken)
    {
        var query = Visible(actor).AsNoTracking();
        var counts = await query.GroupBy(ticket => new { ticket.Status, ticket.Priority })
            .Select(group => new { group.Key.Status, group.Key.Priority, Total = group.Count() })
            .ToListAsync(cancellationToken);
        var byStatus = Enum.GetValues<TicketStatus>().ToDictionary(status => status.ToString(),
            status => counts.Where(row => row.Status == status).Sum(row => row.Total));
        var byPriority = Enum.GetValues<TicketPriority>().ToDictionary(priority => priority.ToString(),
            priority => counts.Where(row => row.Priority == priority).Sum(row => row.Total));
        var activeCritical = counts.Where(row => row.Priority == TicketPriority.Critical &&
            row.Status is TicketStatus.Open or TicketStatus.InProgress).Sum(row => row.Total);
        var recent = await Project(RecentFirst(query).Take(5)).ToListAsync(cancellationToken);
        return new TicketDashboard(counts.Sum(row => row.Total), activeCritical, byStatus, byPriority, recent);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken) =>
        await db.SaveChangesAsync(cancellationToken);

    public async Task SaveStatusChangeAsync(IReadOnlyList<TicketStatusTransition> transitions, CancellationToken cancellationToken)
    {
        db.StatusTransitions.AddRange(transitions);
        // Finding the ticket tracks it: the same save writes it and every new transition.
        await db.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<Ticket> Visible(CurrentAccount actor) => actor.Role == UserRole.Support
        ? db.Tickets.Where(ticket => ticket.SupportUserId == actor.Id)
        : db.Tickets.Where(ticket => ticket.CreatedBy == actor.Id);

    private static IOrderedQueryable<Ticket> RecentFirst(IQueryable<Ticket> query) =>
        query.OrderByDescending(ticket => ticket.CreatedAt).ThenByDescending(ticket => ticket.Id);

    private static IQueryable<TicketListItem> Project(IQueryable<Ticket> query) =>
        query.Select(ticket => new TicketListItem(ticket.Id, ticket.Title, ticket.Priority, ticket.Status, ticket.CreatedAt));
}
