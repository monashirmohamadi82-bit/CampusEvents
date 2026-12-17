using System.ComponentModel.DataAnnotations;
using CampusEvents.Application.Authentication;
using CampusEvents.Application.Users;
using CampusEvents.Application.Users.DTOs;
using CampusEvents.Domain.Enums;
using CampusEvents.Infrastructure.Identity;
using CampusEvents.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Infrastructure.Users;

public sealed class UserProfileService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext,
    IEmailSender emailSender) : IUserProfileService
{
    public async Task<UserProfileDto?> GetProfileAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return await dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new UserProfileDto(
                user.Id,
                user.FirstName,
                user.LastName,
                user.Email!,
                user.Role,
                user.StudentNumber,
                user.FieldOfStudy,
                user.StudyLevel,
                user.Specialization,
                user.AccountStatus,
                user.DeactivationReason))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<UserProfileUpdateResponse?> UpdateOwnProfileAsync(
        string userId,
        UpdateOwnProfileRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateNames(request.FirstName, request.LastName);

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return null;
        }

        ApplyStudentAcademicProfile(
            user,
            request.StudentNumber,
            request.FieldOfStudy,
            request.StudyLevel,
            request.Specialization);
        await EnsureStudentNumberAvailableAsync(
            user,
            user.StudentNumber,
            cancellationToken);

        var pendingEmail = NormalizeRequestedEmail(request.Email);
        if (pendingEmail is not null &&
            !string.Equals(user.Email, pendingEmail, StringComparison.OrdinalIgnoreCase))
        {
            var existingUser = await userManager.FindByEmailAsync(pendingEmail);
            if (existingUser is not null && existingUser.Id != user.Id)
            {
                throw new UserProfileException(UserProfileFailure.EmailAlreadyInUse);
            }
        }
        else
        {
            pendingEmail = null;
        }

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName.Trim();
        try
        {
            var updateResult = await userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                ThrowForIdentityErrors(updateResult.Errors);
            }
        }
        catch (DbUpdateException exception) when (IsStudentNumberConstraintViolation(exception))
        {
            throw new UserProfileException(
                UserProfileFailure.StudentNumberAlreadyInUse);
        }

        if (pendingEmail is not null)
        {
            var token = await userManager.GenerateChangeEmailTokenAsync(
                user,
                pendingEmail);
            await emailSender.SendEmailConfirmationAsync(
                new EmailConfirmationMessage(
                    user.Id,
                    pendingEmail,
                    user.FirstName,
                    token,
                    pendingEmail),
                cancellationToken);
        }

        return new UserProfileUpdateResponse(
            ToProfile(user),
            pendingEmail);
    }

    public async Task<UserProfileDto?> UpdateUserNamesAsync(
        string userId,
        UpdateUserNamesRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateNames(request.FirstName, request.LastName);

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return null;
        }

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName.Trim();
        ApplyStudentAcademicProfile(
            user,
            request.StudentNumber,
            request.FieldOfStudy,
            request.StudyLevel,
            request.Specialization);
        await EnsureStudentNumberAvailableAsync(
            user,
            user.StudentNumber,
            cancellationToken);

        try
        {
            var updateResult = await userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                ThrowForIdentityErrors(updateResult.Errors);
            }
        }
        catch (DbUpdateException exception) when (IsStudentNumberConstraintViolation(exception))
        {
            throw new UserProfileException(
                UserProfileFailure.StudentNumberAlreadyInUse);
        }

        return ToProfile(user);
    }

    private static string? NormalizeRequestedEmail(string? email)
    {
        if (email is null)
        {
            return null;
        }

        var normalizedEmail = email.Trim();
        if (normalizedEmail.Length == 0 ||
            !new EmailAddressAttribute().IsValid(normalizedEmail) ||
            normalizedEmail.Length > 256)
        {
            throw new UserProfileException(UserProfileFailure.ValidationFailed);
        }

        return normalizedEmail;
    }

    private static void ValidateNames(string firstName, string lastName)
    {
        if (string.IsNullOrWhiteSpace(firstName) ||
            firstName.Trim().Length > 100 ||
            string.IsNullOrWhiteSpace(lastName) ||
            lastName.Trim().Length > 100)
        {
            throw new UserProfileException(UserProfileFailure.ValidationFailed);
        }
    }

    private static void ApplyStudentAcademicProfile(
        ApplicationUser user,
        string? studentNumber,
        string? fieldOfStudy,
        StudyLevel? studyLevel,
        string? specialization)
    {
        if (user.Role != UserRole.Student)
        {
            if (studentNumber is not null ||
                fieldOfStudy is not null ||
                studyLevel is not null ||
                specialization is not null)
            {
                throw new UserProfileException(UserProfileFailure.ValidationFailed);
            }

            return;
        }

        if (studentNumber is null &&
            fieldOfStudy is null &&
            studyLevel is null &&
            specialization is null)
        {
            return;
        }

        var effectiveStudentNumber = NormalizeOptional(studentNumber) ?? user.StudentNumber;
        var effectiveFieldOfStudy = NormalizeOptional(fieldOfStudy) ?? user.FieldOfStudy;
        var effectiveStudyLevel = studyLevel ?? user.StudyLevel;
        if (string.IsNullOrWhiteSpace(effectiveStudentNumber) ||
            string.IsNullOrWhiteSpace(effectiveFieldOfStudy) ||
            effectiveStudyLevel is null ||
            !Enum.IsDefined(effectiveStudyLevel.Value))
        {
            throw new UserProfileException(UserProfileFailure.ValidationFailed);
        }

        user.StudentNumber = effectiveStudentNumber;
        user.FieldOfStudy = effectiveFieldOfStudy;
        user.StudyLevel = effectiveStudyLevel;
        user.Specialization = NormalizeOptional(specialization) ??
            user.Specialization;
    }

    private async Task EnsureStudentNumberAvailableAsync(
        ApplicationUser user,
        string? studentNumber,
        CancellationToken cancellationToken)
    {
        if (studentNumber is not null &&
            await dbContext.Users.AnyAsync(
                candidate => candidate.Id != user.Id &&
                             candidate.StudentNumber == studentNumber,
                cancellationToken))
        {
            throw new UserProfileException(
                UserProfileFailure.StudentNumberAlreadyInUse);
        }
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool IsStudentNumberConstraintViolation(
        DbUpdateException exception) =>
        exception.GetBaseException().Message.Contains(
            "IX_AspNetUsers_StudentNumber",
            StringComparison.OrdinalIgnoreCase);

    private static void ThrowForIdentityErrors(IEnumerable<IdentityError> errors)
    {
        if (errors.Any(error =>
                error.Code is "DuplicateEmail" or "DuplicateUserName"))
        {
            throw new UserProfileException(UserProfileFailure.EmailAlreadyInUse);
        }

        throw new UserProfileException(UserProfileFailure.ValidationFailed);
    }

    private static UserProfileDto ToProfile(ApplicationUser user) =>
        new(
            user.Id,
            user.FirstName,
            user.LastName,
            user.Email!,
            user.Role,
            user.StudentNumber,
            user.FieldOfStudy,
            user.StudyLevel,
            user.Specialization,
            user.AccountStatus,
            user.DeactivationReason);
}
