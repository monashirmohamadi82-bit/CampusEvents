namespace CampusEvents.Application.Events;

public interface IEventNotificationSender
{
    Task SendAsync(
        string recipientEmail,
        string subject,
        string textBody,
        CancellationToken cancellationToken);
}