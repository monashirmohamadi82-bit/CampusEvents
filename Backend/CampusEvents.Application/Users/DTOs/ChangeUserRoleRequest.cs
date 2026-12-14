using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Users.DTOs;

public sealed record ChangeUserRoleRequest(UserRole Role);
