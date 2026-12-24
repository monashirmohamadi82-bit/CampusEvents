using CampusEvents.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public sealed class EmailNotificationOutboxTests
{
    [Fact]
    public void Enqueue_AddsNotificationAsAddedEntity_WithoutSavingChanges()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=OutboxTest;")
            .Options;

        using var dbContext = new ApplicationDbContext(options);
        var outbox = new EmailNotificationOutbox(dbContext);

        var notification = new EmailNotification
        {
            Type = EmailNotificationType.RegistrationConfirmed,
            RecipientEmail = "test@example.com",
            Payload = "{}",
            DeduplicationKey = "test-registration-confirmed",
            CreatedAtUtc = DateTimeOffset.UtcNow,
            NextAttemptAtUtc = DateTimeOffset.UtcNow
        };

        outbox.Enqueue(notification);

        Assert.Equal(
            EntityState.Added,
            dbContext.Entry(notification).State);
    }
}