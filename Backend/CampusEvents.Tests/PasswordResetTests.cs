using System.Security.Cryptography;
using CampusEvents.Application.Authentication;
using CampusEvents.Application.Authentication.DTOs;
using CampusEvents.Domain.Enums;
using CampusEvents.Infrastructure.Authentication;
using CampusEvents.Infrastructure.Identity;
using CampusEvents.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusEvents.Tests;

public sealed class PasswordResetTests
{
    [Fact]
    public async Task RequestPasswordResetAsync_SendsHashedSixDigitCodeForExistingEmail()
    {
        await using var database = await PasswordResetTestDatabase.CreateAsync();
        await database.CreateUserAsync();

        await database.AuthenticationService.RequestPasswordResetAsync(
            ForgotPassword("ava@example.edu"),
            CancellationToken.None);

        var code = Assert.Single(database.EmailSender.Messages).Code;
        var challenge = await database.DbContext.PasswordResetChallenges
            .SingleAsync();
        Assert.Matches(@"^\d{6}$", code);
        Assert.NotEqual(code, challenge.CodeHash);
        Assert.Equal(
            PasswordVerificationResult.Success,
            database.UserManager.PasswordHasher.VerifyHashedPassword(
                database.UserManager.Users.Single(),
                challenge.CodeHash!,
                code));
        Assert.Equal(database.TimeProvider.GetUtcNow().AddMinutes(5), challenge.CodeExpiresAtUtc);
    }

    [Fact]
    public async Task RequestPasswordResetAsync_DoesNotSendCodeForUnknownEmail()
    {
        await using var database = await PasswordResetTestDatabase.CreateAsync();

        await database.AuthenticationService.RequestPasswordResetAsync(
            ForgotPassword("unknown@example.edu"),
            CancellationToken.None);

        Assert.Empty(database.EmailSender.Messages);
        Assert.Empty(await database.DbContext.PasswordResetChallenges.ToListAsync());
    }

    [Fact]
    public async Task RequestPasswordResetAsync_EnforcesResendCooldownAndWindowLimit()
    {
        await using var database = await PasswordResetTestDatabase.CreateAsync();
        await database.CreateUserAsync();
        var request = ForgotPassword("ava@example.edu");

        await database.AuthenticationService.RequestPasswordResetAsync(
            request,
            CancellationToken.None);
        await database.AuthenticationService.RequestPasswordResetAsync(
            request,
            CancellationToken.None);

        database.TimeProvider.Advance(TimeSpan.FromMinutes(1));
        await database.AuthenticationService.RequestPasswordResetAsync(
            request,
            CancellationToken.None);
        database.TimeProvider.Advance(TimeSpan.FromMinutes(1));
        await database.AuthenticationService.RequestPasswordResetAsync(
            request,
            CancellationToken.None);
        database.TimeProvider.Advance(TimeSpan.FromMinutes(1));
        await database.AuthenticationService.RequestPasswordResetAsync(
            request,
            CancellationToken.None);

        Assert.Equal(3, database.EmailSender.Messages.Count);
        var challenge = await database.DbContext.PasswordResetChallenges.SingleAsync();
        Assert.Equal(3, challenge.ResendCount);
    }

    [Fact]
    public async Task VerifyResetCodeAsync_AcceptsCorrectCodeAndConsumesIt()
    {
        await using var database = await PasswordResetTestDatabase.CreateAsync();
        await database.CreateUserAsync();
        await database.RequestCodeAsync();
        var code = Assert.Single(database.EmailSender.Messages).Code;

        var result = await database.AuthenticationService.VerifyResetCodeAsync(
            VerifyCode("ava@example.edu", code),
            CancellationToken.None);

        var challenge = await database.DbContext.PasswordResetChallenges.SingleAsync();
        Assert.NotEqual(code, result.ResetToken);
        Assert.Null(challenge.CodeHash);
        Assert.NotNull(challenge.CodeVerifiedAtUtc);
        Assert.NotNull(challenge.ResetGrantHash);
        Assert.NotEqual(result.ResetToken, challenge.ResetGrantHash);
        Assert.Equal(
            PasswordVerificationResult.Success,
            database.UserManager.PasswordHasher.VerifyHashedPassword(
                database.UserManager.Users.Single(),
                challenge.ResetGrantHash!,
                result.ResetToken));
    }

    [Fact]
    public async Task VerifyResetCodeAsync_RejectsIncorrectCode()
    {
        await using var database = await PasswordResetTestDatabase.CreateAsync();
        await database.CreateUserAsync();
        await database.RequestCodeAsync();
        var code = Assert.Single(database.EmailSender.Messages).Code;
        var incorrectCode = code == "000000" ? "000001" : "000000";

        await Assert.ThrowsAsync<InvalidPasswordResetException>(
            () => database.AuthenticationService.VerifyResetCodeAsync(
                VerifyCode("ava@example.edu", incorrectCode),
                CancellationToken.None));

        var challenge = await database.DbContext.PasswordResetChallenges.SingleAsync();
        Assert.Equal(1, challenge.FailedAttempts);
    }

    [Fact]
    public async Task VerifyResetCodeAsync_RejectsExpiredCode()
    {
        await using var database = await PasswordResetTestDatabase.CreateAsync();
        await database.CreateUserAsync();
        await database.RequestCodeAsync();
        var code = Assert.Single(database.EmailSender.Messages).Code;
        database.TimeProvider.Advance(TimeSpan.FromMinutes(5));

        await Assert.ThrowsAsync<InvalidPasswordResetException>(
            () => database.AuthenticationService.VerifyResetCodeAsync(
                VerifyCode("ava@example.edu", code),
                CancellationToken.None));
    }

    [Fact]
    public async Task VerifyResetCodeAsync_RejectsCodeAfterFiveIncorrectAttempts()
    {
        await using var database = await PasswordResetTestDatabase.CreateAsync();
        await database.CreateUserAsync();
        await database.RequestCodeAsync();
        var code = Assert.Single(database.EmailSender.Messages).Code;
        var incorrectCode = code == "000000" ? "000001" : "000000";

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await Assert.ThrowsAsync<InvalidPasswordResetException>(
                () => database.AuthenticationService.VerifyResetCodeAsync(
                    VerifyCode("ava@example.edu", incorrectCode),
                    CancellationToken.None));
        }

        await Assert.ThrowsAsync<InvalidPasswordResetException>(
            () => database.AuthenticationService.VerifyResetCodeAsync(
                VerifyCode("ava@example.edu", code),
                CancellationToken.None));

        var challenge = await database.DbContext.PasswordResetChallenges.SingleAsync();
        Assert.Equal(5, challenge.FailedAttempts);
        Assert.Null(challenge.CodeHash);
    }

    [Fact]
    public async Task VerifyResetCodeAsync_RejectsReusedCode()
    {
        await using var database = await PasswordResetTestDatabase.CreateAsync();
        await database.CreateUserAsync();
        await database.RequestCodeAsync();
        var code = Assert.Single(database.EmailSender.Messages).Code;

        await database.AuthenticationService.VerifyResetCodeAsync(
            VerifyCode("ava@example.edu", code),
            CancellationToken.None);

        await Assert.ThrowsAsync<InvalidPasswordResetException>(
            () => database.AuthenticationService.VerifyResetCodeAsync(
                VerifyCode("ava@example.edu", code),
                CancellationToken.None));
    }

    [Fact]
    public async Task ResetPasswordAsync_RejectsUnverifiedOrExpiredAuthorization()
    {
        await using var database = await PasswordResetTestDatabase.CreateAsync();
        var user = await database.CreateUserAsync();

        await Assert.ThrowsAsync<InvalidPasswordResetException>(
            () => database.AuthenticationService.ResetPasswordAsync(
                ResetRequest("not-issued-token"),
                CancellationToken.None));

        await database.RequestCodeAsync();
        var code = Assert.Single(database.EmailSender.Messages).Code;
        var verification = await database.AuthenticationService.VerifyResetCodeAsync(
            VerifyCode("ava@example.edu", code),
            CancellationToken.None);
        database.TimeProvider.Advance(TimeSpan.FromMinutes(5));

        await Assert.ThrowsAsync<InvalidPasswordResetException>(
            () => database.AuthenticationService.ResetPasswordAsync(
                ResetRequest(verification.ResetToken),
                CancellationToken.None));

        Assert.True(await database.UserManager.CheckPasswordAsync(user, "Old-Password1!"));
    }

    [Fact]
    public async Task ResetPasswordAsync_ChangesPasswordAndRevokesRefreshTokens()
    {
        await using var database = await PasswordResetTestDatabase.CreateAsync();
        var user = await database.CreateUserAsync();
        var session = await database.AuthenticationService.LoginAsync(
            new LoginRequest(user.StudentNumber!, "Old-Password1!"),
            CancellationToken.None);
        await database.RequestCodeAsync();
        var code = Assert.Single(database.EmailSender.Messages).Code;
        var verification = await database.AuthenticationService.VerifyResetCodeAsync(
            VerifyCode("ava@example.edu", code),
            CancellationToken.None);

        await database.AuthenticationService.ResetPasswordAsync(
            ResetRequest(verification.ResetToken),
            CancellationToken.None);

        Assert.False(await database.UserManager.CheckPasswordAsync(user, "Old-Password1!"));
        Assert.True(await database.UserManager.CheckPasswordAsync(user, "New-Password2!"));
        Assert.DoesNotContain(
            await database.DbContext.UserTokens.ToListAsync(),
            token => token.UserId == user.Id &&
                     token.LoginProvider == "CampusEvents" &&
                     token.Name.StartsWith("RefreshToken:", StringComparison.Ordinal));
        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => database.AuthenticationService.RefreshAsync(
                session.RefreshToken,
                CancellationToken.None));
    }

    [Fact]
    public async Task ResetPasswordAsync_RejectsReusedResetAuthorization()
    {
        await using var database = await PasswordResetTestDatabase.CreateAsync();
        await database.CreateUserAsync();
        await database.RequestCodeAsync();
        var code = Assert.Single(database.EmailSender.Messages).Code;
        var verification = await database.AuthenticationService.VerifyResetCodeAsync(
            VerifyCode("ava@example.edu", code),
            CancellationToken.None);

        await database.AuthenticationService.ResetPasswordAsync(
            ResetRequest(verification.ResetToken),
            CancellationToken.None);

        await Assert.ThrowsAsync<InvalidPasswordResetException>(
            () => database.AuthenticationService.ResetPasswordAsync(
                ResetRequest(verification.ResetToken),
                CancellationToken.None));
    }

    private static ForgotPasswordRequest ForgotPassword(string email) =>
        new() { Email = email };

    private static VerifyResetCodeRequest VerifyCode(string email, string code) =>
        new() { Email = email, Code = code };

    private static ResetPasswordRequest ResetRequest(string resetToken) =>
        new()
        {
            Email = "ava@example.edu",
            ResetToken = resetToken,
            NewPassword = "New-Password2!",
            ConfirmPassword = "New-Password2!"
        };

    private sealed class PasswordResetTestDatabase : IAsyncDisposable
    {
        private readonly ServiceProvider serviceProvider;
        private readonly AsyncServiceScope scope;

        private PasswordResetTestDatabase(
            ServiceProvider serviceProvider,
            AsyncServiceScope scope,
            MutableTimeProvider timeProvider)
        {
            this.serviceProvider = serviceProvider;
            this.scope = scope;
            TimeProvider = timeProvider;
            DbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            UserManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            EmailSender = new RecordingEmailSender();
            var jwtOptions = Options.Create(new JwtOptions
            {
                SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            });
            AuthenticationService = new AuthenticationService(
                UserManager,
                EmailSender,
                DbContext,
                new JwtTokenService(jwtOptions),
                jwtOptions,
                TimeProvider,
                NullLogger<AuthenticationService>.Instance);
        }

        public ApplicationDbContext DbContext { get; }

        public UserManager<ApplicationUser> UserManager { get; }

        public RecordingEmailSender EmailSender { get; }

        public AuthenticationService AuthenticationService { get; }

        public MutableTimeProvider TimeProvider { get; }

        public static async Task<PasswordResetTestDatabase> CreateAsync()
        {
            var databaseName = $"CampusEventsPasswordReset_{Guid.NewGuid():N}";
            var connectionString =
                $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};" +
                "Integrated Security=True;TrustServerCertificate=True;" +
                "MultipleActiveResultSets=True";
            var serviceCollection = new ServiceCollection();
            serviceCollection.AddLogging();
            serviceCollection.AddDataProtection();
            serviceCollection.AddDbContext<ApplicationDbContext>(
                options => options.UseSqlServer(connectionString));
            serviceCollection.AddIdentityCore<ApplicationUser>(options =>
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
            var services = serviceCollection.BuildServiceProvider();
            var scope = services.CreateAsyncScope();
            var timeProvider = new MutableTimeProvider(
                new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero));
            var database = new PasswordResetTestDatabase(
                services,
                scope,
                timeProvider);

            await database.DbContext.Database.MigrateAsync();
            return database;
        }

        public async Task<ApplicationUser> CreateUserAsync()
        {
            var user = new ApplicationUser
            {
                Id = Guid.NewGuid().ToString(),
                FirstName = "Ava",
                LastName = "Student",
                Email = "ava@example.edu",
                UserName = "ava@example.edu",
                EmailConfirmed = true,
                Role = UserRole.Student,
                StudentNumber = $"S{Guid.NewGuid():N}",
                FieldOfStudy = "Computer Science",
                StudyLevel = StudyLevel.Bachelor
            };
            var result = await UserManager.CreateAsync(user, "Old-Password1!");
            Assert.True(result.Succeeded);
            return user;
        }

        public Task RequestCodeAsync() =>
            AuthenticationService.RequestPasswordResetAsync(
                ForgotPassword("ava@example.edu"),
                CancellationToken.None);

        public async ValueTask DisposeAsync()
        {
            await DbContext.Database.EnsureDeletedAsync();
            await scope.DisposeAsync();
            await serviceProvider.DisposeAsync();
        }
    }

    private sealed class MutableTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset currentTime = utcNow;

        public override DateTimeOffset GetUtcNow() => currentTime;

        public void Advance(TimeSpan duration) => currentTime += duration;
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public List<PasswordResetCodeMessage> Messages { get; } = [];

        public Task SendEmailConfirmationAsync(
            EmailConfirmationMessage message,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task SendAccountReactivationAsync(
            AccountReactivationMessage message,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task SendPasswordResetCodeAsync(
            PasswordResetCodeMessage message,
            CancellationToken cancellationToken)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }

        public Task SendWelcomeEmailAsync(
            WelcomeEmailMessage message,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
