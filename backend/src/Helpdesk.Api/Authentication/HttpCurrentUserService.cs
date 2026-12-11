using Helpdesk.Application.Abstractions.Authentication;
using Helpdesk.Application.Exceptions;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Helpdesk.Api.Authentication;

internal sealed class HttpCurrentUserService(IHttpContextAccessor contextAccessor) : ICurrentUserService
{
    public string UserId
    {
        get
        {
            var principal = contextAccessor.HttpContext?.User;
            var userId = principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
            return principal?.Identity?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(userId)
                ? userId
                : throw new AuthenticationRequiredException();
        }
    }
}
