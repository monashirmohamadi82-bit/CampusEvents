namespace CampusEvents.Application.Authentication;

/// <summary>Sends account confirmation messages without exposing tokens through the API.</summary>
public interface IEmailSender
{
    /// <remarks>
    /// Implementations should throw <see cref="EmailDeliveryException"/> for delivery failures
    /// and must not log the confirmation token.
    /// </remarks>
    Task SendEmailConfirmationAsync(
        EmailConfirmationMessage message,
        CancellationToken cancellationToken);

    /// <remarks>The reactivation token must not be written to logs.</remarks>
    Task SendAccountReactivationAsync(
        AccountReactivationMessage message,
        CancellationToken cancellationToken);

    /// <remarks>
    /// Implementations should throw <see cref="EmailDeliveryException"/> for delivery failures
    /// and must not log the password-reset code.
    /// </remarks>
    Task SendPasswordResetCodeAsync(
        PasswordResetCodeMessage message,
        CancellationToken cancellationToken);

    /// <remarks>
    /// Implementations should throw <see cref="EmailDeliveryException"/> for delivery failures
    /// and must not log personal information from the welcome message.
    /// </remarks>
    Task SendWelcomeEmailAsync(
        WelcomeEmailMessage message,
        CancellationToken cancellationToken);
}
