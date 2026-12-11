using FluentValidation;

namespace Helpdesk.Application.Features.Tickets.Edit;

public sealed class EditTicketValidator : AbstractValidator<EditTicketCommand>
{
    public EditTicketValidator()
    {
        RuleFor(command => command.Title).ValidTitle();
        RuleFor(command => command.Description).ValidDescription();
        RuleFor(command => command.Priority).ValidPriority();
    }
}
