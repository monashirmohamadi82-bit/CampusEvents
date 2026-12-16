namespace CampusEvents.Application.Authentication.DTOs;

/// <summary>Returns the temporary authorization required to reset a password.</summary>
public sealed record VerifyResetCodeResponse(string ResetToken);
