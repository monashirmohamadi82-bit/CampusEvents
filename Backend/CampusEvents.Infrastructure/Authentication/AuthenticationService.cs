using System.Globalization;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using CampusEvents.Application.Authentication;
using CampusEvents.Application.Authentication.DTOs;
using CampusEvents.Application.Users.DTOs;
using CampusEvents.Domain.Enums;
using CampusEvents.Infrastructure.Identity;
using CampusEvents.Infrastructure.Persistence;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusEvents.Infrastructure.Authentication;

public sealed class AuthenticationService(
    UserManager<ApplicationUser> userManager,
    IEmailSender emailSender,
    ApplicationDbContext dbContext,
    JwtTokenService jwtTokenService,
    IOptions<JwtOptions> jwtOptions,
    TimeProvider timeProvider,
    ILogger<AuthenticationService> logger) : IAuthenticationService
{
    private const string RefreshTokenProvider = "CampusEvents";
    private const string RefreshTokenNamePrefix = "RefreshToken:";
    private const int RefreshTokenSecretLength = 32;
    private const int MaximumPasswordResetAttempts = 5;
    private const int MaximumPasswordResetEmailsPerWindow = 3;
    private static readonly TimeSpan PasswordResetCodeLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan PasswordResetGrantLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan PasswordResetResendCooldown = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan PasswordResetResendWindow = TimeSpan.FromMinutes(15);

    public async Task<UserDto> RegisterStudentAsync(
        RegisterStudentRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = new ApplicationUser
        {
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = request.Email.Trim(),
            UserName = request.Email.Trim(),
            Role = UserRole.Student,
            EmailConfirmed = false
        };

        IdentityResult creationResult;
        try
        {
            creationResult = await userManager.CreateAsync(user, request.Password);
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            throw new StudentRegistrationException(
                StudentRegistrationFailure.EmailAlreadyInUse);
        }

        if (!creationResult.Succeeded)
        {
            throw MapIdentityErrors(creationResult.Errors);
        }

        var confirmationToken =
            await userManager.GenerateEmailConfirmationTokenAsync(user);

        try
        {
            await emailSender.SendEmailConfirmationAsync(
                new EmailConfirmationMessage(
                    user.Id,
                    user.Email!,
                    user.FirstName,
                    confirmationToken),
                cancellationToken);
        }
        catch (EmailDeliveryException)
        {
            await RemoveUnconfirmedUserAsync(user);
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await RemoveUnconfirmedUserAsync(user);
            throw;
        }

        return new UserDto(user.Id, user.Email!, user.Role);
    }

    public async Task ConfirmEmailAsync(
        string userId,
        string token,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
        {
            throw new EmailConfirmationException();
        }

        WelcomeEmailMessage welcomeMessage;
        await using (var transaction = await dbContext.Database.BeginTransactionAsync(
                         IsolationLevel.Serializable,
                         cancellationToken))
        {
            var user = await dbContext.Users
                .FromSqlInterpolated(
                    $"SELECT * FROM [AspNetUsers] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {userId}")
                .SingleOrDefaultAsync(cancellationToken);
            if (user is null || user.EmailConfirmed)
            {
                throw new EmailConfirmationException();
            }

            var result = await userManager.ConfirmEmailAsync(user, token);
            if (!result.Succeeded)
            {
                throw new EmailConfirmationException();
            }

            user.WelcomeEmailAttemptedAtUtc = timeProvider.GetUtcNow();
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            welcomeMessage = new WelcomeEmailMessage(
                user.Email!,
                user.FirstName,
                user.LastName);
        }

        try
        {
            await emailSender.SendWelcomeEmailAsync(
                welcomeMessage,
                CancellationToken.None);
        }
        catch (EmailDeliveryException)
        {
            logger.LogWarning("Welcome email delivery failed after account confirmation.");
        }
    }

    public async Task<AuthenticationSessionDto> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            throw new InvalidLoginRequestException();
        }

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            throw new InvalidCredentialsException();
        }

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            EnsureIdentitySucceeded(await userManager.AccessFailedAsync(user));
            throw new InvalidCredentialsException();
        }

        EnsureIdentitySucceeded(await userManager.ResetAccessFailedCountAsync(user));

        if (!user.EmailConfirmed)
        {
            throw new EmailNotConfirmedException();
        }

        return await CreateSessionAsync(user, null, cancellationToken);
    }

    public async Task<AuthenticationSessionDto> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryParseRefreshToken(refreshToken, out var tokenPayload))
        {
            throw new InvalidCredentialsException();
        }

        var user = await userManager.FindByIdAsync(tokenPayload.UserId);
        if (user is null)
        {
            throw new InvalidCredentialsException();
        }

        var tokenName = GetRefreshTokenName(tokenPayload.SessionId);
        var storedHash = await userManager.GetAuthenticationTokenAsync(
            user,
            RefreshTokenProvider,
            tokenName);
        if (!MatchesRefreshToken(storedHash, refreshToken))
        {
            throw new InvalidCredentialsException();
        }

        if (tokenPayload.ExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            EnsureIdentitySucceeded(await userManager.RemoveAuthenticationTokenAsync(
                user,
                RefreshTokenProvider,
                tokenName));
            throw new InvalidCredentialsException();
        }

        return await CreateSessionAsync(
            user,
            tokenPayload.SessionId,
            cancellationToken);
    }

    public async Task LogoutAsync(
        string refreshToken,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryParseRefreshToken(refreshToken, out var tokenPayload))
        {
            return;
        }

        var user = await userManager.FindByIdAsync(tokenPayload.UserId);
        if (user is null)
        {
            return;
        }

        var tokenName = GetRefreshTokenName(tokenPayload.SessionId);
        var storedHash = await userManager.GetAuthenticationTokenAsync(
            user,
            RefreshTokenProvider,
            tokenName);
        if (MatchesRefreshToken(storedHash, refreshToken))
        {
            EnsureIdentitySucceeded(await userManager.RemoveAuthenticationTokenAsync(
                user,
                RefreshTokenProvider,
                tokenName));
        }
    }

    public async Task RequestPasswordResetAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var code = RandomNumberGenerator.GetInt32(1_000_000)
            .ToString("D6", CultureInfo.InvariantCulture);

        await using (var transaction = await dbContext.Database.BeginTransactionAsync(
                         IsolationLevel.Serializable,
                         cancellationToken))
        {
            var challenge = await GetPasswordResetChallengeAsync(
                user.Id,
                cancellationToken);

            if (challenge is null)
            {
                challenge = new PasswordResetChallenge
                {
                    UserId = user.Id,
                    CodeExpiresAtUtc = now,
                    LastCodeSentAtUtc = now,
                    ResendWindowStartedAtUtc = now,
                    ResendCount = 0
                };
                dbContext.PasswordResetChallenges.Add(challenge);
            }
            else
            {
                var resendWindowExpired =
                    now - challenge.ResendWindowStartedAtUtc >= PasswordResetResendWindow;
                if (!resendWindowExpired &&
                    (now - challenge.LastCodeSentAtUtc < PasswordResetResendCooldown ||
                     challenge.ResendCount >= MaximumPasswordResetEmailsPerWindow))
                {
                    await transaction.CommitAsync(cancellationToken);
                    return;
                }

                if (resendWindowExpired)
                {
                    challenge.ResendWindowStartedAtUtc = now;
                    challenge.ResendCount = 0;
                }
            }

            challenge.CodeHash = userManager.PasswordHasher.HashPassword(user, code);
            challenge.CodeExpiresAtUtc = now.Add(PasswordResetCodeLifetime);
            challenge.FailedAttempts = 0;
            challenge.LastCodeSentAtUtc = now;
            challenge.ResendCount++;
            challenge.ResetGrantHash = null;
            challenge.ResetGrantExpiresAtUtc = null;
            challenge.CodeVerifiedAtUtc = null;

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        try
        {
            await emailSender.SendPasswordResetCodeAsync(
                new PasswordResetCodeMessage(user.Email!, code),
                cancellationToken);
        }
        catch (EmailDeliveryException)
        {
            logger.LogWarning("Password-reset email delivery failed.");
        }
    }

    public async Task<VerifyResetCodeResponse> VerifyResetCodeAsync(
        VerifyResetCodeRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            throw new InvalidPasswordResetException();
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var challenge = await GetPasswordResetChallengeAsync(
            user.Id,
            cancellationToken);
        var now = timeProvider.GetUtcNow();

        if (challenge?.CodeHash is null ||
            challenge.CodeVerifiedAtUtc is not null ||
            challenge.CodeExpiresAtUtc <= now ||
            challenge.FailedAttempts >= MaximumPasswordResetAttempts)
        {
            throw new InvalidPasswordResetException();
        }

        var verification = userManager.PasswordHasher.VerifyHashedPassword(
            user,
            challenge.CodeHash,
            request.Code);
        if (verification == PasswordVerificationResult.Failed)
        {
            challenge.FailedAttempts++;
            if (challenge.FailedAttempts >= MaximumPasswordResetAttempts)
            {
                challenge.CodeHash = null;
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            throw new InvalidPasswordResetException();
        }

        var resetToken = WebEncoders.Base64UrlEncode(
            RandomNumberGenerator.GetBytes(32));
        challenge.CodeHash = null;
        challenge.CodeVerifiedAtUtc = now;
        challenge.ResetGrantHash = userManager.PasswordHasher.HashPassword(
            user,
            resetToken);
        challenge.ResetGrantExpiresAtUtc = now.Add(PasswordResetGrantLifetime);

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new VerifyResetCodeResponse(resetToken);
    }

    public async Task ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            throw new InvalidPasswordResetException();
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var challenge = await GetPasswordResetChallengeAsync(
            user.Id,
            cancellationToken);
        var now = timeProvider.GetUtcNow();

        if (challenge?.ResetGrantHash is null ||
            challenge.ResetGrantExpiresAtUtc <= now ||
            challenge.CodeVerifiedAtUtc is null ||
            userManager.PasswordHasher.VerifyHashedPassword(
                user,
                challenge.ResetGrantHash,
                request.ResetToken) == PasswordVerificationResult.Failed)
        {
            throw new InvalidPasswordResetException();
        }

        var identityToken = await userManager.GeneratePasswordResetTokenAsync(user);
        var resetResult = await userManager.ResetPasswordAsync(
            user,
            identityToken,
            request.NewPassword);
        if (!resetResult.Succeeded)
        {
            var passwordErrors = resetResult.Errors
                .Where(error => IsPasswordPolicyError(error.Code))
                .GroupBy(_ => "NewPassword")
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(GetPasswordPolicyMessage).Distinct().ToArray());

            if (passwordErrors.Count == 0)
            {
                throw new InvalidOperationException(
                    "The password reset could not be completed.");
            }

            throw new PasswordResetPolicyException(passwordErrors);
        }

        var refreshTokens = await dbContext.UserTokens
            .Where(token =>
                token.UserId == user.Id &&
                token.LoginProvider == RefreshTokenProvider &&
                token.Name.StartsWith(RefreshTokenNamePrefix))
            .ToListAsync(cancellationToken);
        dbContext.UserTokens.RemoveRange(refreshTokens);

        challenge.ResetGrantHash = null;
        challenge.ResetGrantExpiresAtUtc = null;
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public Task<UserDto?> GetCurrentUserAsync(
        string userId,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException("Current user lookup is not implemented yet.");

    private async Task RemoveUnconfirmedUserAsync(ApplicationUser user)
    {
        IdentityResult deletionResult;
        try
        {
            deletionResult = await userManager.DeleteAsync(user);
        }
        catch (DbUpdateException)
        {
            logger.LogError(
                "Could not remove newly registered user {UserId} after email delivery failed.",
                user.Id);
            throw new StudentRegistrationException(
                StudentRegistrationFailure.PersistenceFailure);
        }

        if (!deletionResult.Succeeded)
        {
            logger.LogError(
                "Could not remove newly registered user {UserId} after email delivery failed.",
                user.Id);
            throw new StudentRegistrationException(
                StudentRegistrationFailure.PersistenceFailure);
        }
    }

    private async Task<AuthenticationSessionDto> CreateSessionAsync(
        ApplicationUser user,
        string? existingSessionId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var now = DateTimeOffset.UtcNow;
        var sessionId = existingSessionId ??
            WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(18));
        var refreshTokenExpiresAtUtc = DateTimeOffset.FromUnixTimeSeconds(
            now.AddDays(jwtOptions.Value.RefreshTokenLifetimeDays).ToUnixTimeSeconds());
        var refreshToken = string.Join(
            '.',
            WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(user.Id)),
            sessionId,
            refreshTokenExpiresAtUtc.ToUnixTimeSeconds()
                .ToString(CultureInfo.InvariantCulture),
            WebEncoders.Base64UrlEncode(
                RandomNumberGenerator.GetBytes(RefreshTokenSecretLength)));

        var result = await userManager.SetAuthenticationTokenAsync(
            user,
            RefreshTokenProvider,
            GetRefreshTokenName(sessionId),
            HashRefreshToken(refreshToken));
        EnsureIdentitySucceeded(result);

        var (accessToken, accessTokenExpiresAtUtc) =
            jwtTokenService.CreateAccessToken(user);

        return new AuthenticationSessionDto(
            accessToken,
            refreshToken,
            accessTokenExpiresAtUtc,
            refreshTokenExpiresAtUtc,
            new UserDto(user.Id, user.Email!, user.Role));
    }

    private static bool TryParseRefreshToken(
        string? refreshToken,
        out RefreshTokenPayload tokenPayload)
    {
        tokenPayload = default!;
        if (string.IsNullOrWhiteSpace(refreshToken) || refreshToken.Length > 2048)
        {
            return false;
        }

        var parts = refreshToken.Split('.');
        if (parts.Length != 4 ||
            !long.TryParse(
                parts[2],
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var expiresAtUnix))
        {
            return false;
        }

        try
        {
            var userId = Encoding.UTF8.GetString(
                WebEncoders.Base64UrlDecode(parts[0]));
            var sessionId = WebEncoders.Base64UrlDecode(parts[1]);
            var secret = WebEncoders.Base64UrlDecode(parts[3]);
            if (string.IsNullOrWhiteSpace(userId) ||
                sessionId.Length != 18 ||
                secret.Length != RefreshTokenSecretLength)
            {
                return false;
            }

            tokenPayload = new RefreshTokenPayload(
                userId,
                parts[1],
                DateTimeOffset.FromUnixTimeSeconds(expiresAtUnix));
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    private static string GetRefreshTokenName(string sessionId) =>
        $"{RefreshTokenNamePrefix}{sessionId}";

    private Task<PasswordResetChallenge?> GetPasswordResetChallengeAsync(
        string userId,
        CancellationToken cancellationToken) =>
        dbContext.PasswordResetChallenges
            .FromSqlInterpolated(
                $"SELECT * FROM [PasswordResetChallenges] WITH (UPDLOCK, HOLDLOCK) WHERE [UserId] = {userId}")
            .SingleOrDefaultAsync(cancellationToken);

    private static string HashRefreshToken(string refreshToken) =>
        Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));

    private static bool MatchesRefreshToken(
        string? storedHash,
        string refreshToken)
    {
        if (string.IsNullOrWhiteSpace(storedHash))
        {
            return false;
        }

        try
        {
            var expectedHash = Convert.FromHexString(storedHash);
            var actualHash = SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken));
            return expectedHash.Length == actualHash.Length &&
                   CryptographicOperations.FixedTimeEquals(expectedHash, actualHash);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static void EnsureIdentitySucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "The authentication token operation could not be completed.");
        }
    }

    private sealed record RefreshTokenPayload(
        string UserId,
        string SessionId,
        DateTimeOffset ExpiresAtUtc);

    private static StudentRegistrationException MapIdentityErrors(
        IEnumerable<IdentityError> identityErrors)
    {
        var errors = identityErrors.ToArray();

        if (errors.Any(error =>
                error.Code is "DuplicateEmail" or "DuplicateUserName"))
        {
            return new StudentRegistrationException(
                StudentRegistrationFailure.EmailAlreadyInUse);
        }

        var validationErrors = errors
            .GroupBy(GetSafeFieldName)
            .ToDictionary(
                group => group.Key,
                group => group.Select(GetSafeMessage).Distinct().ToArray());

        return new StudentRegistrationException(
            StudentRegistrationFailure.ValidationFailed,
            validationErrors);
    }

    private static string GetSafeFieldName(IdentityError error) =>
        error.Code switch
        {
            "InvalidEmail" or "InvalidUserName" => "Email",
            "PasswordRequiresDigit" or
                "PasswordRequiresLower" or
                "PasswordRequiresNonAlphanumeric" or
                "PasswordRequiresUpper" or
                "PasswordRequiresUniqueChars" or
                "PasswordTooShort" => "Password",
            _ => "Registration"
        };

    private static string GetSafeMessage(IdentityError error) =>
        error.Code switch
        {
            "InvalidEmail" or "InvalidUserName" =>
                "نشانی ایمیل واردشده معتبر نیست.",
            "PasswordRequiresDigit" or
                "PasswordRequiresLower" or
                "PasswordRequiresNonAlphanumeric" or
                "PasswordRequiresUpper" or
                "PasswordRequiresUniqueChars" or
                "PasswordTooShort" =>
                "گذرواژه با الزامات امنیتی مطابقت ندارد.",
            _ => "اطلاعات ثبت‌نام معتبر نیست."
        };

    private static bool IsPasswordPolicyError(string code) =>
        code is "PasswordTooShort" or
            "PasswordRequiresDigit" or
            "PasswordRequiresLower" or
            "PasswordRequiresNonAlphanumeric" or
            "PasswordRequiresUpper" or
            "PasswordRequiresUniqueChars";

    private static string GetPasswordPolicyMessage(IdentityError error) =>
        error.Code switch
        {
            "PasswordTooShort" =>
                "گذرواژهٔ جدید کوتاه‌تر از حد مجاز است.",
            "PasswordRequiresDigit" or
            "PasswordRequiresLower" or
            "PasswordRequiresNonAlphanumeric" or
            "PasswordRequiresUpper" or
            "PasswordRequiresUniqueChars" =>
                "گذرواژهٔ جدید با الزامات امنیتی مطابقت ندارد.",
            _ => "گذرواژهٔ جدید معتبر نیست."
        };

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.GetBaseException() is SqlException
        {
            Number: 2601 or 2627
        };
}
