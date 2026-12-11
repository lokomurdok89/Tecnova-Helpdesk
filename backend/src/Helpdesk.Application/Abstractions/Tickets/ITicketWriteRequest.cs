using Helpdesk.Application.Abstractions.Persistence;

namespace Helpdesk.Application.Abstractions.Tickets;

public interface ITicketWriteRequest : IWriteRequest
{
    int? AuthorizationTicketId { get; }
    bool RequiresRequester { get; }
}
