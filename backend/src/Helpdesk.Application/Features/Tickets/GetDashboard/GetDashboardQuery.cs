using Helpdesk.Application.Abstractions.Persistence;
using Helpdesk.Application.Models.Tickets;
using MediatR;

namespace Helpdesk.Application.Features.Tickets.GetDashboard;

public sealed record GetDashboardQuery : IRequest<TicketDashboard>, ISnapshotRequest;
