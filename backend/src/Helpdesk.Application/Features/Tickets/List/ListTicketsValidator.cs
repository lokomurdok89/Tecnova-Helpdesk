using FluentValidation;
using Helpdesk.Domain.Tickets;

namespace Helpdesk.Application.Features.Tickets.List;

public sealed class ListTicketsValidator : AbstractValidator<ListTicketsQuery>
{
    public ListTicketsValidator()
    {
        RuleFor(query => query.Status).Must(TicketEnumNames.IsKnown<TicketStatus>)
            .When(query => query.Status is not null).WithMessage("El estado no es válido.");
        RuleFor(query => query.Priority).ValidPriority().When(query => query.Priority is not null);
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1).WithMessage("La página debe ser mayor o igual a 1.");
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100).WithMessage("El tamaño de página debe estar entre 1 y 100.");
    }
}
