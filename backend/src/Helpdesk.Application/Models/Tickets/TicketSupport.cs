using Helpdesk.Domain.Identity;
using Helpdesk.Domain.Tickets;

namespace Helpdesk.Application.Models.Tickets;

public sealed record TicketSupport(bool Assigned, bool CanEdit, bool CanChangeStatus, bool CanManageSupport, bool CanComment)
{
    internal static TicketSupport For(Ticket ticket, UserRole role)
    {
        var ownsTicket = role == UserRole.Requester;
        return new TicketSupport(ticket.SupportUserId is not null, ownsTicket, ownsTicket, ownsTicket, CanComment: true);
    }
}
