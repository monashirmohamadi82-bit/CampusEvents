using System.Security.Cryptography;
using CampusEvents.Application.Authentication;
using CampusEvents.Application.Authentication.DTOs;
using CampusEvents.Application.Users;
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

public sealed class UserProfileServiceTests
{
    [Fact]
    public async Task GetProfileAsync_ReturnsNonSensitiveProfileFields()
    {
        await using var database = await ProfileDatabase.CreateAsync();
        var user = await database.CreateUserAsync();

        using var scope = database.CreateScope();
        var profile = await scope.ServiceProvider
            .GetRequiredService<IUserProfileService>()
            .GetProfileAsync(user.Id, CancellationToken.None);

        Assert.NotNull(profile);
        Assert.Equal(user.Id, profile.Id);
        Assert.Equal("Ava", profile.FirstName);
        Assert.Equal("Student", profile.LastName);
        Assert.Equal(user.Email, profile.Email);
        Assert.Equal(UserRole.Student, profile.Role);
        var serialized = System.Text.Json.JsonSerializer.Serialize(profile);
        Assert.DoesNotContain("PasswordHash", serialized);
        Assert.DoesNotContain("RefreshToken", serialized);
        Assert.DoesNotContain("SecurityStamp", serialized);
    }

    [Fact]
    public async Task UpdateOwnProfileAsync_OnlyChangesEmailAfterIdentityTokenConfirmation()
    {
        await using var database = await ProfileDatabase.CreateAsync();
        var user = await database.CreateUserAsync();

        using (var scope = database.CreateScope())
        {
            var result = await scope.ServiceProvider
                .GetRequiredService<IUserProfileService>()
                .UpdateOwnProfileAsync(
                    user.Id,
                    new UpdateOwnProfileRequest
                    {
                        FirstName = "Leila",
                        LastName = "Changed",
                        Email = "leila@example.edu"
                    },
                    CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal("ava@example.edu", result.Profile.Email);
            Assert.Equal("Leila", result.Profile.FirstName);
            Assert.Equal("leila@example.edu", result.PendingEmail);
        }

        var unchangedUser = await database.FindUserAsync(user.Id);
        Assert.Equal("ava@example.edu", unchangedUser.Email);
        Assert.Equal("ava@example.edu", unchangedUser.UserName);
        var confirmation = Assert.Single(database.EmailSender.ConfirmationMessages);
        Assert.Equal("leila@example.edu", confirmation.Email);
        Assert.Equal("leila@example.edu", confirmation.NewEmail);

        using (var scope = database.CreateScope())
        {
            await scope.ServiceProvider
                .GetRequiredService<IAuthenticationService>()
                .ConfirmEmailChangeAsync(
                    user.Id,
                    confirmation.NewEmail!,
                    confirmation.ConfirmationToken,
                    CancellationToken.None);
        }

        var changedUser = await database.FindUserAsync(user.Id);
        Assert.Equal("leila@example.edu", changedUser.Email);
        Assert.Equal("leila@example.edu", changedUser.UserName);
        Assert.True(changedUser.EmailConfirmed);
        Assert.Equal(UserRole.Student, changedUser.Role);
    }

    [Fact]
    public async Task UpdateOwnProfileAsync_RejectsAnEmailAlreadyOwnedByAnotherUser()
    {
        await using var database = await ProfileDatabase.CreateAsync();
        var user = await database.CreateUserAsync();
        await database.CreateUserAsync("other@example.edu");

        using var scope = database.CreateScope();
        var exception = await Assert.ThrowsAsync<UserProfileException>(
            () => scope.ServiceProvider
                .GetRequiredService<IUserProfileService>()
                .UpdateOwnProfileAsync(
                    user.Id,
                    new UpdateOwnProfileRequest
                    {
                        FirstName = "Ava",
                        LastName = "Student",
                        Email = "other@example.edu"
                    },
                    CancellationToken.None));

        Assert.Equal(UserProfileFailure.EmailAlreadyInUse, exception.Failure);
        Assert.Empty(database.EmailSender.ConfirmationMessages);
        Assert.Equal("ava@example.edu", (await database.FindUserAsync(user.Id)).Email);
    }

    [Fact]
    public async Task ConfirmEmailChangeAsync_RejectsInvalidTokenWithoutChangingEmail()
    {
        await using var database = await ProfileDatabase.CreateAsync();
        var user = await database.CreateUserAsync();

        using var scope = database.CreateScope();
        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(
            () => scope.ServiceProvider
                .GetRequiredService<IAuthenticationService>()
                .ConfirmEmailChangeAsync(
                    user.Id,
                    "new@example.edu",
                    "invalid-token",
                    CancellationToken.None));

        Assert.NotNull(exception);
        Assert.Equal("ava@example.edu", (await database.FindUserAsync(user.Id)).Email);
    }

    [Fact]
    public async Task UpdateUserNamesAsync_ChangesOnlyNames()
    {
        await using var database = await ProfileDatabase.CreateAsync();
        var user = await database.CreateUserAsync();

        using var scope = database.CreateScope();
        var profile = await scope.ServiceProvider
            .GetRequiredService<IUserProfileService>()
            .UpdateUserNamesAsync(
                user.Id,
                new UpdateUserNamesRequest
                {
                    FirstName = "Admin edited",
                    LastName = "Name"
                },
                CancellationToken.None);

        Assert.NotNull(profile);
        Assert.Equal("Admin edited", profile.FirstName);
        var storedUser = await database.FindUserAsync(user.Id);
        Assert.Equal("ava@example.edu", storedUser.Email);
        Assert.Equal(UserRole.Student, storedUser.Role);
    }

    [Fact]
    public async Task StudentCanCompleteAcademicProfileAndCannotReuseStudentNumber()
    {
        await using var database = await ProfileDatabase.CreateAsync();
        var firstStudent = await database.CreateUserAsync();
        var secondStudent = await database.CreateUserAsync("other@example.edu");
        using var scope = database.CreateScope();
        var profileService = scope.ServiceProvider
            .GetRequiredService<IUserProfileService>();

        var firstProfile = await profileService.UpdateOwnProfileAsync(
            firstStudent.Id,
            AcademicProfileRequest("123456"),
            CancellationToken.None);

        Assert.NotNull(firstProfile);
        Assert.Equal("123456", firstProfile.Profile.StudentNumber);
        Assert.Equal("Computer Science", firstProfile.Profile.FieldOfStudy);
        Assert.Equal(StudyLevel.Bachelor, firstProfile.Profile.StudyLevel);

        var exception = await Assert.ThrowsAsync<UserProfileException>(
            () => profileService.UpdateOwnProfileAsync(
                secondStudent.Id,
                AcademicProfileRequest("123456"),
                CancellationToken.None));

        Assert.Equal(
            UserProfileFailure.StudentNumberAlreadyInUse,
            exception.Failure);
        Assert.Null((await database.FindUserAsync(secondStudent.Id)).StudentNumber);
    }

    [Fact]
    public async Task AdminCanManageStudentAcademicProfileWithoutChangingRole()
    {
        await using var database = await ProfileDatabase.CreateAsync();
        var student = await database.CreateUserAsync();

        using var scope = database.CreateScope();
        var profileService = scope.ServiceProvider
            .GetRequiredService<IUserProfileService>();
        var profile = await profileService.UpdateUserNamesAsync(
                student.Id,
                new UpdateUserNamesRequest
                {
                    FirstName = "Ava",
                    LastName = "Updated",
                    StudentNumber = "123456",
                    FieldOfStudy = "Computer Science",
                    StudyLevel = StudyLevel.Master,
                    Specialization = "AI"
                },
                CancellationToken.None);

        Assert.NotNull(profile);
        Assert.Equal(UserRole.Student, profile.Role);
        Assert.Equal("123456", profile.StudentNumber);
        Assert.Equal(StudyLevel.Master, profile.StudyLevel);
        var updatedStudent = await database.FindUserAsync(student.Id);
        Assert.Equal(UserRole.Student, updatedStudent.Role);
        Assert.Equal("AI", updatedStudent.Specialization);
    }

    private static UpdateOwnProfileRequest AcademicProfileRequest(
        string studentNumber) =>
        new()
        {
            FirstName = "Ava",
            LastName = "Student",
            StudentNumber = studentNumber,
            FieldOfStudy = "Computer Science",
            StudyLevel = StudyLevel.Bachelor
        };

    private sealed class ProfileDatabase : IAsyncDisposable
    {
        private readonly ServiceProvider serviceProvider;

        private ProfileDatabase(
            ServiceProvider serviceProvider,
            RecordingEmailSender emailSender)
        {
            this.serviceProvider = serviceProvider;
            EmailSender = emailSender;
        }

        public RecordingEmailSender EmailSender { get; }

        public static async Task<ProfileDatabase> CreateAsync()
        {
            var databaseName = $"CampusEventsUserProfile_{Guid.NewGuid():N}";
            var connectionString =
                $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};" +
                "Integrated Security=True;TrustServerCertificate=True;" +
                "MultipleActiveResultSets=True";
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Authentication:Jwt:SigningKey"] =
                        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                })
                .Build();
            var emailSender = new RecordingEmailSender();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddInfrastructure(connectionString, configuration);
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(emailSender);

            var provider = services.BuildServiceProvider();
            var database = new ProfileDatabase(provider, emailSender);
            using var scope = database.CreateScope();
            await scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>()
                .Database
                .MigrateAsync();
            return database;
        }

        public AsyncServiceScope CreateScope() =>
            serviceProvider.CreateAsyncScope();

        public async Task<ApplicationUser> CreateUserAsync(
            string email = "ava@example.edu")
        {
            using var scope = CreateScope();
            var userManager =
                scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser
            {
                FirstName = "Ava",
                LastName = "Student",
                Email = email,
                UserName = email,
                EmailConfirmed = true,
                Role = UserRole.Student
            };
            var result = await userManager.CreateAsync(user, "Correct-Horse1!");
            Assert.True(result.Succeeded);
            return user;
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
        public List<EmailConfirmationMessage> ConfirmationMessages { get; } = [];

        public Task SendEmailConfirmationAsync(
            EmailConfirmationMessage message,
            CancellationToken cancellationToken)
        {
            ConfirmationMessages.Add(message);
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
            CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

}
