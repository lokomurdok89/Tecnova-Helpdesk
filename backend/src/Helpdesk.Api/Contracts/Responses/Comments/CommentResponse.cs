using Helpdesk.Application.Models.Comments;
using System.Text.Json.Serialization;

namespace Helpdesk.Api.Contracts.Responses.Comments;

public sealed record CommentResponse(int Id, int TicketId, string Comment, DateTime CreatedAt, string CreatedBy,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? AuthorKind = null)
{
    internal static CommentResponse From(CommentItem comment, bool includeAuthorKind) =>
        new(comment.Id, comment.TicketId, comment.Text, comment.CreatedAt.UtcDateTime, comment.CreatedBy,
            includeAuthorKind ? comment.AuthorKind.ToString() : null);
}
