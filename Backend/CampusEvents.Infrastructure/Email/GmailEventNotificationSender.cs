using System.Net;
using System.Net.Mail;
using CampusEvents.Application.Events;
using CampusEvents.Application.Authentication;
using Microsoft.Extensions.Options;

namespace CampusEvents.Infrastructure.Email;

public sealed class GmailEventNotificationSender(
    IOptions<GmailSmtpOptions> options) : IEventNotificationSender
{
    private readonly GmailSmtpOptions _options = options.Value;

    public async Task SendAsync(
        string recipientEmail,
        string subject,
        string textBody,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.SenderAddress) ||
            string.IsNullOrWhiteSpace(_options.AppPassword))
        {
            throw new EmailDeliveryException();
        }

        try
        {
            using var message = new MailMessage(
                _options.SenderAddress,
                recipientEmail,
                subject,
                textBody);

            using var client = new SmtpClient("smtp.gmail.com", 587)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(
                    _options.SenderAddress,
                    _options.AppPassword)
            };

            cancellationToken.ThrowIfCancellationRequested();

            await client.SendMailAsync(message, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is SmtpException or
            InvalidOperationException or
            IOException)
        {
            throw new EmailDeliveryException();
        }
    }
}