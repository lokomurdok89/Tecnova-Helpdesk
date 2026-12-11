using Helpdesk.Application.Models.Tickets;

namespace Helpdesk.Api.Contracts.Responses.Tickets;

public sealed record TicketSupportResponse(bool Assigned, bool CanEdit, bool CanChangeStatus, bool CanManageSupport, bool CanComment)
{
    internal static TicketSupportResponse From(TicketSupport support) =>
        new(support.Assigned, support.CanEdit, support.CanChangeStatus, support.CanManageSupport, support.CanComment);
}
