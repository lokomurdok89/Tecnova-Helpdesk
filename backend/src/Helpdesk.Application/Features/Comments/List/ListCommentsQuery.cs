using Helpdesk.Application.Abstractions.Persistence;
using Helpdesk.Application.Models.Comments;
using MediatR;

namespace Helpdesk.Application.Features.Comments.List;

public sealed record ListCommentsQuery(int TicketId) : IRequest<IReadOnlyList<CommentItem>>, ISnapshotRequest;
