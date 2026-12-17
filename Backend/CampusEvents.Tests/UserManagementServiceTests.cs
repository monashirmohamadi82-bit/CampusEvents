using System.IdentityModel.Tokens.Jwt;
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

public sealed class UserManagementServiceTests
{
    [Fact]
    public async Task GetUsersAsync_ReturnsOnlyNonSensitiveAccountFields()
    {
        await using var database = await UserManagementDatabase.CreateAsync();
        await database.CreateUserAsync(UserRole.Student);
        await database.CreateUserAsync(UserRole.Organizer);

        using var scope = database.CreateScope();
        var users = await scope.ServiceProvider
            .GetRequiredService<IUserManagementService>()
            .GetUsersAsync(CancellationToken.None);
        var serialized = System.Text.Json.JsonSerializer.Serialize(users);

        Assert.Equal(2, users.Count);
        Assert.All(users, user => Assert.False(string.IsNullOrWhiteSpace(user.Email)));
        Assert.DoesNotContain("PasswordHash", serialized);
        Assert.DoesNotContain("SecurityStamp", serialized);
        Assert.DoesNotContain("Token", serialized, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetUserByIdAsync_ReturnsNonSensitiveUserDetails()
    {
        await using var database = await UserManagementDatabase.CreateAsync();
        var user = await database.CreateUserAsync(
            UserRole.Student,
            "detail@example.edu",
            "Leila",
            "Student");

        using var scope = database.CreateScope();
        var details = await scope.ServiceProvider
            .GetRequiredService<IUserManagementService>()
            .GetUserByIdAsync(user.Id, CancellationToken.None);

        Assert.NotNull(details);
        Assert.Equal(user.Id, details.Id);
        Assert.Equal("Leila", details.FirstName);
        Assert.Equal("Student", details.LastName);
        Assert.True(details.EmailConfirmed);
        var serialized = System.Text.Json.JsonSerializer.Serialize(details);
        Assert.DoesNotContain("PasswordHash", serialized);
        Assert.DoesNotContain("SecurityStamp", serialized);
    }

    [Fact]
    public async Task CreateOrganizerAsync_CreatesUnconfirmedOrganizerAndSendsConfirmation()
    {
        await using var database = await UserManagementDatabase.CreateAsync();
        using var scope = database.CreateScope();

        var created = await scope.ServiceProvider
            .GetRequiredService<IUserManagementService>()
            .CreateOrganizerAsync(
                new CreateOrganizerRequest
                {
                    FirstName = "Mina",
                    LastName = "Organizer",
                    Email = "mina.organizer@example.edu",
                    InitialPassword = "Correct-Horse1!"
                },
                CancellationToken.None);

        Assert.Equal(UserRole.Organizer, created.Role);
        var user = await database.FindUserAsync(created.Id);
        Assert.False(user.EmailConfirmed);
        var confirmation = Assert.Single(database.EmailSender.ConfirmationMessages);
        Assert.Equal(user.Id, confirmation.UserId);
        Assert.Equal(user.FirstName, confirmation.FirstName);
    }

    [Fact]
    public async Task ChangeUserRoleAsync_ChangesRoleAndRefreshIssuesTokenWithNewRole()
    {
        await using var database = await UserManagementDatabase.CreateAsync();
        var user = await database.CreateUserAsync(UserRole.Student);
        AuthenticationSessionDto session;
        using (var scope = database.CreateScope())
        {
            session = await scope.ServiceProvider
                .GetRequiredService<IAuthenticationService>()
                .LoginAsync(
                    new LoginRequest(user.StudentNumber!, "Correct-Horse1!"),
                    CancellationToken.None);
        }

        using (var scope = database.CreateScope())
        {
            await scope.ServiceProvider
                .GetRequiredService<IUserManagementService>()
                .ChangeUserRoleAsync(
                    user.Id,
                    new ChangeUserRoleRequest { Role = UserRole.Organizer },
                    CancellationToken.None);
        }

        using (var scope = database.CreateScope())
        {
            var refreshedSession = await scope.ServiceProvider
                .GetRequiredService<IAuthenticationService>()
                .RefreshAsync(session.RefreshToken, CancellationToken.None);
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(
                refreshedSession.AccessToken);
            Assert.Equal(
                UserRole.Organizer.ToString(),
                jwt.Claims.Single(claim => claim.Type == "role").Value);
        }
    }

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData((UserRole)99)]
    public async Task ChangeUserRoleAsync_RejectsAdminAndUndefinedRoles(UserRole role)
    {
        await using var database = await UserManagementDatabase.CreateAsync();
        var user = await database.CreateUserAsync(UserRole.Student);

        using var scope = database.CreateScope();
        var exception = await Assert.ThrowsAsync<UserManagementException>(
            () => scope.ServiceProvider
                .GetRequiredService<IUserManagementService>()
                .ChangeUserRoleAsync(
                    user.Id,
                    new ChangeUserRoleRequest { Role = role },
                    CancellationToken.None));

        Assert.Equal(UserManagementFailure.InvalidRole, exception.Failure);
        Assert.Equal(UserRole.Student, (await database.FindUserAsync(user.Id)).Role);
    }

    [Fact]
    public async Task ChangeUserRoleAsync_PreventsDemotingTheLastAdmin()
    {
        await using var database = await UserManagementDatabase.CreateAsync();
        var admin = await database.CreateUserAsync(UserRole.Admin);

        using var scope = database.CreateScope();
        var exception = await Assert.ThrowsAsync<UserManagementException>(
            () => scope.ServiceProvider
                .GetRequiredService<IUserManagementService>()
                .ChangeUserRoleAsync(
                    admin.Id,
                    new ChangeUserRoleRequest { Role = UserRole.Organizer },
                    CancellationToken.None));

        Assert.Equal(UserManagementFailure.LastAdmin, exception.Failure);
        Assert.Equal(UserRole.Admin, (await database.FindUserAsync(admin.Id)).Role);
    }

    [Fact]
    public async Task ChangeUserRoleAsync_AllowsDemotingAnAdminWhenAnotherAdminExists()
    {
        await using var database = await UserManagementDatabase.CreateAsync();
        var firstAdmin = await database.CreateUserAsync(UserRole.Admin);
        await database.CreateUserAsync(UserRole.Admin);

        using var scope = database.CreateScope();
        var updated = await scope.ServiceProvider
            .GetRequiredService<IUserManagementService>()
            .ChangeUserRoleAsync(
                firstAdmin.Id,
                new ChangeUserRoleRequest
                {
                    Role = UserRole.Student,
                    StudentNumber = "123456",
                    FieldOfStudy = "Computer Science",
                    StudyLevel = StudyLevel.Bachelor
                },
                CancellationToken.None);

        Assert.Equal(UserRole.Student, updated.Role);
        Assert.Equal(1, await database.CountAdminsAsync());
    }

    [Fact]
    public async Task ChangeUserRoleAsync_ConcurrentChangesCannotDemoteEveryAdmin()
    {
        await using var database = await UserManagementDatabase.CreateAsync();
        var firstAdmin = await database.CreateUserAsync(UserRole.Admin);
        var secondAdmin = await database.CreateUserAsync(UserRole.Admin);

        var results = await Task.WhenAll(
            database.TryChangeRoleAsync(
                firstAdmin.Id,
                UserRole.Student,
                studentNumber: "123456"),
            database.TryChangeRoleAsync(secondAdmin.Id, UserRole.Organizer));

        Assert.Single(results, result => result is null);
        var failure = Assert.Single(results, result => result is not null);
        Assert.Equal(UserManagementFailure.LastAdmin, failure!.Failure);
        Assert.Equal(1, await database.CountAdminsAsync());
    }

    private sealed class UserManagementDatabase : IAsyncDisposable
    {
        private readonly ServiceProvider serviceProvider;

        private UserManagementDatabase(
            ServiceProvider serviceProvider,
            RecordingEmailSender emailSender)
        {
            this.serviceProvider = serviceProvider;
            EmailSender = emailSender;
        }

        public RecordingEmailSender EmailSender { get; }

        public static async Task<UserManagementDatabase> CreateAsync()
        {
            var databaseName = $"CampusEventsUserManagement_{Guid.NewGuid():N}";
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
            var database = new UserManagementDatabase(provider, emailSender);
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
            UserRole role,
            string? email = null,
            string firstName = "Campus",
            string lastName = "User")
        {
            using var scope = CreateScope();
            var userManager =
                scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var normalizedEmail = email ?? $"{Guid.NewGuid():N}@example.edu";
            var user = new ApplicationUser
            {
                FirstName = firstName,
                LastName = lastName,
                Email = normalizedEmail,
                UserName = normalizedEmail,
                EmailConfirmed = true,
                Role = role,
                StudentNumber = role == UserRole.Student ? $"S{Guid.NewGuid():N}" : null,
                FieldOfStudy = role == UserRole.Student ? "Computer Science" : null,
                StudyLevel = role == UserRole.Student ? StudyLevel.Bachelor : null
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

        public async Task<int> CountAdminsAsync()
        {
            using var scope = CreateScope();
            return await scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>()
                .Users
                .CountAsync(user => user.Role == UserRole.Admin);
        }

        public async Task<UserManagementException?> TryChangeRoleAsync(
            string userId,
            UserRole role,
            string? studentNumber = null)
        {
            using var scope = CreateScope();
            try
            {
                await scope.ServiceProvider
                    .GetRequiredService<IUserManagementService>()
                    .ChangeUserRoleAsync(
                        userId,
                        new ChangeUserRoleRequest
                        {
                            Role = role,
                            StudentNumber = studentNumber,
                            FieldOfStudy = studentNumber is null
                                ? null
                                : "Computer Science",
                            StudyLevel = studentNumber is null
                                ? null
                                : StudyLevel.Bachelor
                        },
                        CancellationToken.None);
                return null;
            }
            catch (UserManagementException exception)
            {
                return exception;
            }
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
