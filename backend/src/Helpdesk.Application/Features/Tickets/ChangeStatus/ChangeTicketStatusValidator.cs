using FluentValidation;
using Helpdesk.Domain.Tickets;

namespace Helpdesk.Application.Features.Tickets.ChangeStatus;

public sealed class ChangeTicketStatusValidator : AbstractValidator<ChangeTicketStatusCommand>
{
    public ChangeTicketStatusValidator() =>
        RuleFor(command => command.Status).Must(TicketEnumNames.IsKnown<TicketStatus>)
            .WithMessage("El estado no es válido.");
}
