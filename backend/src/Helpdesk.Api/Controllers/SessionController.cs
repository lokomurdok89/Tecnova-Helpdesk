using Helpdesk.Api.Contracts.Responses;
using Helpdesk.Application.Features.Authentication.Session;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Helpdesk.Api.Controllers;

[ApiController]
[Route("api/session")]
public sealed class SessionController(ISender sender) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Consultar la sesión autenticada")]
    [EndpointDescription("El rol y la identidad se obtienen de la cuenta habilitada en el servidor.")]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SessionResponse>> Get(CancellationToken cancellationToken) =>
        Ok(SessionResponse.From(await sender.Send(new GetSessionQuery(), cancellationToken)));
}
