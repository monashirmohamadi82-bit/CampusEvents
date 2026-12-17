using System.Data;
using CampusEvents.Application.Users;
using CampusEvents.Application.Users.DTOs;
using CampusEvents.Domain.Enums;
using CampusEvents.Infrastructure.Identity;
using CampusEvents.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Infrastructure.Users;

public sealed class AccountStatusService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext) : IAccountStatusService
{
    private const int AdministrationLockTimeoutMilliseconds = 10_000;

    public async Task<bool> DeactivateOwnStudentAccountAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var user = await GetLockedUserAsync(userId, cancellationToken);
        if (user is null)
        {
            throw new AccountStatusException(AccountStatusFailure.UserNotFound);
        }

        if (user.Role != UserRole.Student)
        {
            throw new AccountStatusException(
                AccountStatusFailure.StudentAccountRequired);
        }

        if (user.AccountStatus == AccountStatus.Inactive)
        {
            throw new AccountStatusException(
                user.DeactivationReason == AccountDeactivationReason.Admin
                    ? AccountStatusFailure.AdminDeactivatedAccount
                    : AccountStatusFailure.AccountAlreadyInactive);
        }

        user.AccountStatus = AccountStatus.Inactive;
        user.DeactivationReason = AccountDeactivationReason.Self;
        await InvalidateSessionsAsync(user, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<UserAccountStatusDto?> SetAccountStatusByAdminAsync(
        string userId,
        bool isActive,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        if (!await SqlServerApplicationLock.AcquireAsync(
                dbContext,
                SqlServerApplicationLock.UserAdministrationResource,
                AdministrationLockTimeoutMilliseconds,
                cancellationToken))
        {
            throw new AccountStatusException(
                AccountStatusFailure.TemporarilyUnavailable);
        }

        var user = await GetLockedUserAsync(userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var targetStatus = isActive ? AccountStatus.Active : AccountStatus.Inactive;
        AccountDeactivationReason? targetReason = isActive
            ? null
            : AccountDeactivationReason.Admin;
        if (user.Role == UserRole.Admin &&
            user.AccountStatus == AccountStatus.Active &&
            targetStatus == AccountStatus.Inactive)
        {
            var activeAdminCount = await dbContext.Users.CountAsync(
                candidate => candidate.Role == UserRole.Admin &&
                             candidate.AccountStatus == AccountStatus.Active,
                cancellationToken);
            if (activeAdminCount <= 1)
            {
                throw new AccountStatusException(
                    AccountStatusFailure.LastActiveAdmin);
            }
        }

        if (user.AccountStatus == targetStatus &&
            user.DeactivationReason == targetReason)
        {
            await transaction.CommitAsync(cancellationToken);
            return ToStatusDto(user);
        }

        user.AccountStatus = targetStatus;
        user.DeactivationReason = targetReason;
        user.AccountReactivationRequestedAtUtc = null;
        await InvalidateSessionsAsync(user, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToStatusDto(user);
    }

    private async Task<ApplicationUser?> GetLockedUserAsync(
        string userId,
        CancellationToken cancellationToken) =>
        await dbContext.Users
            .FromSqlInterpolated(
                $"SELECT * FROM [AspNetUsers] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {userId}")
            .SingleOrDefaultAsync(cancellationToken);

    private async Task InvalidateSessionsAsync(
        ApplicationUser user,
        CancellationToken cancellationToken)
    {
        var refreshTokens = await dbContext.UserTokens
            .Where(token =>
                token.UserId == user.Id &&
                token.LoginProvider == "CampusEvents" &&
                token.Name!.StartsWith("RefreshToken:"))
            .ToListAsync(cancellationToken);
        dbContext.UserTokens.RemoveRange(refreshTokens);
        EnsureIdentitySucceeded(await userManager.UpdateSecurityStampAsync(user));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static void EnsureIdentitySucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "The account status operation could not be completed.");
        }
    }

    private static UserAccountStatusDto ToStatusDto(ApplicationUser user) =>
        new(user.Id, user.AccountStatus, user.DeactivationReason);
}
