using Helpdesk.Application.Abstractions.Authentication;
using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Application.Exceptions;
using Helpdesk.Application.Models.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.SetSupport;

internal sealed class SetTicketSupportHandler(TicketAccess access, ITicketRepository tickets, IAccountDirectory accounts)
    : IRequestHandler<SetTicketSupportCommand, TicketSupport>
{
    public async Task<TicketSupport> Handle(SetTicketSupportCommand request, CancellationToken cancellationToken)
    {
        var ticket = access.WriteTicket;
        var supportId = request.Assign ? await SelectSupportAsync(cancellationToken) : null;
        if (ticket.SupportUserId != supportId)
        {
            ticket.AssignSupport(supportId);
            await tickets.SaveChangesAsync(cancellationToken);
        }

        return TicketSupport.For(ticket, access.WriteActor.Role);
    }

    private async Task<string> SelectSupportAsync(CancellationToken cancellationToken)
    {
        var candidates = await accounts.FindEnabledSupportCandidatesAsync(cancellationToken);
        return candidates.Count switch
        {
            0 => throw new SupportUnavailableException(),
            1 => candidates[0],
            _ => throw new AmbiguousSupportRecipientException()
        };
    }
}
