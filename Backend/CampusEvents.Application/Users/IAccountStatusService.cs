using CampusEvents.Application.Users.DTOs;

namespace CampusEvents.Application.Users;

public interface IAccountStatusService
{
    Task<bool> DeactivateOwnStudentAccountAsync(
        string userId,
        CancellationToken cancellationToken);

    Task<UserAccountStatusDto?> SetAccountStatusByAdminAsync(
        string userId,
        bool isActive,
        CancellationToken cancellationToken);
}
