using CampusEvents.Application.Users.DTOs;

namespace CampusEvents.Application.Users;

public interface IUserManagementService
{
    Task<UserDto> CreateOrganizerAsync(
        CreateOrganizerRequest request,
        CancellationToken cancellationToken);

    Task<UserDto> ChangeUserRoleAsync(
        string userId,
        ChangeUserRoleRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<UserDto>> GetUsersAsync(
        CancellationToken cancellationToken);

    Task<UserDetailsDto?> GetUserByIdAsync(
        string userId,
        CancellationToken cancellationToken);
}
