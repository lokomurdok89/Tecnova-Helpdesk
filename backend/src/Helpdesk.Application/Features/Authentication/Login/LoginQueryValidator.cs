using FluentValidation;

namespace Helpdesk.Application.Features.Authentication.Login;

public sealed class LoginQueryValidator : AbstractValidator<LoginQuery>
{
    public LoginQueryValidator()
    {
        RuleFor(query => query.Email).NotEmpty().WithMessage("El correo es obligatorio.");
        RuleFor(query => query.Password).NotEmpty().WithMessage("La contraseña es obligatoria.");
    }
}
