using Helpdesk.Application.Models.Authentication;

namespace Helpdesk.Api.Contracts.Responses;

public sealed record SessionResponse(string Id, string DisplayName, string Role)
{
    internal static SessionResponse From(CurrentAccount account) => new(account.Id, account.DisplayName, account.Role.ToString());
}
