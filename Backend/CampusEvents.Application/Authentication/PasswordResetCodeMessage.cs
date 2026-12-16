namespace CampusEvents.Application.Authentication;

/// <summary>Contains the one-time code sent to a user during password recovery.</summary>
public sealed record PasswordResetCodeMessage(string Email, string Code);
