using System.Text.Json.Serialization;
using CampusEvents.Application.Users.DTOs;

namespace CampusEvents.Application.Authentication.DTOs;

public sealed record AuthenticationSessionDto(
    string AccessToken,
    [property: JsonIgnore] string RefreshToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    [property: JsonIgnore] DateTimeOffset RefreshTokenExpiresAtUtc,
    UserDto User);
