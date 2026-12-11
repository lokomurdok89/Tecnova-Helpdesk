using Helpdesk.Application.Abstractions.Authentication;
using Helpdesk.Application.Exceptions;
using Helpdesk.Application.Models.Authentication;
using MediatR;

namespace Helpdesk.Application.Features.Authentication.Login;

internal sealed class LoginQueryHandler(IUserCredentialsVerifier credentials, IAccessTokenIssuer tokens)
    : IRequestHandler<LoginQuery, AccessToken>
{
    public async Task<AccessToken> Handle(LoginQuery query, CancellationToken cancellationToken)
    {
        var userId = await credentials.VerifyAsync(query.Email!, query.Password!, cancellationToken);
        if (userId is null)
        {
            throw new InvalidCredentialsException();
        }

        return tokens.Issue(userId);
    }
}
