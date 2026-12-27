using System.Data;
using CampusEvents.Application.Authentication;
using CampusEvents.Application.Users;
using CampusEvents.Application.Users.DTOs;
using CampusEvents.Domain.Enums;
using CampusEvents.Infrastructure.Identity;
using CampusEvents.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CampusEvents.Infrastructure.Users;

public sealed class UserManagementService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext,
    IEmailSender emailSender,
    ILogger<UserManagementService> logger) : IUserManagementService
{
    private const int RoleChangeLockTimeoutMilliseconds = 10_000;

    public async Task<UserDto> CreateOrganizerAsync(
        CreateOrganizerRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var email = request.Email.Trim();
        var user = new ApplicationUser
        {
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = email,
            UserName = email,
            Role = UserRole.Organizer,
            EmailConfirmed = false
        };

        IdentityResult creationResult;
        try
        {
            creationResult = await userManager.CreateAsync(user, request.InitialPassword);
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            throw new UserManagementException(UserManagementFailure.EmailAlreadyInUse);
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
            await RemoveUnconfirmedOrganizerAsync(user);
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await RemoveUnconfirmedOrganizerAsync(user);
            throw;
        }

        return new UserDto(
     user.Id,
     user.Email!,
     user.Role,
     user.FirstName,
     user.LastName,
     user.EmailConfirmed,
     user.AccountStatus);
    }

    public async Task<UserDto> ChangeUserRoleAsync(
        string userId,
        ChangeUserRoleRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (request.Role is not (UserRole.Student or UserRole.Organizer))
        {
            throw new UserManagementException(UserManagementFailure.InvalidRole);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        if (!await SqlServerApplicationLock.AcquireAsync(
                dbContext,
                SqlServerApplicationLock.UserAdministrationResource,
                RoleChangeLockTimeoutMilliseconds,
                cancellationToken))
        {
            throw new UserManagementException(
                UserManagementFailure.TemporarilyUnavailable);
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            throw new UserManagementException(UserManagementFailure.UserNotFound);
        }

        if (user.Role == UserRole.Admin &&
            user.AccountStatus == AccountStatus.Active)
        {
            var adminCount = await dbContext.Users
                .CountAsync(
                    candidate => candidate.Role == UserRole.Admin &&
                                candidate.AccountStatus == AccountStatus.Active,
                    cancellationToken);
            if (adminCount <= 1)
            {
                throw new UserManagementException(UserManagementFailure.LastAdmin);
            }
        }

        if (request.Role == UserRole.Student)
        {
            user.StudentNumber = NormalizeOptional(request.StudentNumber) ??
                user.StudentNumber;
            user.FieldOfStudy = NormalizeOptional(request.FieldOfStudy) ??
                user.FieldOfStudy;
            user.StudyLevel = request.StudyLevel ?? user.StudyLevel;
            user.Specialization = NormalizeOptional(request.Specialization) ??
                user.Specialization;

            if (string.IsNullOrWhiteSpace(user.StudentNumber) ||
                string.IsNullOrWhiteSpace(user.FieldOfStudy) ||
                user.StudyLevel is null ||
                !Enum.IsDefined(user.StudyLevel.Value))
            {
                throw new UserManagementException(
                    UserManagementFailure.ValidationFailed);
            }

            if (await dbContext.Users.AnyAsync(
                    candidate => candidate.Id != user.Id &&
                                 candidate.StudentNumber == user.StudentNumber,
                    cancellationToken))
            {
                throw new UserManagementException(
                    UserManagementFailure.StudentNumberAlreadyInUse);
            }
        }

        user.Role = request.Role;
        try
        {
            var updateResult = await userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                throw MapIdentityErrors(updateResult.Errors);
            }
        }
        catch (DbUpdateException exception) when (
            exception.GetBaseException().Message.Contains(
                "IX_AspNetUsers_StudentNumber",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new UserManagementException(
                UserManagementFailure.StudentNumberAlreadyInUse);
        }

        await transaction.CommitAsync(cancellationToken);
        return new UserDto(
     user.Id,
     user.Email!,
     user.Role,
     user.FirstName,
     user.LastName,
     user.EmailConfirmed,
     user.AccountStatus);
    }

    public async Task<IReadOnlyList<UserDto>> GetUsersAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return await dbContext.Users
            .AsNoTracking()
            .OrderBy(user => user.Email)
.Select(user => new UserDto(
    user.Id,
    user.Email!,
    user.Role,
    user.FirstName,
    user.LastName,
    user.EmailConfirmed,
    user.AccountStatus,
    user.StudentNumber,
    user.FieldOfStudy,
    user.StudyLevel,
    user.Specialization))
            .ToListAsync(cancellationToken);
    }

    public async Task<UserDetailsDto?> GetUserByIdAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return await dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new UserDetailsDto(
                user.Id,
                user.Email!,
                user.FirstName,
                user.LastName,
                user.Role,
                user.EmailConfirmed,
                user.StudentNumber,
                user.FieldOfStudy,
                user.StudyLevel,
                user.Specialization,
                user.AccountStatus,
                user.DeactivationReason))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private async Task RemoveUnconfirmedOrganizerAsync(ApplicationUser user)
    {
        IdentityResult deletionResult;
        try
        {
            deletionResult = await userManager.DeleteAsync(user);
        }
        catch (DbUpdateException)
        {
            logger.LogError(
                "Could not remove an unconfirmed organizer after email delivery failed.");
            throw new UserManagementException(
                UserManagementFailure.PersistenceFailure);
        }

        if (!deletionResult.Succeeded)
        {
            logger.LogError(
                "Could not remove an unconfirmed organizer after email delivery failed.");
            throw new UserManagementException(
                UserManagementFailure.PersistenceFailure);
        }
    }

    private static UserManagementException MapIdentityErrors(
        IEnumerable<IdentityError> identityErrors)
    {
        var errors = identityErrors.ToArray();
        if (errors.Any(error =>
                error.Code is "DuplicateEmail" or "DuplicateUserName"))
        {
            return new UserManagementException(
                UserManagementFailure.EmailAlreadyInUse);
        }

        var validationErrors = errors
            .GroupBy(GetSafeFieldName)
            .ToDictionary(
                group => group.Key,
                group => group.Select(GetSafeMessage).Distinct().ToArray());
        return new UserManagementException(
            UserManagementFailure.ValidationFailed,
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
                "PasswordTooShort" => "InitialPassword",
            _ => "Organizer"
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
                "گذرواژهٔ اولیه با الزامات امنیتی مطابقت ندارد.",
            _ => "اطلاعات واردشده معتبر نیست."
        };

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.GetBaseException() is SqlException
        {
            Number: 2601 or 2627
        };

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
