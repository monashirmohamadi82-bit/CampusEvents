using System.ComponentModel.DataAnnotations;
using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Users.DTOs;

/// <summary>اطلاعات قابل ویرایش پروفایل شخصی کاربر.</summary>
public sealed record UpdateOwnProfileRequest
{
    [Required(ErrorMessage = "وارد کردن نام الزامی است.")]
    [StringLength(100, ErrorMessage = "نام نمی‌تواند بیشتر از ۱۰۰ نویسه باشد.")]
    public required string FirstName { get; init; }

    [Required(ErrorMessage = "وارد کردن نام خانوادگی الزامی است.")]
    [StringLength(100, ErrorMessage = "نام خانوادگی نمی‌تواند بیشتر از ۱۰۰ نویسه باشد.")]
    public required string LastName { get; init; }

    [EmailAddress(ErrorMessage = "ایمیل واردشده معتبر نیست.")]
    [StringLength(256, ErrorMessage = "ایمیل نمی‌تواند بیشتر از ۲۵۶ نویسه باشد.")]
    public string? Email { get; init; }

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
