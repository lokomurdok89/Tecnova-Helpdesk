using Helpdesk.Api.Contracts.Requests;
using Helpdesk.Api.Contracts.Responses;
using Helpdesk.Api.Errors;
using Helpdesk.Application.Features.Authentication.Login;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Helpdesk.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(ISender sender, ILogger<AuthController> logger) : ControllerBase
{
    [HttpPost("login")]
    [EndpointSummary("Iniciar sesión y obtener un token JWT")]
    [EndpointDescription("Ambos roles pueden usar su correo registrado. Se conserva el alias exacto de la cuenta de soporte de demo.")]
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<LoginResponse>> Login(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] LoginRequest? request, CancellationToken cancellationToken)
    {
        var token = await sender.Send(new LoginQuery(request?.Email, request?.Password), cancellationToken);
        logger.LogInformation("Access token issued. TraceId {TraceId}", ApiProblems.TraceId(HttpContext));
        return Ok(new LoginResponse(token.Value, token.ExpiresAt));
    }
}
