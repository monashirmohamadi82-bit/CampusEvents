using CampusEvents.Application.Authentication.DTOs;
using CampusEvents.Application.Users.DTOs;

namespace CampusEvents.Application.Authentication;

public interface IAuthenticationService
{
    Task<UserDto> RegisterStudentAsync(
        RegisterStudentRequest request,
        CancellationToken cancellationToken);

    Task<AuthenticationSessionDto> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken);

    Task<AuthenticationSessionDto> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken);

    Task LogoutAsync(
        string refreshToken,
        CancellationToken cancellationToken);

    Task<UserDto?> GetCurrentUserAsync(
        string userId,
        CancellationToken cancellationToken);
}
