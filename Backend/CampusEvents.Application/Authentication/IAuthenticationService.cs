using CampusEvents.Application.Authentication.DTOs;
using CampusEvents.Application.Users.DTOs;

namespace CampusEvents.Application.Authentication;

public interface IAuthenticationService
{
    Task<UserDto> RegisterStudentAsync(
        RegisterStudentRequest request,
        CancellationToken cancellationToken);

    Task ConfirmEmailAsync(
        string userId,
        string token,
        CancellationToken cancellationToken);

    Task ConfirmEmailChangeAsync(
        string userId,
        string newEmail,
        string token,
        CancellationToken cancellationToken);

    Task RequestAccountReactivationAsync(
        RequestAccountReactivationRequest request,
        CancellationToken cancellationToken);

    Task ReactivateAccountAsync(
        string userId,
        string token,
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

    Task RequestPasswordResetAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken);

    Task<VerifyResetCodeResponse> VerifyResetCodeAsync(
        VerifyResetCodeRequest request,
        CancellationToken cancellationToken);

    Task ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken);

    Task<UserDto?> GetCurrentUserAsync(
        string userId,
        CancellationToken cancellationToken);
}
