using Helpdesk.Api.Contracts.Requests.Tickets;
using Helpdesk.Api.Contracts.Responses.Tickets;
using Helpdesk.Api.Errors;
using Helpdesk.Application.Features.Tickets.ChangeStatus;
using Helpdesk.Application.Features.Tickets.Create;
using Helpdesk.Application.Features.Tickets.Edit;
using Helpdesk.Application.Features.Tickets.Get;
using Helpdesk.Application.Features.Tickets.List;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Helpdesk.Api.Controllers;

[ApiController]
[Route("api/tickets")]
public sealed class TicketsController(ISender sender, ILogger<TicketsController> logger) : ControllerBase
{
    private const string DetailRoute = "GetTicketById";

    [HttpPost]
    [EndpointSummary("Crear un ticket en estado Open")]
    [EndpointDescription("Solo los solicitantes pueden crear tickets.")]
    [ProducesResponseType<TicketResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TicketResponse>> Create(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SaveTicketRequest? request, CancellationToken cancellationToken)
    {
        var ticket = await sender.Send(new CreateTicketCommand(request?.Title, request?.Description, request?.Priority),
            cancellationToken);
        LogWrite("Create");
        return Created(Url.RouteUrl(DetailRoute, new { id = ticket.Id }), TicketResponse.From(ticket));
    }

    [HttpGet]
    [EndpointSummary("Listar y buscar tickets visibles con filtros y paginación")]
    [EndpointDescription("El solicitante ve los propios y el soporte los asignados. Orden descendente por fecha de creación e ID.")]
    [ProducesResponseType<TicketPageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TicketPageResponse>> List([FromQuery] ListTicketsRequest request,
        CancellationToken cancellationToken)
    {
        var page = await sender.Send(new ListTicketsQuery(request.Status, request.Priority, request.Q, request.Page,
            request.PageSize), cancellationToken);
        return Ok(TicketPageResponse.From(page));
    }

    [HttpGet("{id:int}", Name = DetailRoute)]
    [EndpointSummary("Consultar un ticket visible por ID")]
    [EndpointDescription("El propietario o el soporte actualmente asignado pueden consultar el detalle.")]
    [ProducesResponseType<TicketResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketResponse>> GetById(int id, CancellationToken cancellationToken) =>
        Ok(TicketResponse.From(await sender.Send(new GetTicketQuery(id), cancellationToken)));

    [HttpPut("{id:int}")]
    [EndpointSummary("Editar el título, la descripción y la prioridad de un ticket propio")]
    [ProducesResponseType<TicketResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TicketResponse>> Edit(int id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SaveTicketRequest? request, CancellationToken cancellationToken)
    {
        var ticket = await sender.Send(new EditTicketCommand(id, request?.Title, request?.Description, request?.Priority),
            cancellationToken);
        LogWrite("Edit");
        return Ok(TicketResponse.From(ticket));
    }

    [HttpPatch("{id:int}/status")]
    [EndpointSummary("Cambiar el estado de un ticket propio")]
    [EndpointDescription("Solo el propietario. Un avance registra todos los pasos intermedios; repetir el estado actual no produce cambios.")]
    [ProducesResponseType<TicketResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TicketResponse>> ChangeStatus(int id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ChangeTicketStatusRequest? request,
        CancellationToken cancellationToken)
    {
        var ticket = await sender.Send(new ChangeTicketStatusCommand(id, request?.Status), cancellationToken);
        LogWrite("ChangeStatus");
        return Ok(TicketResponse.From(ticket));
    }

    private void LogWrite(string operation) =>
        logger.LogInformation("Ticket operation {Operation} completed. TraceId {TraceId}", operation, ApiProblems.TraceId(HttpContext));
}
