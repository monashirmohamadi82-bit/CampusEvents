using System.ComponentModel.DataAnnotations;

namespace CampusEvents.Application.Users.DTOs;

public sealed record CreateOrganizerRequest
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

    [Required(ErrorMessage = "وارد کردن گذرواژهٔ اولیه الزامی است.")]
    [StringLength(128)]
    public required string InitialPassword { get; init; }
}
