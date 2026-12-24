namespace CampusEvents.Infrastructure.Persistence;

public interface IEmailNotificationOutbox
{
    void Enqueue(EmailNotification notification);
}