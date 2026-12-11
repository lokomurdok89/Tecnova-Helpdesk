using Helpdesk.Api.Contracts.Responses.Tickets;
using Helpdesk.Application.Features.Tickets.GetDashboard;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Helpdesk.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public sealed class DashboardController(ISender sender) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Consultar el resumen de tickets visibles")]
    [EndpointDescription("Agrega todos los tickets propios del solicitante o asignados al soporte. Crítico activo = Critical en Open o InProgress.")]
    [ProducesResponseType<DashboardResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardResponse>> Get(CancellationToken cancellationToken) =>
        Ok(DashboardResponse.From(await sender.Send(new GetDashboardQuery(), cancellationToken)));
}
