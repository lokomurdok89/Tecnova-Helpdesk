using Helpdesk.Application.Models.Authentication;
using MediatR;

namespace Helpdesk.Application.Features.Authentication.Login;

public sealed class LoginQuery(string? email, string? password) : IRequest<AccessToken>
{
    public string? Email { get; } = email;
    public string? Password { get; } = password;
}
