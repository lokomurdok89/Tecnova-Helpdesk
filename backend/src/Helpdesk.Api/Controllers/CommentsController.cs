using Helpdesk.Api.Contracts.Requests.Comments;
using Helpdesk.Api.Contracts.Responses.Comments;
using Helpdesk.Api.Errors;
using Helpdesk.Application.Features.Comments.Create;
using Helpdesk.Application.Features.Comments.List;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Helpdesk.Api.Controllers;

[ApiController]
[Route("api/tickets/{id:int}/comments")]
public sealed class CommentsController(ISender sender, ILogger<CommentsController> logger) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Consultar los comentarios de un ticket visible")]
    [EndpointDescription("Propietario o soporte asignado, incluso en Closed. includeAuthorKind=true añade el rol histórico. Orden cronológico y por ID.")]
    [ProducesResponseType<CommentResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CommentResponse[]>> List(int id, CancellationToken cancellationToken,
        [FromQuery] bool includeAuthorKind = false)
    {
        var comments = await sender.Send(new ListCommentsQuery(id), cancellationToken);
        return Ok(comments.Select(comment => CommentResponse.From(comment, includeAuthorKind)).ToArray());
    }

    [HttpPost]
    [EndpointSummary("Agregar un comentario a un ticket visible")]
    [EndpointDescription("Propietario o soporte asignado, incluso en Closed. includeAuthorKind=true añade el rol histórico.")]
    [ProducesResponseType<CommentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CommentResponse>> Create(int id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateCommentRequest? request,
        CancellationToken cancellationToken, [FromQuery] bool includeAuthorKind = false)
    {
        var created = await sender.Send(new CreateCommentCommand(id, request?.Comment), cancellationToken);
        logger.LogInformation("Comment created. TraceId {TraceId}", ApiProblems.TraceId(HttpContext));
        return StatusCode(StatusCodes.Status201Created, CommentResponse.From(created, includeAuthorKind));
    }
}
