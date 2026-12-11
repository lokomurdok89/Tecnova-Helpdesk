using Helpdesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using System.Security.Claims;

namespace Helpdesk.Api.Tests.Identity;

// Only added as an MVC application part by the integration test host.
[ApiController]
[Route("__tests/identity")]
public sealed class ProtectedProbeController(HelpdeskDbContext db, ResourceProbe probe) : ControllerBase
{
    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id, CancellationToken cancellationToken)
    {
        probe.Reads++;
        var exists = await db.Users.AnyAsync(user => user.Id == id, cancellationToken);
        return exists ? Ok(new { subject = User.FindFirstValue(JwtRegisteredClaimNames.Sub) }) : NotFound();
    }
}
