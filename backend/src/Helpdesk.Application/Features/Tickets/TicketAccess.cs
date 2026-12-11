using Helpdesk.Application.Abstractions.Authentication;
using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Application.Exceptions;
using Helpdesk.Application.Models.Authentication;
using Helpdesk.Domain.Identity;
using Helpdesk.Domain.Tickets;

namespace Helpdesk.Application.Features.Tickets;

internal sealed class TicketAccess(ICurrentUserService currentUser, IAccountDirectory accounts, ITicketRepository tickets)
{
    private (CurrentAccount Actor, Ticket? Ticket)? authorizedWrite;

    public CurrentAccount WriteActor => authorizedWrite?.Actor ?? throw new InvalidOperationException("No authorized ticket write.");
    public Ticket WriteTicket => authorizedWrite?.Ticket ?? throw new InvalidOperationException("No authorized ticket resource.");

    public async Task<CurrentAccount> ActorAsync(CancellationToken cancellationToken) =>
        await accounts.FindEnabledAsync(currentUser.UserId, cancellationToken) ?? throw new AuthenticationRequiredException();

    public async Task<Ticket> VisibleAsync(int id, CurrentAccount actor, CancellationToken cancellationToken) =>
        await tickets.FindVisibleAsync(id, actor, cancellationToken) ?? throw new TicketNotFoundException();

    public async Task<T> RunAuthorizedWriteAsync<T>(ITicketWriteRequest requirement, Func<Task<T>> execute,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var ticket = requirement.AuthorizationTicketId is { } id ? await VisibleAsync(id, actor, cancellationToken) : null;
        if (requirement.RequiresRequester && actor.Role != UserRole.Requester)
        {
            throw new ActionForbiddenException();
        }

        // Reuse the checked actor and tracked ticket only while this authorized command executes.
        var previous = authorizedWrite;
        authorizedWrite = (actor, ticket);
        try
        {
            return await execute();
        }
        finally
        {
            authorizedWrite = previous;
        }
    }
}
