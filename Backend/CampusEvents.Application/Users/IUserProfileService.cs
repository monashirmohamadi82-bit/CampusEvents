using CampusEvents.Application.Users.DTOs;

namespace CampusEvents.Application.Users;

public interface IUserProfileService
{
    Task<UserProfileDto?> GetProfileAsync(
        string userId,
        CancellationToken cancellationToken);

    Task<UserProfileUpdateResponse?> UpdateOwnProfileAsync(
        string userId,
        UpdateOwnProfileRequest request,
        CancellationToken cancellationToken);

    Task<UserProfileDto?> UpdateUserNamesAsync(
        string userId,
        UpdateUserNamesRequest request,
        CancellationToken cancellationToken);
}
