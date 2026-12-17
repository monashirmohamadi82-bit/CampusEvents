using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using CampusEvents.Application.Authentication;
using CampusEvents.Application.Authentication.DTOs;
using CampusEvents.Application.Users;
using CampusEvents.Application.Users.DTOs;
using CampusEvents.Domain.Enums;
using CampusEvents.Infrastructure.Authentication;
using CampusEvents.Infrastructure.Email;
using CampusEvents.Infrastructure.Identity;
using CampusEvents.Infrastructure.Persistence;
using CampusEvents.Infrastructure.Users;
using CampusEvents.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CampusEvents.Tests;

public sealed class AuthenticationServiceTests
{
    private static readonly string TestSigningKey =
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public async Task RegisterStudentAsync_CreatesUnconfirmedStudentAndSendsConfirmationToken()
    {
        var userManager = new StubUserManager();
        var emailSender = new RecordingEmailSender();
        var service = CreateService(userManager, emailSender);

        var result = await service.RegisterStudentAsync(
            ValidRequest(),
            CancellationToken.None);

        Assert.NotNull(userManager.CreatedUser);
        Assert.Equal("Ava", userManager.CreatedUser.FirstName);
        Assert.Equal(UserRole.Student, userManager.CreatedUser.Role);
        Assert.False(userManager.CreatedUser.EmailConfirmed);
        Assert.Equal("Correct-Horse1!", userManager.SuppliedPassword);
        Assert.Equal(userManager.CreatedUser.Id, emailSender.Message?.UserId);
        Assert.Equal("identity-confirmation-token", emailSender.Message?.ConfirmationToken);
        Assert.Equal(userManager.CreatedUser.Id, result.Id);
        Assert.Equal(UserRole.Student, result.Role);
        Assert.DoesNotContain(typeof(UserDto).GetProperties(),
            property => property.Name.Contains("Token", StringComparison.OrdinalIgnoreCase) ||
                        property.Name.Contains("Password", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RegisterStudentAsync_MapsDuplicateEmailWithoutExposingIdentityDescription()
    {
        var userManager = new StubUserManager
        {
            CreationResult = IdentityResult.Failed(new IdentityError
            {
                Code = "DuplicateEmail",
                Description = "Sensitive identity detail"
            })
        };
        var emailSender = new RecordingEmailSender();
        var service = CreateService(userManager, emailSender);

        var exception = await Assert.ThrowsAsync<StudentRegistrationException>(
            () => service.RegisterStudentAsync(ValidRequest(), CancellationToken.None));

        Assert.Equal(StudentRegistrationFailure.EmailAlreadyInUse, exception.Failure);
        Assert.DoesNotContain("Sensitive identity detail", exception.Message);
        Assert.Null(emailSender.Message);
    }

    [Fact]
    public async Task RegisterStudentAsync_RemovesUserWhenEmailDeliveryIsUnavailable()
    {
        var userManager = new StubUserManager();
        var emailSender = new RecordingEmailSender { FailDelivery = true };
        var service = CreateService(userManager, emailSender);

        await Assert.ThrowsAsync<EmailDeliveryException>(
            () => service.RegisterStudentAsync(ValidRequest(), CancellationToken.None));

        Assert.True(userManager.DeleteCalled);
    }

    [Fact]
    public async Task LoginAsync_RejectsUserWithUnconfirmedEmail()
    {
        var user = new ApplicationUser
        {
            Id = "user-id",
            Email = "ava@example.edu",
            UserName = "ava@example.edu",
            FirstName = "Ava",
            LastName = "Student",
            Role = UserRole.Organizer,
            EmailConfirmed = false
        };
        var userManager = new StubUserManager
        {
            UserByEmail = user,
            PasswordMatches = true
        };
        var service = CreateService(userManager, new RecordingEmailSender());

        await Assert.ThrowsAsync<EmailNotConfirmedException>(
            () => service.LoginAsync(
                new LoginRequest("ava@example.edu", "correct-password"),
                CancellationToken.None));
    }

    [Fact]
    public async Task LoginAsync_RejectsMissingCredentialsAsInvalidRequest()
    {
        var service = CreateService(new StubUserManager(), new RecordingEmailSender());

        await Assert.ThrowsAsync<InvalidLoginRequestException>(
            () => service.LoginAsync(
                new LoginRequest(string.Empty, string.Empty),
                CancellationToken.None));
    }

    [Fact]
    public async Task LoginAsync_IssuesJwtAndStoresOnlyARefreshTokenHash()
    {
        var user = new ApplicationUser
        {
            Id = "user-id",
            Email = "ava@example.edu",
            UserName = "ava@example.edu",
            FirstName = "Ava",
            LastName = "Student",
            Role = UserRole.Organizer,
            EmailConfirmed = true
        };
        var userManager = new StubUserManager
        {
            UserByEmail = user,
            PasswordMatches = true,
            FailedAccessCount = 2
        };
        var service = CreateService(userManager, new RecordingEmailSender());

        var session = await service.LoginAsync(
            new LoginRequest("ava@example.edu", "correct-password"),
            CancellationToken.None);
        var tokenHandler = new JwtSecurityTokenHandler
        {
            MapInboundClaims = false
        };
        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                System.Text.Encoding.UTF8.GetBytes(TestSigningKey)),
            ValidateIssuer = true,
            ValidIssuer = "CampusEvents",
            ValidateAudience = true,
            ValidAudience = "CampusEvents.Client",
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };
        var principal = tokenHandler.ValidateToken(
            session.AccessToken,
            validationParameters,
            out var validatedToken);
        var token = Assert.IsType<JwtSecurityToken>(validatedToken);

        Assert.Equal("CampusEvents", token.Issuer);
        Assert.Contains("CampusEvents.Client", token.Audiences);
        Assert.Equal("user-id", token.Subject);
        Assert.Equal("user-id", principal.FindFirst(
            JwtRegisteredClaimNames.Sub)?.Value);
        Assert.Equal("ava@example.edu", token.Claims.Single(
            claim => claim.Type == JwtRegisteredClaimNames.Email).Value);
        Assert.Equal("Organizer", token.Claims.Single(
            claim => claim.Type == "role").Value);
        Assert.Equal(UserRole.Organizer, session.User.Role);
        Assert.True(session.AccessTokenExpiresAtUtc > DateTimeOffset.UtcNow);
        Assert.True(session.RefreshTokenExpiresAtUtc > DateTimeOffset.UtcNow);
        Assert.Single(userManager.StoredAuthenticationTokens);
        Assert.NotEqual(
            session.RefreshToken,
            userManager.StoredAuthenticationTokens.Values.Single());
        Assert.Equal(0, userManager.FailedAccessCount);
    }

    [Fact]
    public async Task LoginAsync_IncrementsFailedAccessCountForIncorrectPassword()
    {
        var userManager = new StubUserManager
        {
            UserByEmail = new ApplicationUser
            {
                Id = "user-id",
                Email = "ava@example.edu",
                UserName = "ava@example.edu",
                FirstName = "Ava",
                LastName = "Student",
                Role = UserRole.Organizer,
                EmailConfirmed = true
            }
        };
        var service = CreateService(userManager, new RecordingEmailSender());

        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => service.LoginAsync(
                new LoginRequest("ava@example.edu", "incorrect-password"),
                CancellationToken.None));

        Assert.Equal(1, userManager.FailedAccessCount);
    }

    [Fact]
    public async Task LoginAsync_LocksAccountAfterIdentityFailureThreshold()
    {
        var userManager = new StubUserManager
        {
            UserByEmail = new ApplicationUser
            {
                Id = "user-id",
                Email = "ava@example.edu",
                UserName = "ava@example.edu",
                FirstName = "Ava",
                LastName = "Student",
                Role = UserRole.Organizer,
                EmailConfirmed = true
            },
            PasswordMatches = false
        };
        var service = CreateService(userManager, new RecordingEmailSender());

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await Assert.ThrowsAsync<InvalidCredentialsException>(
                () => service.LoginAsync(
                    new LoginRequest("ava@example.edu", "incorrect-password"),
                    CancellationToken.None));
        }

        var passwordChecks = userManager.PasswordCheckCount;
        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => service.LoginAsync(
                new LoginRequest("ava@example.edu", "correct-password"),
                CancellationToken.None));

        Assert.True(userManager.IsLockedOut);
        Assert.Equal(5, userManager.FailedAccessCount);
        Assert.Equal(passwordChecks, userManager.PasswordCheckCount);
    }

    [Fact]
    public async Task RefreshAsync_RotatesTheRefreshTokenAndRejectsThePreviousToken()
    {
        var userManager = CreateConfirmedUserManager();
        var service = CreateService(userManager, new RecordingEmailSender());
        var session = await service.LoginAsync(
            new LoginRequest("ava@example.edu", "correct-password"),
            CancellationToken.None);

        var refreshedSession = await service.RefreshAsync(
            session.RefreshToken,
            CancellationToken.None);

        Assert.NotEqual(session.RefreshToken, refreshedSession.RefreshToken);
        Assert.Single(userManager.StoredAuthenticationTokens);
        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => service.RefreshAsync(
                session.RefreshToken,
                CancellationToken.None));
    }

    [Fact]
    public async Task LogoutAsync_RevokesTheRefreshToken()
    {
        var userManager = CreateConfirmedUserManager();
        var service = CreateService(userManager, new RecordingEmailSender());
        var session = await service.LoginAsync(
            new LoginRequest("ava@example.edu", "correct-password"),
            CancellationToken.None);

        await service.LogoutAsync(session.RefreshToken, CancellationToken.None);

        Assert.Empty(userManager.StoredAuthenticationTokens);
        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => service.RefreshAsync(
                session.RefreshToken,
                CancellationToken.None));
    }

    [Fact]
    public async Task GmailEmailSender_RejectsMissingConfiguration()
    {
        var sender = new GmailEmailSender(
            Microsoft.Extensions.Options.Options.Create(new GmailSmtpOptions()),
            Microsoft.Extensions.Options.Options.Create(new FrontendOptions()));

        await Assert.ThrowsAsync<EmailDeliveryException>(
            () => sender.SendEmailConfirmationAsync(
                new EmailConfirmationMessage(
                    "user-id",
                    "ava@example.edu",
                    "Ava",
                    "token"),
                CancellationToken.None));
    }

    [Fact]
    public void AddInfrastructure_RegistersIdentityAndAuthenticationServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(
            "Server=(local);Database=CampusEventsTests;Integrated Security=True;TrustServerCertificate=True",
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Authentication:Jwt:SigningKey"] = TestSigningKey
                })
                .Build());

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.IsType<AuthenticationService>(
            scope.ServiceProvider.GetRequiredService<IAuthenticationService>());
        Assert.IsType<UserManagementService>(
            scope.ServiceProvider.GetRequiredService<IUserManagementService>());
        Assert.IsType<UserManager<ApplicationUser>>(
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>());
        Assert.IsType<DataProtectorTokenProvider<ApplicationUser>>(
            scope.ServiceProvider.GetRequiredService<DataProtectorTokenProvider<ApplicationUser>>());
        Assert.IsType<GmailEmailSender>(
            scope.ServiceProvider.GetRequiredService<IEmailSender>());
    }

    private static AuthenticationService CreateService(
        StubUserManager userManager,
        RecordingEmailSender emailSender)
    {
        var jwtOptions = Microsoft.Extensions.Options.Options.Create(
            new JwtOptions
            {
                SigningKey = TestSigningKey
            });
        return new AuthenticationService(
            userManager,
            emailSender,
            new ApplicationDbContext(
                new DbContextOptionsBuilder<ApplicationDbContext>()
                    .UseSqlServer(
                        "Server=(local);Database=AuthenticationServiceTests;" +
                        "Integrated Security=True;TrustServerCertificate=True")
                    .Options),
            new JwtTokenService(jwtOptions),
            jwtOptions,
            TimeProvider.System,
            NullLogger<AuthenticationService>.Instance);
    }

    private static StubUserManager CreateConfirmedUserManager() =>
        new()
        {
            UserByEmail = new ApplicationUser
            {
                Id = "user-id",
                Email = "ava@example.edu",
                UserName = "ava@example.edu",
                FirstName = "Ava",
                LastName = "Student",
                Role = UserRole.Organizer,
                EmailConfirmed = true
            },
            UserById = new ApplicationUser
            {
                Id = "user-id",
                Email = "ava@example.edu",
                UserName = "ava@example.edu",
                FirstName = "Ava",
                LastName = "Student",
                Role = UserRole.Organizer,
                EmailConfirmed = true
            },
            PasswordMatches = true
        };

    private static RegisterStudentRequest ValidRequest() =>
        new()
        {
            FirstName = "Ava",
            LastName = "Student",
            Email = "ava@example.edu",
            Password = "Correct-Horse1!",
            StudentNumber = "123456",
            FieldOfStudy = "Computer Science",
            StudyLevel = StudyLevel.Bachelor
        };

    private sealed class RecordingEmailSender : IEmailSender
    {
        public EmailConfirmationMessage? Message { get; private set; }

        public PasswordResetCodeMessage? PasswordResetMessage { get; private set; }

        public WelcomeEmailMessage? WelcomeEmailMessage { get; private set; }

        public bool FailDelivery { get; init; }

        public Task SendEmailConfirmationAsync(
            EmailConfirmationMessage message,
            CancellationToken cancellationToken)
        {
            Message = message;
            if (FailDelivery)
            {
                throw new EmailDeliveryException();
            }

            return Task.CompletedTask;
        }

        public Task SendAccountReactivationAsync(
            AccountReactivationMessage message,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task SendPasswordResetCodeAsync(
            PasswordResetCodeMessage message,
            CancellationToken cancellationToken)
        {
            PasswordResetMessage = message;
            if (FailDelivery)
            {
                throw new EmailDeliveryException();
            }

            return Task.CompletedTask;
        }

        public Task SendWelcomeEmailAsync(
            WelcomeEmailMessage message,
            CancellationToken cancellationToken)
        {
            WelcomeEmailMessage = message;
            if (FailDelivery)
            {
                throw new EmailDeliveryException();
            }

            return Task.CompletedTask;
        }
    }

    private sealed class StubUserManager : UserManager<ApplicationUser>
    {
        public StubUserManager()
            : base(
                new StubUserStore(),
                Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
                new PasswordHasher<ApplicationUser>(),
                Array.Empty<IUserValidator<ApplicationUser>>(),
                Array.Empty<IPasswordValidator<ApplicationUser>>(),
                new UpperInvariantLookupNormalizer(),
                new IdentityErrorDescriber(),
                new ServiceCollection().BuildServiceProvider(),
                NullLogger<UserManager<ApplicationUser>>.Instance)
        {
        }

        public ApplicationUser? CreatedUser { get; private set; }

        public string? SuppliedPassword { get; private set; }

        public bool DeleteCalled { get; private set; }

        public IdentityResult CreationResult { get; init; } = IdentityResult.Success;

        public ApplicationUser? UserById { get; init; }

        public ApplicationUser? UserByEmail { get; init; }

        public bool PasswordMatches { get; init; }

        public int PasswordCheckCount { get; private set; }

        public int FailedAccessCount { get; set; }

        public bool IsLockedOut { get; private set; }

        public Dictionary<string, string> StoredAuthenticationTokens { get; } = [];

        public IdentityResult ConfirmationResult { get; init; } = IdentityResult.Success;

        public string? ConfirmationToken { get; private set; }

        public override Task<IdentityResult> CreateAsync(
            ApplicationUser user,
            string password)
        {
            CreatedUser = user;
            SuppliedPassword = password;
            return Task.FromResult(CreationResult);
        }

        public override Task<string> GenerateEmailConfirmationTokenAsync(
            ApplicationUser user) =>
            Task.FromResult("identity-confirmation-token");

        public override Task<ApplicationUser?> FindByIdAsync(string userId) =>
            Task.FromResult(UserById);

        public override Task<ApplicationUser?> FindByEmailAsync(string email) =>
            Task.FromResult(UserByEmail);

        public override Task<bool> CheckPasswordAsync(
            ApplicationUser user,
            string password)
        {
            PasswordCheckCount++;
            return Task.FromResult(PasswordMatches);
        }

        public override Task<bool> IsLockedOutAsync(ApplicationUser user) =>
            Task.FromResult(IsLockedOut);

        public override Task<IdentityResult> AccessFailedAsync(ApplicationUser user)
        {
            FailedAccessCount++;
            if (FailedAccessCount >= 5)
            {
                IsLockedOut = true;
            }

            return Task.FromResult(IdentityResult.Success);
        }

        public override Task<IdentityResult> ResetAccessFailedCountAsync(
            ApplicationUser user)
        {
            FailedAccessCount = 0;
            IsLockedOut = false;
            return Task.FromResult(IdentityResult.Success);
        }

        public override Task<string?> GetAuthenticationTokenAsync(
            ApplicationUser user,
            string loginProvider,
            string tokenName) =>
            Task.FromResult(
                StoredAuthenticationTokens.TryGetValue(
                    $"{loginProvider}:{tokenName}",
                    out var token)
                    ? token
                    : null);

        public override Task<IdentityResult> SetAuthenticationTokenAsync(
            ApplicationUser user,
            string loginProvider,
            string tokenName,
            string? tokenValue)
        {
            if (tokenValue is null)
            {
                StoredAuthenticationTokens.Remove($"{loginProvider}:{tokenName}");
            }
            else
            {
                StoredAuthenticationTokens[$"{loginProvider}:{tokenName}"] = tokenValue;
            }

            return Task.FromResult(IdentityResult.Success);
        }

        public override Task<IdentityResult> RemoveAuthenticationTokenAsync(
            ApplicationUser user,
            string loginProvider,
            string tokenName)
        {
            StoredAuthenticationTokens.Remove($"{loginProvider}:{tokenName}");
            return Task.FromResult(IdentityResult.Success);
        }

        public override Task<IdentityResult> ConfirmEmailAsync(
            ApplicationUser user,
            string token)
        {
            ConfirmationToken = token;
            if (ConfirmationResult.Succeeded)
            {
                user.EmailConfirmed = true;
            }

            return Task.FromResult(ConfirmationResult);
        }

        public override Task<IdentityResult> DeleteAsync(ApplicationUser user)
        {
            DeleteCalled = true;
            return Task.FromResult(IdentityResult.Success);
        }
    }

    private sealed class StubUserStore : IUserStore<ApplicationUser>
    {
        public void Dispose()
        {
        }

        public Task<string> GetUserIdAsync(
            ApplicationUser user,
            CancellationToken cancellationToken) =>
            Task.FromResult(user.Id);

        public Task<string?> GetUserNameAsync(
            ApplicationUser user,
            CancellationToken cancellationToken) =>
            Task.FromResult(user.UserName);

        public Task SetUserNameAsync(
            ApplicationUser user,
            string? userName,
            CancellationToken cancellationToken)
        {
            user.UserName = userName;
            return Task.CompletedTask;
        }

        public Task<string?> GetNormalizedUserNameAsync(
            ApplicationUser user,
            CancellationToken cancellationToken) =>
            Task.FromResult(user.NormalizedUserName);

        public Task SetNormalizedUserNameAsync(
            ApplicationUser user,
            string? normalizedName,
            CancellationToken cancellationToken)
        {
            user.NormalizedUserName = normalizedName;
            return Task.CompletedTask;
        }

        public Task<IdentityResult> CreateAsync(
            ApplicationUser user,
            CancellationToken cancellationToken) =>
            Task.FromResult(IdentityResult.Success);

        public Task<IdentityResult> UpdateAsync(
            ApplicationUser user,
            CancellationToken cancellationToken) =>
            Task.FromResult(IdentityResult.Success);

        public Task<IdentityResult> DeleteAsync(
            ApplicationUser user,
            CancellationToken cancellationToken) =>
            Task.FromResult(IdentityResult.Success);

        public Task<ApplicationUser?> FindByIdAsync(
            string userId,
            CancellationToken cancellationToken) =>
            Task.FromResult<ApplicationUser?>(null);

        public Task<ApplicationUser?> FindByNameAsync(
            string normalizedUserName,
            CancellationToken cancellationToken) =>
            Task.FromResult<ApplicationUser?>(null);
    }
}
