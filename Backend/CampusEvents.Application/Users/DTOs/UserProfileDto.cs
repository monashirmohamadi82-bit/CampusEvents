using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Users.DTOs;

/// <summary>اطلاعات غیرحساس پروفایل کاربر.</summary>
public sealed record UserProfileDto(
    string Id,
    string FirstName,
    string LastName,
    string Email,
    UserRole Role,
    string? StudentNumber,
    string? FieldOfStudy,
    StudyLevel? StudyLevel,
    string? Specialization,
    AccountStatus AccountStatus,
    AccountDeactivationReason? DeactivationReason);
