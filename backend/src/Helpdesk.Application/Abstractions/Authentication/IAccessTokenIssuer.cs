using Helpdesk.Application.Models.Authentication;

namespace Helpdesk.Application.Abstractions.Authentication;

public interface IAccessTokenIssuer
{
    AccessToken Issue(string userId);
}
