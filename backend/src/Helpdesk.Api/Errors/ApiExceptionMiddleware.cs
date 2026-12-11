using FluentValidation;
using Helpdesk.Application.Exceptions;
using Helpdesk.Domain.Tickets;

namespace Helpdesk.Api.Errors;

internal sealed class ApiExceptionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
        {
            context.Response.Clear();
            switch (exception)
            {
                case ValidationException validation:
                    var errors = validation.Errors.GroupBy(error => ApiProblems.FieldName(error.PropertyName))
                        .ToDictionary(group => group.Key,
                            group => group.Select(error => error.ErrorMessage).Distinct().ToArray());
                    await ApiProblems.WriteAsync(context, StatusCodes.Status400BadRequest, errors: errors);
                    break;
                case InvalidCredentialsException:
                    await ApiProblems.WriteAsync(context, StatusCodes.Status401Unauthorized, "Correo o contraseña incorrectos");
                    break;
                case AuthenticationRequiredException:
                    await ApiProblems.WriteAsync(context, StatusCodes.Status401Unauthorized);
                    break;
                case TicketNotFoundException:
                    await ApiProblems.WriteAsync(context, StatusCodes.Status404NotFound, "Ticket no encontrado");
                    break;
                case ActionForbiddenException:
                    await ApiProblems.WriteAsync(context, StatusCodes.Status403Forbidden);
                    break;
                case SupportUnavailableException:
                    await ApiProblems.WriteAsync(context, StatusCodes.Status409Conflict, ApiProblems.SupportUnavailableTitle);
                    break;
                case AmbiguousSupportRecipientException:
                    await ApiProblems.WriteAsync(context, StatusCodes.Status409Conflict, ApiProblems.SupportAmbiguousTitle);
                    break;
                case InvalidTicketStatusTransitionException:
                    await ApiProblems.WriteAsync(context, StatusCodes.Status409Conflict);
                    break;
                default:
                    await ApiProblems.WriteAsync(context, StatusCodes.Status500InternalServerError, exception: exception);
                    break;
            }
        }
    }
}
