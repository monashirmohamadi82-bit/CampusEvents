using System.ComponentModel.DataAnnotations;

namespace CampusEvents.Application.Authentication.DTOs;

/// <summary>Verifies a one-time password-reset code.</summary>
public sealed record VerifyResetCodeRequest
{
    [Required(ErrorMessage = "وارد کردن ایمیل الزامی است.")]
    [EmailAddress(ErrorMessage = "ایمیل واردشده معتبر نیست.")]
    [StringLength(256)]
    public required string Email { get; init; }

    [Required(ErrorMessage = "وارد کردن کد الزامی است.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "کد باید یک عدد شش‌رقمی باشد.")]
    public required string Code { get; init; }
}
