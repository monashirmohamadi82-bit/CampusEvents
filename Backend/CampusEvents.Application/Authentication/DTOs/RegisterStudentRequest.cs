using System.ComponentModel.DataAnnotations;
using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Authentication.DTOs;

/// <summary>Information required to register a student account.</summary>
public sealed record RegisterStudentRequest
{
    [Required(ErrorMessage = "وارد کردن نام الزامی است.")]
    [StringLength(100, ErrorMessage = "نام نمی‌تواند بیشتر از ۱۰۰ نویسه باشد.")]
    public required string FirstName { get; init; }

    [Required(ErrorMessage = "وارد کردن نام خانوادگی الزامی است.")]
    [StringLength(100, ErrorMessage = "نام خانوادگی نمی‌تواند بیشتر از ۱۰۰ نویسه باشد.")]
    public required string LastName { get; init; }

    [Required(ErrorMessage = "وارد کردن ایمیل الزامی است.")]
    [EmailAddress(ErrorMessage = "ایمیل واردشده معتبر نیست.")]
    [StringLength(256)]
    public required string Email { get; init; }

    [Required(ErrorMessage = "وارد کردن گذرواژه الزامی است.")]
    [StringLength(128)]
    public required string Password { get; init; }

    [Required(ErrorMessage = "وارد کردن شماره دانشجویی الزامی است.")]
    [StringLength(64, ErrorMessage = "شماره دانشجویی نمی‌تواند بیشتر از ۶۴ نویسه باشد.")]
    public required string StudentNumber { get; init; }

    [Required(ErrorMessage = "وارد کردن رشتهٔ تحصیلی الزامی است.")]
    [StringLength(150, ErrorMessage = "رشتهٔ تحصیلی نمی‌تواند بیشتر از ۱۵۰ نویسه باشد.")]
    public required string FieldOfStudy { get; init; }

    [EnumDataType(
        typeof(StudyLevel),
        ErrorMessage = "مقطع تحصیلی انتخاب‌شده معتبر نیست.")]
    public required StudyLevel StudyLevel { get; init; }

    [StringLength(150, ErrorMessage = "گرایش تحصیلی نمی‌تواند بیشتر از ۱۵۰ نویسه باشد.")]
    public string? Specialization { get; init; }
}
