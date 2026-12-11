using Helpdesk.Application.Abstractions.Comments;
using Helpdesk.Application.Models.Authentication;
using Helpdesk.Application.Models.Comments;
using Helpdesk.Domain.Tickets;
using Helpdesk.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Infrastructure.Persistence.Repositories;

internal sealed class SqliteCommentRepository(HelpdeskDbContext db) : ICommentRepository
{
    public async Task<CommentItem> AddAsync(int ticketId, CommentText text, DateTimeOffset createdAt, CurrentAccount actor,
        CancellationToken cancellationToken)
    {
        var comment = new TicketComment
        {
            TicketId = ticketId, Text = text.Value, CreatedAt = createdAt, CreatedBy = actor.Id, AuthorKind = actor.Role
        };
        db.Comments.Add(comment);
        await db.SaveChangesAsync(cancellationToken);
        return new CommentItem(comment.Id, comment.TicketId, comment.Text, comment.CreatedAt, comment.CreatedBy, comment.AuthorKind);
    }

    public async Task<IReadOnlyList<CommentItem>> ListAsync(int ticketId, CancellationToken cancellationToken) =>
        await db.Comments.AsNoTracking().Where(comment => comment.TicketId == ticketId)
            .OrderBy(comment => comment.CreatedAt).ThenBy(comment => comment.Id)
            .Select(comment => new CommentItem(comment.Id, comment.TicketId, comment.Text, comment.CreatedAt,
                comment.CreatedBy, comment.AuthorKind))
            .ToListAsync(cancellationToken);
}
