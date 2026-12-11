using FluentValidation;
using Helpdesk.Domain.Tickets;

namespace Helpdesk.Application.Features.Tickets;

internal static class TicketDetailsRules
{
    public static void ValidTitle<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(title => !string.IsNullOrWhiteSpace(title) && title.Length is >= Ticket.MinTitleLength and <= Ticket.MaxTitleLength)
            .WithMessage($"El título debe tener entre {Ticket.MinTitleLength} y {Ticket.MaxTitleLength} caracteres.");

    public static void ValidDescription<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(description => !string.IsNullOrWhiteSpace(description) &&
            description.Length is >= Ticket.MinDescriptionLength and <= Ticket.MaxDescriptionLength)
            .WithMessage($"La descripción debe tener entre {Ticket.MinDescriptionLength} y {Ticket.MaxDescriptionLength} caracteres.");

    public static IRuleBuilderOptions<T, string?> ValidPriority<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(TicketEnumNames.IsKnown<TicketPriority>).WithMessage("La prioridad no es válida.");
}
