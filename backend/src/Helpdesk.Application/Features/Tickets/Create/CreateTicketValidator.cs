using FluentValidation;

namespace Helpdesk.Application.Features.Tickets.Create;

public sealed class CreateTicketValidator : AbstractValidator<CreateTicketCommand>
{
    public CreateTicketValidator()
    {
        RuleFor(command => command.Title).ValidTitle();
        RuleFor(command => command.Description).ValidDescription();
        RuleFor(command => command.Priority).ValidPriority();
    }
}
