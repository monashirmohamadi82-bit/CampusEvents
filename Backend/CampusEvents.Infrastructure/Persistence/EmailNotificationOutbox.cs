namespace CampusEvents.Infrastructure.Persistence;

public sealed class EmailNotificationOutbox(
    ApplicationDbContext dbContext) : IEmailNotificationOutbox
{
    public void Enqueue(EmailNotification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);

        dbContext.EmailNotifications.Add(notification);
    }
}