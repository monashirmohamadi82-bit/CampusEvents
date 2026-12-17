namespace CampusEvents.Application.Authentication;

public sealed record AccountReactivationMessage(
    string UserId,
    string Email,
    string FirstName,
    string Token);
