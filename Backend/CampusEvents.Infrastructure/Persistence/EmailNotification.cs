
namespace CampusEvents.Infrastructure.Persistence;

public enum EmailNotificationType
{
    RegistrationConfirmed = 1,
    RegistrationWaitlisted = 2,
    RegistrationCancelled = 3,
    WaitlistPromoted = 4
}

public enum EmailNotificationStatus
{
    Pending = 0,
    Processing = 1,
    Sent = 2,
    Failed = 3
}

public sealed class EmailNotification
{
    public long Id { get; set; }

    public EmailNotificationType Type { get; set; }

    public required string RecipientEmail { get; set; }

    public required string Payload { get; set; }

    public EmailNotificationStatus Status { get; set; } =
        EmailNotificationStatus.Pending;

    public int AttemptCount { get; set; }

    public DateTimeOffset NextAttemptAtUtc { get; set; }

    public DateTimeOffset? LockedUntilUtc { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset? SentAtUtc { get; set; }

    public string? LastError { get; set; }

    public required string DeduplicationKey { get; set; }
}
