using System.Security.Cryptography;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using CampusEvents.Application.Authentication;
using CampusEvents.Application.Authentication.DTOs;
using CampusEvents.Application.Users;
using CampusEvents.Application.Users.DTOs;
using CampusEvents.Domain.Entities;
using CampusEvents.Domain.Enums;
using CampusEvents.Infrastructure.Authentication;
using CampusEvents.Infrastructure.Identity;
using CampusEvents.Infrastructure.Persistence;
using CampusEvents.Infrastructure.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusEvents.Tests;

public sealed class AccountStatusIntegrationTests
{
    [Theory]
    [InlineData(AccountStatus.Active, null)]
    [InlineData(AccountStatus.Inactive, AccountDeactivationReason.Self)]
    [InlineData(AccountStatus.Inactive, AccountDeactivationReason.Admin)]
    public async Task RegisterStudentAsync_RejectsStudentNumberAlreadyUsed(
        AccountStatus status,
        AccountDeactivationReason? reason)
    {
        await using var database = await TestDatabase.CreateAsync();
        await database.CreateUserAsync(
            UserRole.Student,
            status,
            reason,
            "123456");

        await Assert.ThrowsAsync<StudentRegistrationException>(
            () => database.AuthenticationService.RegisterStudentAsync(
                new RegisterStudentRequest
                {
                    FirstName = "Nima",
                    LastName = "Student",
                    Email = "new-student@example.edu",
                    Password = "Strong-Password1!",
                    StudentNumber = "123456",
                    FieldOfStudy = "Computer Science",
                    StudyLevel = StudyLevel.Bachelor
                },
                CancellationToken.None));

        Assert.Equal(1, await database.DbContext.Users.CountAsync());
    }

    [Fact]
    public async Task SelfDeactivationInvalidatesJwtSessionsAndPreservesRegistrationHistory()
    {
        await using var database = await TestDatabase.CreateAsync();
        var student = await database.CreateUserAsync(
            UserRole.Student,
            AccountStatus.Active,
            null,
            "123456");
        var organizer = await database.CreateUserAsync(
            UserRole.Organizer,
            AccountStatus.Active,
            null);
        var eventEntity = new Event
        {
            Title = "Campus event",
            Description = "Student event",
            Category = EventCategory.Seminar,
            StartsAt = DateTimeOffset.UtcNow.AddDays(1),
            EndsAt = DateTimeOffset.UtcNow.AddDays(1).AddHours(1),
            Location = "Campus",
            Capacity = 20,
            CreatedByUserId = organizer.Id,
            OrganizerId = organizer.Id,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        database.DbContext.Events.Add(eventEntity);
        var registration = new Registration
        {
            EventId = eventEntity.Id,
            UserId = student.Id,
            Status = RegistrationStatus.Confirmed,
            RegisteredAt = DateTimeOffset.UtcNow
        };
        database.DbContext.Registrations.Add(registration);
        await database.DbContext.SaveChangesAsync();

        var session = await database.AuthenticationService.LoginAsync(
            new LoginRequest(student.StudentNumber!, "Strong-Password1!"),
            CancellationToken.None);
        var previousSecurityStamp = student.SecurityStamp;

        await database.AccountStatusService.DeactivateOwnStudentAccountAsync(
            student.Id,
            CancellationToken.None);

        var updatedStudent = await database.UserManager.FindByIdAsync(student.Id);
        Assert.Equal(AccountStatus.Inactive, updatedStudent!.AccountStatus);
        Assert.Equal(AccountDeactivationReason.Self, updatedStudent.DeactivationReason);
        Assert.NotEqual(previousSecurityStamp, updatedStudent.SecurityStamp);
        Assert.Empty(await database.DbContext.UserTokens
            .Where(token => token.UserId == student.Id)
            .ToListAsync());
        Assert.Equal(registration.Id, (await database.DbContext.Registrations
            .SingleAsync()).Id);

        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => database.AuthenticationService.LoginAsync(
                new LoginRequest(student.StudentNumber!, "Strong-Password1!"),
                CancellationToken.None));
        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => database.AuthenticationService.RefreshAsync(
                session.RefreshToken,
                CancellationToken.None));
    }

    [Fact]
    public async Task SelfDeactivatedStudentCanReactivateOnlyWithEmailToken()
    {
        await using var database = await TestDatabase.CreateAsync();
        var student = await database.CreateUserAsync(
            UserRole.Student,
            AccountStatus.Inactive,
            AccountDeactivationReason.Self,
            "123456");

        await database.AuthenticationService.RequestAccountReactivationAsync(
            new RequestAccountReactivationRequest
            {
                Email = student.Email!
            },
            CancellationToken.None);
        var message = Assert.Single(database.EmailSender.ReactivationMessages);

        await database.AuthenticationService.ReactivateAccountAsync(
            message.UserId,
            message.Token,
            CancellationToken.None);

        var reactivatedStudent = await database.UserManager.FindByIdAsync(student.Id);
        Assert.Equal(AccountStatus.Active, reactivatedStudent!.AccountStatus);
        Assert.Null(reactivatedStudent.DeactivationReason);
        await Assert.ThrowsAsync<InvalidAccountReactivationException>(
            () => database.AuthenticationService.ReactivateAccountAsync(
                message.UserId,
                message.Token,
                CancellationToken.None));
    }

    [Fact]
    public async Task StudentCanLoginWithStudentNumberButNotEmail()
    {
        await using var database = await TestDatabase.CreateAsync();
        var student = await database.CreateUserAsync(
            UserRole.Student,
            AccountStatus.Active,
            null,
            "123456");

        var session = await database.AuthenticationService.LoginAsync(
            new LoginRequest(student.StudentNumber!, "Strong-Password1!"),
            CancellationToken.None);

        Assert.Equal(student.Id, session.User.Id);
        Assert.Equal(UserRole.Student, session.User.Role);
        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => database.AuthenticationService.LoginAsync(
                new LoginRequest(student.Email!, "Strong-Password1!"),
                CancellationToken.None));
    }

    [Theory]
    [InlineData(UserRole.Organizer)]
    [InlineData(UserRole.Admin)]
    public async Task OrganizerAndAdminCanLoginWithEmailButNotStudentNumber(UserRole role)
    {
        await using var database = await TestDatabase.CreateAsync();
        var account = await database.CreateUserAsync(role, AccountStatus.Active, null);
        var student = await database.CreateUserAsync(
            UserRole.Student,
            AccountStatus.Active,
            null,
            "123456",
            "Different-Password2!");

        var session = await database.AuthenticationService.LoginAsync(
            new LoginRequest(account.Email!, "Strong-Password1!"),
            CancellationToken.None);

        Assert.Equal(account.Id, session.User.Id);
        Assert.Equal(role, session.User.Role);
        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => database.AuthenticationService.LoginAsync(
                new LoginRequest(student.StudentNumber!, "Strong-Password1!"),
                CancellationToken.None));
    }

    [Fact]
    public async Task StudentCannotReactivateAccountDeactivatedByAdmin()
    {
        await using var database = await TestDatabase.CreateAsync();
        var student = await database.CreateUserAsync(
            UserRole.Student,
            AccountStatus.Active,
            null,
            "123456");
        await database.AccountStatusService.SetAccountStatusByAdminAsync(
            student.Id,
            false,
            CancellationToken.None);

        await database.AuthenticationService.RequestAccountReactivationAsync(
            new RequestAccountReactivationRequest
            {
                Email = student.Email!
            },
            CancellationToken.None);

        Assert.Empty(database.EmailSender.ReactivationMessages);
        var updatedStudent = await database.UserManager.FindByIdAsync(student.Id);
        Assert.Equal(AccountDeactivationReason.Admin, updatedStudent!.DeactivationReason);
        await Assert.ThrowsAsync<InvalidAccountReactivationException>(
            () => database.AuthenticationService.ReactivateAccountAsync(
                student.Id,
                "invalid-token",
                CancellationToken.None));
    }

    [Fact]
    public async Task AdminCanReactivateAnInactiveAccount()
    {
        await using var database = await TestDatabase.CreateAsync();
        var student = await database.CreateUserAsync(
            UserRole.Student,
            AccountStatus.Inactive,
            AccountDeactivationReason.Admin,
            "123456");

        var result = await database.AccountStatusService.SetAccountStatusByAdminAsync(
            student.Id,
            true,
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(AccountStatus.Active, result.Status);
        Assert.Null(result.DeactivationReason);
        var updatedStudent = await database.UserManager.FindByIdAsync(student.Id);
        Assert.Equal(AccountStatus.Active, updatedStudent!.AccountStatus);
        Assert.Null(updatedStudent.DeactivationReason);
    }

    [Fact]
    public async Task AdminCannotDeactivateLastActiveAdmin()
    {
        await using var database = await TestDatabase.CreateAsync();
        var onlyAdmin = await database.CreateUserAsync(
            UserRole.Admin,
            AccountStatus.Active,
            null);
        await database.CreateUserAsync(
            UserRole.Admin,
            AccountStatus.Inactive,
            AccountDeactivationReason.Admin);

        var exception = await Assert.ThrowsAsync<AccountStatusException>(
            () => database.AccountStatusService.SetAccountStatusByAdminAsync(
                onlyAdmin.Id,
                false,
                CancellationToken.None));

        Assert.Equal(AccountStatusFailure.LastActiveAdmin, exception.Failure);
        Assert.Equal(
            AccountStatus.Active,
            (await database.UserManager.FindByIdAsync(onlyAdmin.Id))!.AccountStatus);

        var roleException = await Assert.ThrowsAsync<UserManagementException>(
            () => database.UserManagementService.ChangeUserRoleAsync(
                onlyAdmin.Id,
                new ChangeUserRoleRequest { Role = UserRole.Student },
                CancellationToken.None));
        Assert.Equal(UserManagementFailure.LastAdmin, roleException.Failure);
    }

    [Fact]
    public async Task ConcurrentAdminDeactivationsCannotDeactivateBothAdmins()
    {
        await using var database = await TestDatabase.CreateAsync();
        var firstAdmin = await database.CreateUserAsync(
            UserRole.Admin,
            AccountStatus.Active,
            null);
        var secondAdmin = await database.CreateUserAsync(
            UserRole.Admin,
            AccountStatus.Active,
            null);
        var startGate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<AccountStatusFailure?> TryDeactivateAsync(string userId)
        {
            using var scope = database.CreateScope();
            var service = new AccountStatusService(
                scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
                scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
            await startGate.Task;
            try
            {
                await service.SetAccountStatusByAdminAsync(
                    userId,
                    false,
                    CancellationToken.None);
                return null;
            }
            catch (AccountStatusException exception)
            {
                return exception.Failure;
            }
        }

        var firstAttempt = TryDeactivateAsync(firstAdmin.Id);
        var secondAttempt = TryDeactivateAsync(secondAdmin.Id);
        startGate.SetResult(true);
        var results = await Task.WhenAll(firstAttempt, secondAttempt);

        Assert.Single(results, result => result is null);
        Assert.Single(results, result =>
            result == AccountStatusFailure.LastActiveAdmin);
        Assert.Equal(
            1,
            await database.DbContext.Users.CountAsync(user =>
                user.Role == UserRole.Admin &&
                user.AccountStatus == AccountStatus.Active));
    }

    [Fact]
    public async Task PreviouslyIssuedJwtIsRejectedAfterAccountDeactivation()
    {
        await using var database = await TestDatabase.CreateAsync();
        var student = await database.CreateUserAsync(
            UserRole.Student,
            AccountStatus.Active,
            null,
            "123456");
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(JwtRegisteredClaimNames.Sub, student.Id),
            new Claim("sst", student.SecurityStamp!),
            new Claim("role", UserRole.Student.ToString())
        ], JwtBearerDefaults.AuthenticationScheme));

        await database.AccountStatusService.DeactivateOwnStudentAccountAsync(
            student.Id,
            CancellationToken.None);

        var context = new TokenValidatedContext(
            new DefaultHttpContext(),
            new Microsoft.AspNetCore.Authentication.AuthenticationScheme(
                JwtBearerDefaults.AuthenticationScheme,
                JwtBearerDefaults.AuthenticationScheme,
                typeof(JwtBearerHandler)),
            new JwtBearerOptions())
        {
            Principal = principal
        };
        await new JwtAccountValidationEvents(database.DbContext)
            .TokenValidated(context);

        Assert.NotNull(context.Result);
        Assert.NotNull(context.Result.Failure);
    }

    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly ServiceProvider serviceProvider;
        private readonly AsyncServiceScope scope;

        private TestDatabase(
            ServiceProvider serviceProvider,
            AsyncServiceScope scope,
            ApplicationDbContext dbContext,
            UserManager<ApplicationUser> userManager,
            RecordingEmailSender emailSender,
            AuthenticationService authenticationService,
            AccountStatusService accountStatusService,
            UserManagementService userManagementService)
        {
            this.serviceProvider = serviceProvider;
            this.scope = scope;
            DbContext = dbContext;
            UserManager = userManager;
            EmailSender = emailSender;
            AuthenticationService = authenticationService;
            AccountStatusService = accountStatusService;
            UserManagementService = userManagementService;
        }

        public ApplicationDbContext DbContext { get; }

        public UserManager<ApplicationUser> UserManager { get; }

        public RecordingEmailSender EmailSender { get; }

        public AuthenticationService AuthenticationService { get; }

        public AccountStatusService AccountStatusService { get; }

        public UserManagementService UserManagementService { get; }

        public static async Task<TestDatabase> CreateAsync()
        {
            var databaseName = $"CampusEventsAccountStatus_{Guid.NewGuid():N}";
            var connectionString =
                $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};" +
                "Integrated Security=True;TrustServerCertificate=True;" +
                "MultipleActiveResultSets=True";
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDataProtection();
            services.AddDbContext<ApplicationDbContext>(
                options => options.UseSqlServer(connectionString));
            services.AddIdentityCore<ApplicationUser>(options =>
                {
                    options.User.RequireUniqueEmail = true;
                    options.Password.RequiredLength = 8;
                    options.Password.RequireDigit = true;
                    options.Password.RequireLowercase = true;
                    options.Password.RequireUppercase = true;
                    options.Password.RequireNonAlphanumeric = true;
                })
                .AddEntityFrameworkStores<ApplicationDbContext>()
                .AddDefaultTokenProviders();

            var serviceProvider = services.BuildServiceProvider();
            var scope = serviceProvider.CreateAsyncScope();
            var dbContext = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();
            var emailSender = new RecordingEmailSender();
            var jwtOptions = Options.Create(new JwtOptions
            {
                SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
                Issuer = "CampusEvents.Tests",
                Audience = "CampusEvents.Tests",
                AccessTokenLifetimeMinutes = 15,
                RefreshTokenLifetimeDays = 30
            });
            var authenticationService = new AuthenticationService(
                userManager,
                emailSender,
                dbContext,
                new JwtTokenService(jwtOptions),
                jwtOptions,
                TimeProvider.System,
                NullLogger<AuthenticationService>.Instance);
            var accountStatusService = new AccountStatusService(
                userManager,
                dbContext);
            var userManagementService = new UserManagementService(
                userManager,
                dbContext,
                emailSender,
                NullLogger<UserManagementService>.Instance);
            await dbContext.Database.MigrateAsync();
            return new TestDatabase(
                serviceProvider,
                scope,
                dbContext,
                userManager,
                emailSender,
                authenticationService,
                accountStatusService,
                userManagementService);
        }

        public AsyncServiceScope CreateScope() =>
            serviceProvider.CreateAsyncScope();

        public async Task<ApplicationUser> CreateUserAsync(
            UserRole role,
            AccountStatus status,
            AccountDeactivationReason? reason,
            string? studentNumber = null,
            string password = "Strong-Password1!")
        {
            var id = Guid.NewGuid().ToString();
            var user = new ApplicationUser
            {
                Id = id,
                FirstName = "Ava",
                LastName = "Student",
                Email = $"{id}@example.edu",
                UserName = $"{id}@example.edu",
                EmailConfirmed = true,
                Role = role,
                AccountStatus = status,
                DeactivationReason = reason,
                StudentNumber = studentNumber,
                FieldOfStudy = studentNumber is null ? null : "Computer Science",
                StudyLevel = studentNumber is null ? null : StudyLevel.Bachelor
            };
            var result = await UserManager.CreateAsync(user, password);
            Assert.True(result.Succeeded);
            return user;
        }

        public async ValueTask DisposeAsync()
        {
            await DbContext.Database.EnsureDeletedAsync();
            await scope.DisposeAsync();
            await serviceProvider.DisposeAsync();
        }
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public List<AccountReactivationMessage> ReactivationMessages { get; } = [];

        public Task SendEmailConfirmationAsync(
            EmailConfirmationMessage message,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task SendAccountReactivationAsync(
            AccountReactivationMessage message,
            CancellationToken cancellationToken)
        {
            ReactivationMessages.Add(message);
            return Task.CompletedTask;
        }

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
