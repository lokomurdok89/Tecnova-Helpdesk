using Helpdesk.Application.Abstractions.Persistence;
using Helpdesk.Application.Abstractions.Tickets;
using MediatR;

namespace Helpdesk.Application.Behaviors;

internal sealed class RequestTransactionBehavior<TRequest, TResponse>(IRequestTransaction transaction)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken) =>
        request is ISnapshotRequest and not ITicketWriteRequest
            ? transaction.RunAsync(request is IWriteRequest, () => next(cancellationToken), cancellationToken)
            : next(cancellationToken);
}
