using Helpdesk.Application.Abstractions.Persistence;
using Helpdesk.Application.Models.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.GetSupport;

public sealed record GetTicketSupportQuery(int Id) : IRequest<TicketSupport>, ISnapshotRequest;
