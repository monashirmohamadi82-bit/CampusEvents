namespace CampusEvents.Infrastructure.Persistence;

public sealed class PasswordResetChallenge
{
    public required string UserId { get; set; }

    public string? CodeHash { get; set; }

    public DateTimeOffset CodeExpiresAtUtc { get; set; }

    public int FailedAttempts { get; set; }

    public DateTimeOffset LastCodeSentAtUtc { get; set; }

    public DateTimeOffset ResendWindowStartedAtUtc { get; set; }

    public int ResendCount { get; set; }

    public string? ResetGrantHash { get; set; }

    public DateTimeOffset? ResetGrantExpiresAtUtc { get; set; }

    public DateTimeOffset? CodeVerifiedAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
