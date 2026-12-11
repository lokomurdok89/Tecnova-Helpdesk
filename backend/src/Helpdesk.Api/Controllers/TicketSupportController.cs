using Helpdesk.Api.Contracts.Responses.Tickets;
using Helpdesk.Api.Errors;
using Helpdesk.Application.Features.Tickets.GetSupport;
using Helpdesk.Application.Features.Tickets.SetSupport;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Helpdesk.Api.Controllers;

[ApiController]
[Route("api/tickets/{id:int}/support")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class TicketSupportController(ISender sender, ILogger<TicketSupportController> logger) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Consultar la asignación y los permisos del actor")]
    [EndpointDescription("Visible para el propietario y el soporte asignado. El soporte solo puede consultar y comentar.")]
    [ProducesResponseType<TicketSupportResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TicketSupportResponse>> Get(int id, CancellationToken cancellationToken) =>
        Ok(TicketSupportResponse.From(await sender.Send(new GetTicketSupportQuery(id), cancellationToken)));

    [HttpPut]
    [EndpointSummary("Asignar el ticket a la única cuenta de soporte habilitada")]
    [EndpointDescription("Solo el propietario. La API asigna por rol y cuenta habilitada; cero o varias cuentas no modifican el ticket. Sin cuerpo.")]
    [ProducesResponseType<TicketSupportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<TicketSupportResponse>> Assign(int id, CancellationToken cancellationToken) =>
        Update(id, assign: true, cancellationToken);

    [HttpDelete]
    [EndpointSummary("Revocar el acceso del soporte al ticket")]
    [EndpointDescription("Solo el propietario. No elimina los comentarios existentes. Sin cuerpo.")]
    [ProducesResponseType<TicketSupportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<ActionResult<TicketSupportResponse>> Revoke(int id, CancellationToken cancellationToken) =>
        Update(id, assign: false, cancellationToken);

    private async Task<ActionResult<TicketSupportResponse>> Update(int id, bool assign, CancellationToken cancellationToken)
    {
        var support = await sender.Send(new SetTicketSupportCommand(id, assign), cancellationToken);
        logger.LogInformation("Support assignment request completed. Assign {Assign}. TraceId {TraceId}",
            assign, ApiProblems.TraceId(HttpContext));
        return Ok(TicketSupportResponse.From(support));
    }
}
