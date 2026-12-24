using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using CampusEvents.Application.Authentication;
using CampusEvents.Application.Users;
using CampusEvents.Application.Users.DTOs;
using CampusEvents.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CampusEvents.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
[Tags("User Profiles")]
public sealed class UserProfileController(
    IUserProfileService userProfileService,
    IAccountStatusService accountStatusService) : ControllerBase
{
    /// <summary>نمایش پروفایل کاربر واردشده.</summary>
    [HttpGet("me")]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfileDto>> GetMyProfile(
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var profile = await userProfileService.GetProfileAsync(
            userId,
            cancellationToken);
        if (profile is null)
        {
            return NotFound(ProfileNotFound());
        }

        return Ok(profile);
    }

    /// <summary>ویرایش نام، نام خانوادگی و درخواست امن تغییر ایمیل کاربر.</summary>
    [HttpPut("me")]
    [ProducesResponseType<UserProfileUpdateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UserProfileUpdateResponse>> UpdateMyProfile(
        UpdateOwnProfileRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        try
        {
            var result = await userProfileService.UpdateOwnProfileAsync(
                userId,
                request,
                cancellationToken);
            return result is null ? NotFound(ProfileNotFound()) : Ok(result);
        }
        catch (UserProfileException exception)
        {
            return ProfileFailure(exception);
        }
        catch (EmailDeliveryException)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new ProblemDetails
                {
                    Status = StatusCodes.Status503ServiceUnavailable,
                    Title = "ارسال پیوند تأیید ایمیل انجام نشد.",
                    Detail = "نام و نام خانوادگی ذخیره شد، اما ارسال پیوند تغییر ایمیل ناموفق بود. لطفاً بعداً دوباره درخواست دهید."
                });
        }
    }

    /// <summary>غیرفعال‌سازی حساب دانشجویی توسط خود دانشجو.</summary>
    [HttpPost("me/deactivate")]
    [Authorize(Roles = nameof(UserRole.Student))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeactivateMyAccount(
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        try
        {
            await accountStatusService.DeactivateOwnStudentAccountAsync(
                userId,
                cancellationToken);
            Response.Cookies.Delete(
                "campus_events.refresh_token",
                new CookieOptions
                {
                    HttpOnly = true,
                    Secure = true,
                    SameSite = SameSiteMode.Strict,
                    Path = "/api/auth"
                });
            return NoContent();
        }
        catch (AccountStatusException exception)
        {
            var detail = exception.Failure switch
            {
                AccountStatusFailure.AdminDeactivatedAccount =>
                    "این حساب توسط مدیر غیرفعال شده و فعال‌سازی دوباره فقط با اقدام مدیر امکان‌پذیر است.",
                AccountStatusFailure.AccountAlreadyInactive =>
                    "حساب شما پیش‌تر غیرفعال شده است.",
                AccountStatusFailure.StudentAccountRequired =>
                    "این عملیات فقط برای حساب دانشجویی امکان‌پذیر است.",
                AccountStatusFailure.TemporarilyUnavailable =>
                    "سامانه موقتاً در دسترس نیست. لطفاً کمی بعد دوباره تلاش کنید.",
                _ => "حساب کاربری پیدا نشد."
            };
            var statusCode = exception.Failure ==
                             AccountStatusFailure.TemporarilyUnavailable
                ? StatusCodes.Status503ServiceUnavailable
                : StatusCodes.Status409Conflict;
            return StatusCode(statusCode, new ProblemDetails
            {
                Status = statusCode,
                Title = "غیرفعال‌سازی حساب انجام نشد.",
                Detail = detail
            });
        }
    }

    private static ProblemDetails ProfileNotFound() =>
        new()
        {
            Status = StatusCodes.Status404NotFound,
            Title = "کاربر پیدا نشد.",
            Detail = "اطلاعات حساب کاربری در دسترس نیست."
        };

    private static ActionResult<UserProfileUpdateResponse> ProfileFailure(
        UserProfileException exception)
    {
        if (exception.Failure == UserProfileFailure.ValidationFailed)
        {
            return new BadRequestObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "اطلاعات پروفایل معتبر نیست.",
                Detail = "لطفاً نام، نام خانوادگی و نشانی ایمیل را بررسی کنید."
            });
        }

        var (statusCode, title, detail) = exception.Failure switch
        {
            UserProfileFailure.UserNotFound =>
                (StatusCodes.Status404NotFound, "کاربر پیدا نشد.",
                    "اطلاعات حساب کاربری در دسترس نیست."),
            UserProfileFailure.EmailAlreadyInUse =>
                (StatusCodes.Status409Conflict, "تغییر ایمیل انجام نشد.",
                    "این نشانی ایمیل قبلاً در سامانه ثبت شده است."),
            UserProfileFailure.StudentNumberAlreadyInUse =>
                (StatusCodes.Status409Conflict, "ویرایش اطلاعات تحصیلی انجام نشد.",
                    "این شماره دانشجویی قبلاً برای حساب دیگری ثبت شده است."),
            _ =>
                (StatusCodes.Status400BadRequest, "درخواست معتبر نیست.",
                    "لطفاً اطلاعات پروفایل را بررسی کنید.")
        };

        return new ObjectResult(new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail
        })
        {
            StatusCode = statusCode
        };
    }
}
