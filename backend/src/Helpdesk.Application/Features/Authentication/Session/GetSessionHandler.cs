using Helpdesk.Application.Abstractions.Authentication;
using Helpdesk.Application.Exceptions;
using Helpdesk.Application.Models.Authentication;
using MediatR;

namespace Helpdesk.Application.Features.Authentication.Session;

internal sealed class GetSessionHandler(ICurrentUserService currentUser, IAccountDirectory accounts)
    : IRequestHandler<GetSessionQuery, CurrentAccount>
{
    public async Task<CurrentAccount> Handle(GetSessionQuery request, CancellationToken cancellationToken) =>
        await accounts.FindEnabledAsync(currentUser.UserId, cancellationToken) ?? throw new AuthenticationRequiredException();
}
