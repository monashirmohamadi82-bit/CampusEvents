using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Users.DTOs;

public sealed record UserDto(string Id, string Email, UserRole Role);
