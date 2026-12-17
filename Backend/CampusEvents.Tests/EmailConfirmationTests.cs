using System.Collections.Concurrent;
using System.Security.Cryptography;
using CampusEvents.Application.Authentication;
using CampusEvents.Application.Authentication.DTOs;
using CampusEvents.Application.Users.DTOs;
using CampusEvents.Domain.Enums;
using CampusEvents.Infrastructure;
using CampusEvents.Infrastructure.Identity;
using CampusEvents.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusEvents.Tests;

public sealed class EmailConfirmationTests
{
    [Fact]
    public async Task Registration_DoesNotSendWelcomeEmailBeforeConfirmation()
    {
        await using var database = await ConfirmationDatabase.CreateAsync();
        using var scope = database.CreateScope();
        var authenticationService =
            scope.ServiceProvider.GetRequiredService<IAuthenticationService>();

        await authenticationService.RegisterStudentAsync(
            new RegisterStudentRequest
            {
                FirstName = "Ava",
                LastName = "Student",
                Email = "ava@example.edu",
                Password = "Correct-Horse1!",
                StudentNumber = "123456",
                FieldOfStudy = "Computer Science",
                StudyLevel = StudyLevel.Bachelor
            },
            CancellationToken.None);

        Assert.Single(database.EmailSender.ConfirmationMessages);
        Assert.Empty(database.EmailSender.WelcomeMessages);
    }

    [Fact]
    public async Task ConfirmEmailAsync_SendsWelcomeEmailAfterSuccessfulConfirmation()
    {
        await using var database = await ConfirmationDatabase.CreateAsync();
        var account = await database.CreateUnconfirmedUserAsync();

        await database.ConfirmAsync(account.UserId, account.Token);

        var welcome = Assert.Single(database.EmailSender.WelcomeMessages);
        Assert.Equal("ava@example.edu", welcome.Email);
        Assert.Equal("Ava", welcome.FirstName);
        Assert.Equal("Student", welcome.LastName);

        var user = await database.FindUserAsync(account.UserId);
        Assert.True(user.EmailConfirmed);
        Assert.NotNull(user.WelcomeEmailAttemptedAtUtc);
    }

    [Fact]
    public async Task ConfirmEmailAsync_DoesNotSendWelcomeEmailForInvalidToken()
    {
        await using var database = await ConfirmationDatabase.CreateAsync();
        var account = await database.CreateUnconfirmedUserAsync();

        await Assert.ThrowsAsync<EmailConfirmationException>(
            () => database.ConfirmAsync(account.UserId, "invalid-token"));

        Assert.Empty(database.EmailSender.WelcomeMessages);
        var user = await database.FindUserAsync(account.UserId);
        Assert.False(user.EmailConfirmed);
    }

    [Fact]
    public async Task ConfirmEmailAsync_DoesNotSendWelcomeEmailAgainForRepeatedRequest()
    {
        await using var database = await ConfirmationDatabase.CreateAsync();
        var account = await database.CreateUnconfirmedUserAsync();

        await database.ConfirmAsync(account.UserId, account.Token);
        await Assert.ThrowsAsync<EmailConfirmationException>(
            () => database.ConfirmAsync(account.UserId, account.Token));

        Assert.Single(database.EmailSender.WelcomeMessages);
    }

    [Fact]
    public async Task ConfirmEmailAsync_ConcurrentRequestsSendWelcomeEmailOnlyOnce()
    {
        await using var database = await ConfirmationDatabase.CreateAsync();
        var account = await database.CreateUnconfirmedUserAsync();

        var results = await Task.WhenAll(
            database.TryConfirmAsync(account.UserId, account.Token),
            database.TryConfirmAsync(account.UserId, account.Token));

        Assert.Single(results, result => result is null);
        Assert.Single(results, result => result is EmailConfirmationException);
        Assert.Single(database.EmailSender.WelcomeMessages);
    }

    [Fact]
    public async Task ConfirmEmailAsync_LeavesAccountConfirmedWhenWelcomeDeliveryFails()
    {
        await using var database = await ConfirmationDatabase.CreateAsync();
        var account = await database.CreateUnconfirmedUserAsync();
        database.EmailSender.FailWelcomeDelivery = true;

        await database.ConfirmAsync(account.UserId, account.Token);

        var user = await database.FindUserAsync(account.UserId);
        Assert.True(user.EmailConfirmed);
        Assert.NotNull(user.WelcomeEmailAttemptedAtUtc);
        Assert.Single(database.EmailSender.WelcomeMessages);
    }

    private sealed class ConfirmationDatabase : IAsyncDisposable
    {
        private readonly ServiceProvider serviceProvider;

        private ConfirmationDatabase(
            ServiceProvider serviceProvider,
            RecordingEmailSender emailSender)
        {
            this.serviceProvider = serviceProvider;
            EmailSender = emailSender;
        }

        public RecordingEmailSender EmailSender { get; }

        public static async Task<ConfirmationDatabase> CreateAsync()
        {
            var databaseName = $"CampusEventsEmailConfirmation_{Guid.NewGuid():N}";
            var connectionString =
                $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};" +
                "Integrated Security=True;TrustServerCertificate=True;" +
                "MultipleActiveResultSets=True";
            var emailSender = new RecordingEmailSender();
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Authentication:Jwt:SigningKey"] =
                        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                })
                .Build();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddInfrastructure(connectionString, configuration);
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(emailSender);

            var provider = services.BuildServiceProvider();
            var database = new ConfirmationDatabase(provider, emailSender);
            using var scope = database.CreateScope();
            await scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>()
                .Database
                .MigrateAsync();

            return database;
        }

        public AsyncServiceScope CreateScope() =>
            serviceProvider.CreateAsyncScope();

        public async Task<(string UserId, string Token)> CreateUnconfirmedUserAsync()
        {
            using var scope = CreateScope();
            var userManager =
                scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser
            {
                FirstName = "Ava",
                LastName = "Student",
                Email = "ava@example.edu",
                UserName = "ava@example.edu",
                Role = UserRole.Student
            };
            var createResult = await userManager.CreateAsync(user, "Correct-Horse1!");
            Assert.True(createResult.Succeeded);

            var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
            return (user.Id, token);
        }

        public async Task ConfirmAsync(string userId, string token)
        {
            using var scope = CreateScope();
            await scope.ServiceProvider
                .GetRequiredService<IAuthenticationService>()
                .ConfirmEmailAsync(userId, token, CancellationToken.None);
        }

        public async Task<Exception?> TryConfirmAsync(string userId, string token)
        {
            try
            {
                await ConfirmAsync(userId, token);
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        public async Task<ApplicationUser> FindUserAsync(string userId)
        {
            using var scope = CreateScope();
            return await scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>()
                .Users
                .SingleAsync(user => user.Id == userId);
        }

        public async ValueTask DisposeAsync()
        {
            using (var scope = CreateScope())
            {
                await scope.ServiceProvider
                    .GetRequiredService<ApplicationDbContext>()
                    .Database
                    .EnsureDeletedAsync();
            }

            await serviceProvider.DisposeAsync();
        }
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public ConcurrentQueue<EmailConfirmationMessage> ConfirmationMessages { get; } = new();

        public ConcurrentQueue<WelcomeEmailMessage> WelcomeMessages { get; } = new();

        public bool FailWelcomeDelivery { get; set; }

        public Task SendEmailConfirmationAsync(
            EmailConfirmationMessage message,
            CancellationToken cancellationToken)
        {
            ConfirmationMessages.Enqueue(message);
            return Task.CompletedTask;
        }

        public Task SendAccountReactivationAsync(
            AccountReactivationMessage message,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task SendPasswordResetCodeAsync(
            PasswordResetCodeMessage message,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task SendWelcomeEmailAsync(
            WelcomeEmailMessage message,
            CancellationToken cancellationToken)
        {
            WelcomeMessages.Enqueue(message);
            if (FailWelcomeDelivery)
            {
                throw new EmailDeliveryException();
            }

            return Task.CompletedTask;
        }
    }
}
