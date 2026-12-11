using Helpdesk.Application.Abstractions.Persistence;
using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Application.Features.Tickets;
using MediatR;

namespace Helpdesk.Application.Behaviors;

internal sealed class TicketWriteBehavior<TRequest, TResponse>(IRequestTransaction transaction, TicketAccess access)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken) =>
        request is ITicketWriteRequest write
            ? transaction.RunAsync(write: true,
                () => access.RunAuthorizedWriteAsync(write, () => next(cancellationToken), cancellationToken), cancellationToken)
            : next(cancellationToken);
}
