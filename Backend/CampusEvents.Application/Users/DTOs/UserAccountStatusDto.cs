using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Users.DTOs;

/// <summary>وضعیت حساب و علت غیرفعال‌بودن آن.</summary>
public sealed record UserAccountStatusDto(
    string Id,
    AccountStatus Status,
    AccountDeactivationReason? DeactivationReason);
