namespace CampusEvents.Application.Authentication;

/// <summary>Contains the account details required for a welcome email.</summary>
public sealed record WelcomeEmailMessage(
    string Email,
    string FirstName,
    string LastName);
