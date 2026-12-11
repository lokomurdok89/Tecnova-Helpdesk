namespace Helpdesk.Application.Features.Tickets;

internal static class TicketEnumNames
{
    public static bool IsKnown<T>(string? value) where T : struct, Enum =>
        value is not null && Enum.IsDefined(typeof(T), value);
}
