using System.ComponentModel.DataAnnotations;

namespace Helpdesk.Api.Contracts.Requests.Tickets;

public sealed class ListTicketsRequest
{
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Status { get; init; }

    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Priority { get; init; }

    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Q { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}
