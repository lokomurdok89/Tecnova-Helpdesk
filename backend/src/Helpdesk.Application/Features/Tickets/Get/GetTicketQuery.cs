using Helpdesk.Application.Abstractions.Persistence;
using Helpdesk.Domain.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.Get;

public sealed record GetTicketQuery(int Id) : IRequest<Ticket>, ISnapshotRequest;
