
using System.Text.Json;
using CampusEvents.Application.Events;
using CampusEvents.Infrastructure;
using CampusEvents.Infrastructure.Email;
using CampusEvents.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

public sealed class EmailNotificationWorkerTests
{
    [Fact]
    public async Task ProcessOneAsync_WhenSendingSucceeds_MarksNotificationAsSent()
    {
        await using var database = await TestDatabase.CreateAsync();

        var sender = new RecordingNotificationSender();

        database.Services.AddScoped<IEventNotificationSender>(
            _ => sender);

        using var provider = database.Services.BuildServiceProvider();

        var notification = new EmailNotification
        {
            Type = EmailNotificationType.RegistrationConfirmed,
            RecipientEmail = "student@example.com",
            Payload = JsonSerializer.Serialize(
                new EventNotificationEmailPayload(
                    "Registration confirmed",
                    "Your registration was successful.")),
            DeduplicationKey = Guid.NewGuid().ToString(),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            NextAttemptAtUtc = DateTimeOffset.UtcNow
        };

        await using (var scope = provider.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            dbContext.EmailNotifications.Add(notification);
            await dbContext.SaveChangesAsync();
        }

        var worker = new EmailNotificationWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<TimeProvider>(),
            NullLogger<EmailNotificationWorker>.Instance);

        var processed = await worker.ProcessOneAsync(
            CancellationToken.None);

        Assert.True(processed);
        Assert.Equal(1, sender.SendCount);
        Assert.Equal("student@example.com", sender.LastRecipient);

        await using var verificationScope = provider.CreateAsyncScope();

        var verificationContext = verificationScope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var savedNotification = await verificationContext.EmailNotifications
            .AsNoTracking()
            .SingleAsync(item => item.Id == notification.Id);

        Assert.Equal(EmailNotificationStatus.Sent, savedNotification.Status);
        Assert.Equal(1, savedNotification.AttemptCount);
        Assert.NotNull(savedNotification.SentAtUtc);
        Assert.Null(savedNotification.LockedUntilUtc);
    }

    [Fact]
    public async Task ProcessOneAsync_WhenSendingFails_MarksNotificationAsFailed()
    {
        await using var database = await TestDatabase.CreateAsync();

        var sender = new RecordingNotificationSender
        {
            ShouldFail = true
        };

        database.Services.AddScoped<IEventNotificationSender>(
            _ => sender);

        using var provider = database.Services.BuildServiceProvider();

        var notification = new EmailNotification
        {
            Type = EmailNotificationType.RegistrationConfirmed,
            RecipientEmail = "student@example.com",
            Payload = JsonSerializer.Serialize(
                new EventNotificationEmailPayload(
                    "Registration confirmed",
                    "Your registration was successful.")),
            DeduplicationKey = Guid.NewGuid().ToString(),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            NextAttemptAtUtc = DateTimeOffset.UtcNow
        };

        await using (var scope = provider.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            dbContext.EmailNotifications.Add(notification);
            await dbContext.SaveChangesAsync();
        }

        var worker = new EmailNotificationWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<TimeProvider>(),
            NullLogger<EmailNotificationWorker>.Instance);

        var processed = await worker.ProcessOneAsync(
            CancellationToken.None);

        Assert.True(processed);
        Assert.Equal(1, sender.SendCount);

        await using var verificationScope = provider.CreateAsyncScope();

        var verificationContext = verificationScope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var savedNotification = await verificationContext.EmailNotifications
            .AsNoTracking()
            .SingleAsync(item => item.Id == notification.Id);

        Assert.Equal(EmailNotificationStatus.Failed, savedNotification.Status);
        Assert.Equal(1, savedNotification.AttemptCount);
        Assert.Equal("Test email failure", savedNotification.LastError);
        Assert.Null(savedNotification.LockedUntilUtc);

        Assert.Equal(
            DateTimeOffset.UtcNow.AddMinutes(1),
            savedNotification.NextAttemptAtUtc,
            TimeSpan.FromSeconds(10));
    }
    [Fact]
    public async Task ProcessOneAsync_WhenRetryTimeArrives_RetriesAndMarksNotificationAsSent()
    {
        await using var database = await TestDatabase.CreateAsync();

        var timeProvider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));

        var sender = new RecordingNotificationSender
        {
            ShouldFail = true
        };

        database.Services.AddSingleton<TimeProvider>(timeProvider);

        database.Services.AddScoped<IEventNotificationSender>(
            _ => sender);

        using var provider = database.Services.BuildServiceProvider();

        var now = timeProvider.GetUtcNow();

        var notification = new EmailNotification
        {
            Type = EmailNotificationType.RegistrationConfirmed,
            RecipientEmail = "student@example.com",
            Payload = JsonSerializer.Serialize(
                new EventNotificationEmailPayload(
                    "Registration confirmed",
                    "Your registration was successful.")),
            DeduplicationKey = Guid.NewGuid().ToString(),
            CreatedAtUtc = now,
            NextAttemptAtUtc = now
        };

        await using (var scope = provider.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            dbContext.EmailNotifications.Add(notification);
            await dbContext.SaveChangesAsync();
        }

        var worker = new EmailNotificationWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            timeProvider,
            NullLogger<EmailNotificationWorker>.Instance);

        // تلاش اول: ارسال ناموفق
        var firstResult = await worker.ProcessOneAsync(
            CancellationToken.None);

        Assert.True(firstResult);
        Assert.Equal(1, sender.SendCount);

        // گذشت یک دقیقه و رسیدن زمان تلاش مجدد
        timeProvider.Advance(TimeSpan.FromMinutes(1));

        sender.ShouldFail = false;

        // تلاش دوم: ارسال موفق
        var secondResult = await worker.ProcessOneAsync(
            CancellationToken.None);

        Assert.True(secondResult);
        Assert.Equal(2, sender.SendCount);

        await using var verificationScope = provider.CreateAsyncScope();

        var verificationContext = verificationScope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var savedNotification = await verificationContext.EmailNotifications
            .AsNoTracking()
            .SingleAsync(item => item.Id == notification.Id);

        Assert.Equal(EmailNotificationStatus.Sent, savedNotification.Status);
        Assert.Equal(2, savedNotification.AttemptCount);
        Assert.Equal(timeProvider.GetUtcNow(), savedNotification.SentAtUtc);
        Assert.Null(savedNotification.LockedUntilUtc);
    }
    private sealed class RecordingNotificationSender
        : IEventNotificationSender
    {
        public int SendCount { get; private set; }
        public string? LastRecipient { get; private set; }
        public bool ShouldFail { get; set; }

        public Task SendAsync(
            string recipientEmail,
            string subject,
            string textBody,
            CancellationToken cancellationToken)
        {
            SendCount++;
            LastRecipient = recipientEmail;

            if (ShouldFail)
            {
                throw new InvalidOperationException("Test email failure");
            }

            return Task.CompletedTask;
        }
    }
    private sealed class MutableTimeProvider(DateTimeOffset utcNow)
        : TimeProvider
    {
        private DateTimeOffset utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => utcNow;

        public void Advance(TimeSpan amount)
        {
            utcNow = utcNow.Add(amount);
        }
    }
    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly string connectionString;

        private TestDatabase(
            ServiceCollection services,
            string connectionString)
        {
            Services = services;
            this.connectionString = connectionString;
        }

        public ServiceCollection Services { get; }

        public static async Task<TestDatabase> CreateAsync()
        {
            var databaseName =
                $"CampusEventsOutbox_{Guid.NewGuid():N}";

            var connectionString =
                $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};" +
                "Integrated Security=True;TrustServerCertificate=True;" +
                "MultipleActiveResultSets=True";

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Authentication:Jwt:SigningKey"] =
                        "CampusEvents-Test-Signing-Key-At-Least-32-Bytes",
                    ["Authentication:Jwt:Issuer"] =
                        "CampusEvents.Tests",
                    ["Authentication:Jwt:Audience"] =
                        "CampusEvents.Tests",
                    ["Authentication:Jwt:AccessTokenLifetimeMinutes"] =
                        "15",
                    ["Authentication:Jwt:RefreshTokenLifetimeDays"] =
                        "30"
                })
                .Build();

            var services = new ServiceCollection();

            services.AddLogging();

            services.AddInfrastructure(
                connectionString,
                configuration);

            var database = new TestDatabase(
                services,
                connectionString);

            await using var provider = services.BuildServiceProvider();

            await using var scope = provider.CreateAsyncScope();

            var dbContext = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            await dbContext.Database.MigrateAsync();

            return database;
        }

        public async ValueTask DisposeAsync()
        {
            await using var provider = Services.BuildServiceProvider();

            await using var scope = provider.CreateAsyncScope();

            var dbContext = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            await dbContext.Database.EnsureDeletedAsync();
        }
    }
}
