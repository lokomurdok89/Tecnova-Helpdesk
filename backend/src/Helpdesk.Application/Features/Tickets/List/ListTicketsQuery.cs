using Helpdesk.Application.Abstractions.Persistence;
using Helpdesk.Application.Models.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.List;

public sealed record ListTicketsQuery(string? Status, string? Priority, string? Q, int Page, int PageSize)
    : IRequest<TicketPage>, ISnapshotRequest;
