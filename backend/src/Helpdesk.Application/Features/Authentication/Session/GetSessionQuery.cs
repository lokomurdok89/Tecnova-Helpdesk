using Helpdesk.Application.Abstractions.Persistence;
using Helpdesk.Application.Models.Authentication;
using MediatR;

namespace Helpdesk.Application.Features.Authentication.Session;

public sealed record GetSessionQuery : IRequest<CurrentAccount>, ISnapshotRequest;
