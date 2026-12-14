using CampusEvents.Application.Users.DTOs;

namespace CampusEvents.Application.Authentication.DTOs;

public sealed record AuthenticationSessionDto(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    UserDto User);
