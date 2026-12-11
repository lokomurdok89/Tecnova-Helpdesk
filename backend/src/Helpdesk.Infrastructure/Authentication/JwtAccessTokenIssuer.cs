using Helpdesk.Application.Abstractions.Authentication;
using Helpdesk.Application.Models.Authentication;
using Helpdesk.Infrastructure.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;

namespace Helpdesk.Infrastructure.Authentication;

internal sealed class JwtAccessTokenIssuer(JwtSettings settings, TimeProvider clock) : IAccessTokenIssuer
{
    private readonly JsonWebTokenHandler handler = new();

    public AccessToken Issue(string userId)
    {
        // JWT timestamps are whole seconds; return the same instant encoded in exp.
        var issued = DateTimeOffset.FromUnixTimeSeconds(clock.GetUtcNow().ToUnixTimeSeconds()).UtcDateTime;
        var expires = issued.AddMinutes(settings.LifetimeMinutes);
        var token = handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, userId)]),
            IssuedAt = issued,
            NotBefore = issued,
            Expires = expires,
            SigningCredentials = new SigningCredentials(settings.SigningKey, JwtSettings.SigningAlgorithm)
        });

        return new AccessToken(token, expires);
    }
}
