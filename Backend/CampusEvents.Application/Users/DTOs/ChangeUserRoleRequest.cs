using System.ComponentModel.DataAnnotations;
using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Users.DTOs;

public sealed record ChangeUserRoleRequest
{
    [EnumDataType(typeof(UserRole), ErrorMessage = "نقش انتخاب‌شده معتبر نیست.")]
    public required UserRole Role { get; init; }

    [StringLength(64, ErrorMessage = "شماره دانشجویی نمی‌تواند بیشتر از ۶۴ نویسه باشد.")]
    public string? StudentNumber { get; init; }

    [StringLength(150, ErrorMessage = "رشتهٔ تحصیلی نمی‌تواند بیشتر از ۱۵۰ نویسه باشد.")]
    public string? FieldOfStudy { get; init; }

    [EnumDataType(
        typeof(StudyLevel),
        ErrorMessage = "مقطع تحصیلی انتخاب‌شده معتبر نیست.")]
    public StudyLevel? StudyLevel { get; init; }

    [StringLength(150, ErrorMessage = "گرایش تحصیلی نمی‌تواند بیشتر از ۱۵۰ نویسه باشد.")]
    public string? Specialization { get; init; }
}
