using FluentValidation;
using Helpdesk.Application.Behaviors;
using Helpdesk.Application.Features.Authentication.Login;
using Helpdesk.Application.Features.Comments.Create;
using Helpdesk.Application.Features.Tickets.ChangeStatus;
using Helpdesk.Application.Features.Tickets.Create;
using Helpdesk.Application.Features.Tickets.Edit;
using Helpdesk.Application.Features.Tickets.List;
using Helpdesk.Application.Features.Tickets;
using Microsoft.Extensions.DependencyInjection;

namespace Helpdesk.Application;

public static class ApplicationServices
{
    public static void AddHelpdeskApplication(this IServiceCollection services)
    {
        services.AddMediatR(options =>
        {
            options.RegisterServicesFromAssemblyContaining<LoginQuery>();
            options.AddOpenBehavior(typeof(TicketWriteBehavior<,>));
            options.AddOpenBehavior(typeof(ValidationBehavior<,>));
            options.AddOpenBehavior(typeof(RequestTransactionBehavior<,>));
        });
        services.AddScoped<TicketAccess>();
        services.AddScoped<IValidator<LoginQuery>, LoginQueryValidator>();
        services.AddScoped<IValidator<CreateCommentCommand>, CreateCommentValidator>();
        services.AddScoped<IValidator<CreateTicketCommand>, CreateTicketValidator>();
        services.AddScoped<IValidator<EditTicketCommand>, EditTicketValidator>();
        services.AddScoped<IValidator<ChangeTicketStatusCommand>, ChangeTicketStatusValidator>();
        services.AddScoped<IValidator<ListTicketsQuery>, ListTicketsValidator>();
    }
}
