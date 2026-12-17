using System.ComponentModel.DataAnnotations;

namespace CampusEvents.Application.Authentication.DTOs;

/// <summary>شناسهٔ حساب و توکن یک‌بارمصرف دریافت‌شده از ایمیل.</summary>
public sealed record ReactivateAccountRequest
{
    [Required, StringLength(450)]
    public required string UserId { get; init; }

    [Required, StringLength(4096)]
    public required string Token { get; init; }
}
