using CampusEvents.Application.Authentication;
using CampusEvents.Application.Users;
using CampusEvents.Application.Users.DTOs;
using CampusEvents.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CampusEvents.Api.Controllers;

[ApiController]
[Route("api/admin/users")]
[Authorize(Roles = nameof(UserRole.Admin))]
[Tags("User Management")]
public sealed class AdminUsersController(
    IUserManagementService userManagementService,
    IUserProfileService userProfileService,
    IAccountStatusService accountStatusService) : ControllerBase
{
    /// <summary>Returns registered users without sensitive account data.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<UserDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetUsers(
        CancellationToken cancellationToken)
    {
        var users = await userManagementService.GetUsersAsync(cancellationToken);
        return Ok(users);
    }

    /// <summary>Returns non-sensitive details for a user.</summary>
    [HttpGet("{userId}")]
    [ProducesResponseType<UserDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserDetailsDto>> GetUserById(
        string userId,
        CancellationToken cancellationToken)
    {
        var user = await userManagementService.GetUserByIdAsync(
            userId,
            cancellationToken);
        if (user is null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "کاربر پیدا نشد.",
                Detail = "کاربری با این شناسه وجود ندارد."
            });
        }

        return Ok(user);
    }

    /// <summary>ویرایش نام و نام خانوادگی یک کاربر توسط مدیر.</summary>
    [HttpPut("{userId}")]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserProfileDto>> UpdateUserNames(
        string userId,
        UpdateUserNamesRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var profile = await userProfileService.UpdateUserNamesAsync(
                userId,
                request,
                cancellationToken);
            if (profile is null)
            {
                return NotFound(new ProblemDetails
                {
                    Status = StatusCodes.Status404NotFound,
                    Title = "کاربر پیدا نشد.",
                    Detail = "کاربری با این شناسه وجود ندارد."
                });
            }

            return Ok(profile);
        }
        catch (UserProfileException exception)
        {
            return exception.Failure switch
            {
                UserProfileFailure.ValidationFailed => BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "اطلاعات پروفایل معتبر نیست.",
                    Detail = "لطفاً نام و نام خانوادگی را بررسی کنید."
                }),
                UserProfileFailure.UserNotFound => NotFound(new ProblemDetails
                {
                    Status = StatusCodes.Status404NotFound,
                    Title = "کاربر پیدا نشد.",
                    Detail = "کاربری با این شناسه وجود ندارد."
                }),
                UserProfileFailure.StudentNumberAlreadyInUse =>
                    Conflict(new ProblemDetails
                    {
                        Status = StatusCodes.Status409Conflict,
                        Title = "ویرایش اطلاعات تحصیلی انجام نشد.",
                        Detail = "این شماره دانشجویی قبلاً برای حساب دیگری ثبت شده است."
                    }),
                _ => BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "ویرایش پروفایل انجام نشد.",
                    Detail = "لطفاً اطلاعات واردشده را بررسی کنید."
                })
            };
        }
    }

    /// <summary>فعال یا غیرفعال‌کردن حساب کاربر توسط مدیر.</summary>
    [HttpPut("{userId}/status")]
    [ProducesResponseType<UserAccountStatusDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserAccountStatusDto>> SetAccountStatus(
        string userId,
        SetUserAccountStatusRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var status = await accountStatusService.SetAccountStatusByAdminAsync(
                userId,
                request.IsActive!.Value,
                cancellationToken);
            if (status is null)
            {
                return NotFound(new ProblemDetails
                {
                    Status = StatusCodes.Status404NotFound,
                    Title = "کاربر پیدا نشد.",
                    Detail = "کاربری با این شناسه وجود ندارد."
                });
            }

            return Ok(status);
        }
        catch (AccountStatusException exception)
        {
            var (statusCode, title, detail) = exception.Failure switch
            {
                AccountStatusFailure.LastActiveAdmin =>
                    (StatusCodes.Status409Conflict, "تغییر وضعیت حساب انجام نشد.",
                        "آخرین مدیر فعال سامانه را نمی‌توان غیرفعال کرد."),
                AccountStatusFailure.TemporarilyUnavailable =>
                    (StatusCodes.Status503ServiceUnavailable, "سامانه موقتاً در دسترس نیست.",
                        "لطفاً کمی بعد دوباره تلاش کنید."),
                _ =>
                    (StatusCodes.Status400BadRequest, "درخواست معتبر نیست.",
                        "لطفاً اطلاعات را بررسی کنید.")
            };
            return StatusCode(statusCode, new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail
            });
        }
    }

    /// <summary>Creates an organizer account and sends its email confirmation link.</summary>
    [HttpPost("organizers")]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UserDto>> CreateOrganizer(
        CreateOrganizerRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var user = await userManagementService.CreateOrganizerAsync(
                request,
                cancellationToken);
            return CreatedAtAction(
                nameof(GetUserById),
                new { userId = user.Id },
                user);
        }
        catch (UserManagementException exception)
        {
            return Failure<UserDto>(exception);
        }
        catch (EmailDeliveryException)
        {
            return EmailDeliveryUnavailable();
        }
    }

    /// <summary>Changes a user's role between student and organizer.</summary>
    [HttpPut("{userId}/role")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UserDto>> ChangeUserRole(
        string userId,
        ChangeUserRoleRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var user = await userManagementService.ChangeUserRoleAsync(
                userId,
                request,
                cancellationToken);
            return Ok(user);
        }
        catch (UserManagementException exception)
        {
            return Failure<UserDto>(exception);
        }
    }

    private ActionResult<T> Failure<T>(UserManagementException exception)
    {
        if (exception.Failure == UserManagementFailure.ValidationFailed)
        {
            return BadRequest(new ValidationProblemDetails(
                exception.ValidationErrors.ToDictionary(
                    error => error.Key,
                    error => error.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "اطلاعات واردشده معتبر نیست.",
                Detail = "لطفاً اطلاعات را بررسی و دوباره ارسال کنید."
            });
        }

        var (statusCode, title, detail) = exception.Failure switch
        {
            UserManagementFailure.UserNotFound =>
                (StatusCodes.Status404NotFound, "کاربر پیدا نشد.",
                    "کاربری با این شناسه وجود ندارد."),
            UserManagementFailure.EmailAlreadyInUse =>
                (StatusCodes.Status409Conflict, "ایجاد کاربر انجام نشد.",
                    "این نشانی ایمیل قبلاً در سامانه ثبت شده است."),
            UserManagementFailure.StudentNumberAlreadyInUse =>
                (StatusCodes.Status409Conflict, "تغییر نقش انجام نشد.",
                    "این شماره دانشجویی قبلاً برای حساب دیگری ثبت شده است."),
            UserManagementFailure.InvalidRole =>
                (StatusCodes.Status400BadRequest, "نقش انتخاب‌شده معتبر نیست.",
                    "نقش کاربر فقط می‌تواند دانشجو یا برگزارکننده باشد."),
            UserManagementFailure.LastAdmin =>
                (StatusCodes.Status409Conflict, "تغییر نقش انجام نشد.",
                    "نقش آخرین مدیر سامانه قابل تغییر نیست."),
            UserManagementFailure.PersistenceFailure =>
                (StatusCodes.Status500InternalServerError, "عملیات انجام نشد.",
                    "لطفاً بعداً دوباره تلاش کنید."),
            UserManagementFailure.TemporarilyUnavailable =>
                (StatusCodes.Status503ServiceUnavailable, "سامانه موقتاً در دسترس نیست.",
                    "لطفاً کمی بعد دوباره تلاش کنید."),
            _ =>
                (StatusCodes.Status400BadRequest, "درخواست معتبر نیست.",
                    "لطفاً اطلاعات را بررسی کنید.")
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

    private ActionResult<UserDto> EmailDeliveryUnavailable() =>
        StatusCode(
            StatusCodes.Status503ServiceUnavailable,
            new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "ارسال ایمیل تأیید موقتاً انجام نشد.",
                Detail = "حساب ایجاد نشد. لطفاً بعداً دوباره تلاش کنید."
            });
}
