
using System.Text.Json;
using CampusEvents.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using CampusEvents.Application.Events;

namespace CampusEvents.Infrastructure.Email;

public sealed class EmailNotificationWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<EmailNotificationWorker> logger) : BackgroundService
{
    private const int MaximumAttempts = 5;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(2);

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        logger.LogInformation("Email notification worker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var processed = await ProcessOneAsync(stoppingToken);

                if (!processed)
                {
                    await Task.Delay(PollInterval, stoppingToken);
                }
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "An error occurred while processing email notifications.");

                await Task.Delay(PollInterval, stoppingToken);
            }
        }

        logger.LogInformation("Email notification worker stopped.");
    }

    internal async Task<bool> ProcessOneAsync(
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();

        var dbContext =
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var sender =
            scope.ServiceProvider.GetRequiredService<IEventNotificationSender>();

        var notification = await ClaimNextAsync(
            dbContext,
            cancellationToken);

        if (notification is null)
        {
            return false;
        }

        try
        {
            var payload =
                JsonSerializer.Deserialize<EventNotificationEmailPayload>(
                    notification.Payload);

            if (payload is null ||
                string.IsNullOrWhiteSpace(payload.Subject) ||
                string.IsNullOrWhiteSpace(payload.TextBody))
            {
                throw new JsonException(
                    "The email notification payload is invalid.");
            }

            await sender.SendAsync(
                notification.RecipientEmail,
                payload.Subject,
                payload.TextBody,
                cancellationToken);

            var sentAt = timeProvider.GetUtcNow();

            await dbContext.EmailNotifications
                .Where(item =>
                    item.Id == notification.Id &&
                    item.Status == EmailNotificationStatus.Processing)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            item => item.Status,
                            EmailNotificationStatus.Sent)
                        .SetProperty(
                            item => item.SentAtUtc,
                            (DateTimeOffset?)sentAt)
                        .SetProperty(
                            item => item.LockedUntilUtc,
                            (DateTimeOffset?)null),
                    cancellationToken);

            logger.LogInformation(
                "Email notification {NotificationId} was sent.",
                notification.Id);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            var now = timeProvider.GetUtcNow();

            var retryDelay = TimeSpan.FromMinutes(
                Math.Pow(2, notification.AttemptCount - 1));

            var nextAttempt = now.Add(retryDelay);

            var lastError = exception.Message.Length > 2000
                ? exception.Message[..2000]
                : exception.Message;

            await dbContext.EmailNotifications
                .Where(item =>
                    item.Id == notification.Id &&
                    item.Status == EmailNotificationStatus.Processing)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            item => item.Status,
                            EmailNotificationStatus.Failed)
                        .SetProperty(
                            item => item.LastError,
                            lastError)
                        .SetProperty(
                            item => item.NextAttemptAtUtc,
                            nextAttempt)
                        .SetProperty(
                            item => item.LockedUntilUtc,
                            (DateTimeOffset?)null),
                    cancellationToken);

            logger.LogWarning(
                exception,
                "Email notification {NotificationId} failed on attempt {AttemptCount}.",
                notification.Id,
                notification.AttemptCount);
        }

        return true;
    }

    private async Task<EmailNotification?> ClaimNextAsync(
        ApplicationDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var lockedUntil = now.Add(LockDuration);
        await dbContext.EmailNotifications
    .Where(item =>
        item.Status == EmailNotificationStatus.Processing &&
        item.AttemptCount >= MaximumAttempts &&
        item.LockedUntilUtc <= now)
    .ExecuteUpdateAsync(
        setters => setters
            .SetProperty(
                item => item.Status,
                EmailNotificationStatus.Failed)
            .SetProperty(
                item => item.LastError,
                "Maximum retry attempts reached.")
            .SetProperty(
                item => item.LockedUntilUtc,
                (DateTimeOffset?)null),
        cancellationToken);

        var notifications = await dbContext.EmailNotifications
.FromSqlInterpolated($"""
    ;WITH [NextNotification] AS
    (
        SELECT TOP (1) *
        FROM [EmailNotifications]
            WITH (UPDLOCK, READPAST, ROWLOCK)
        WHERE
        (
            (
                [Status] IN (
                    {(int)EmailNotificationStatus.Pending},
                    {(int)EmailNotificationStatus.Failed})
                AND [AttemptCount] < {MaximumAttempts}
                AND [NextAttemptAtUtc] <= {now}
            )
            OR
            (
                [Status] = {(int)EmailNotificationStatus.Processing}
                AND [LockedUntilUtc] <= {now}
            )
        )
        ORDER BY [NextAttemptAtUtc], [CreatedAtUtc], [Id]
    )
    UPDATE [NextNotification]
    SET
        [Status] = {(int)EmailNotificationStatus.Processing},
        [LockedUntilUtc] = {lockedUntil},
        [AttemptCount] = [AttemptCount] + 1
    OUTPUT INSERTED.*;
    """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return notifications.FirstOrDefault();
    }
}
