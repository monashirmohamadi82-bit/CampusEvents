using System.ComponentModel.DataAnnotations;

namespace CampusEvents.Application.Authentication.DTOs;

/// <summary>Sets a new password using a verified password-reset authorization.</summary>
public sealed record ResetPasswordRequest
{
    [Required(ErrorMessage = "وارد کردن ایمیل الزامی است.")]
    [EmailAddress(ErrorMessage = "ایمیل واردشده معتبر نیست.")]
    [StringLength(256)]
    public required string Email { get; init; }

    [Required(ErrorMessage = "مجوز موقت بازیابی رمز الزامی است.")]
    public required string ResetToken { get; init; }

    [Required(ErrorMessage = "وارد کردن گذرواژهٔ جدید الزامی است.")]
    [StringLength(128)]
    public required string NewPassword { get; init; }

    [Required(ErrorMessage = "تکرار گذرواژه الزامی است.")]
    [Compare(nameof(NewPassword), ErrorMessage = "گذرواژه و تکرار آن یکسان نیستند.")]
    public required string ConfirmPassword { get; init; }
}
