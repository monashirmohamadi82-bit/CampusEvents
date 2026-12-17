namespace CampusEvents.Application.Authentication;

public sealed record EmailConfirmationMessage(
    string UserId,
    string Email,
    string FirstName,
    string ConfirmationToken,
    string? NewEmail = null);
