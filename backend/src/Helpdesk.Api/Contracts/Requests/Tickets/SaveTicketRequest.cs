namespace Helpdesk.Api.Contracts.Requests.Tickets;

public sealed record SaveTicketRequest(string? Title, string? Description, string? Priority);
