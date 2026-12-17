using System.ComponentModel.DataAnnotations;

namespace CampusEvents.Application.Authentication.DTOs;

/// <summary>نشانی ایمیل برای درخواست پیوند فعال‌سازی دوبارهٔ حساب.</summary>
public sealed record RequestAccountReactivationRequest
{
    [Required(ErrorMessage = "وارد کردن ایمیل الزامی است.")]
    [EmailAddress(ErrorMessage = "ایمیل واردشده معتبر نیست.")]
    [StringLength(256)]
    public required string Email { get; init; }
}
