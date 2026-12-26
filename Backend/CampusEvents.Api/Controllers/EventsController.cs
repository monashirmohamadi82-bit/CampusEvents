using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using CampusEvents.Application.Events;
using CampusEvents.Application.Events.DTOs;
using CampusEvents.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CampusEvents.Api.Controllers;

[ApiController]
[Route("api/events")]
public sealed class EventsController(
    IEventManagementService eventManagementService,
    IEventRegistrationService eventRegistrationService) : ControllerBase
{
    /// <summary>فهرست عمومی رویدادهای فعال را نمایش می‌دهد.</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<IReadOnlyList<EventListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [Tags("Events")]
    public async Task<ActionResult<IReadOnlyList<EventListItemDto>>> GetEvents(
        [FromQuery] string? title,
        [FromQuery] EventCategory? category,
        CancellationToken cancellationToken)
    {
        try
        {
            var events = await eventManagementService.GetEventsAsync(
                title,
                category,
                cancellationToken);
            return Ok(events);
        }
        catch (EventManagementException exception)
        {
            return Failure(exception);
        }
    }

    [HttpGet("{eventId:guid}/manage")]
    [Authorize(Roles = "Organizer,Admin")]
    public async Task<ActionResult<EventDto>> GetManagedEvent(
       Guid eventId,
       CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }
        try
        {
            var result = await eventManagementService.GetManagedEventAsync(
                eventId,
                userId,
                User.IsInRole(nameof(UserRole.Admin)),
                cancellationToken);

            return result is null ? EventNotFound() : Ok(result);
        }
        catch (EventManagementException exception)
        {
            return Failure(exception);
        }
    }

    /// <summary>فهرست مدیریتی رویدادها را برای برگزارکننده یا مدیر سامانه نمایش می‌دهد.</summary>
    [HttpGet("managed")]
    [Authorize(Roles = "Organizer,Admin")]
    [ProducesResponseType<IReadOnlyList<ManagedEventDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [Tags("Events")]
    public async Task<ActionResult<IReadOnlyList<ManagedEventDto>>> GetManagedEvents(
        [FromQuery] string? organizerId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        try
        {
            var events = await eventManagementService.GetManagedEventsAsync(
                userId,
                User.IsInRole(nameof(UserRole.Admin)),
                organizerId,
                cancellationToken);
            return Ok(events);
        }
        catch (EventManagementException exception)
        {
            return Failure(exception);
        }
    }

    /// <summary>جزئیات عمومی یک رویداد فعال را نمایش می‌دهد.</summary>
    [HttpGet("{eventId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType<EventDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [Tags("Events")]
    public async Task<ActionResult<EventDetailsDto>> GetEvent(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var currentStudentId = User.IsInRole(nameof(UserRole.Student))
            ? GetUserId()
            : null;
        var eventDto = await eventManagementService.GetEventAsync(
            eventId,
            currentStudentId,
            cancellationToken);
        return eventDto is null ? EventNotFound() : Ok(eventDto);
    }

    /// <summary>وضعیت ثبت‌نام دانشجو را در رویداد نمایش می‌دهد.</summary>
    [HttpGet("{eventId:guid}/registrations/me")]
    [Authorize(Roles = nameof(UserRole.Student))]
    [ProducesResponseType<EventRegistrationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [Tags("Event Registrations")]
    public async Task<ActionResult<EventRegistrationDto>> GetMyRegistration(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var registration = await eventRegistrationService.GetRegistrationAsync(
            eventId,
            userId,
            cancellationToken);
        return registration is null ? RegistrationNotFound() : Ok(registration);
    }


    /// <summary>فهرست تمام ثبت‌نام‌ها و سوابق رویدادهای دانشجو را نمایش می‌دهد.</summary>
    [HttpGet("registrations/me")]
    [Authorize(Roles = nameof(UserRole.Student))]
    [ProducesResponseType<IReadOnlyList<StudentRegistrationListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [Tags("Event Registrations")]
    public async Task<ActionResult<IReadOnlyList<StudentRegistrationListItemDto>>> GetMyRegistrations(
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        try
        {
            var registrations = await eventRegistrationService.GetMyRegistrationsAsync(
                userId,
                cancellationToken);

            return Ok(registrations);
        }
        catch (EventRegistrationException exception)
        {
            return RegistrationFailure(exception);
        }
    }

    /// <summary>فهرست دانشجویان ثبت‌نام‌شده و در انتظار رویداد را به مالک یا مدیر نمایش می‌دهد.</summary>
    [HttpGet("{eventId:guid}/participants")]
    [Authorize(Roles = "Organizer,Admin")]
    [ProducesResponseType<EventParticipantsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [Tags("Event Registrations")]
    public async Task<ActionResult<EventParticipantsDto>> GetEventParticipants(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        try
        {
            var participants = await eventRegistrationService.GetEventParticipantsAsync(
                eventId,
                userId,
                User.IsInRole(nameof(UserRole.Admin)),
                cancellationToken);
            return participants is null ? EventNotFound() : Ok(participants);
        }
        catch (EventRegistrationException exception)
        {
            return RegistrationFailure(exception);
        }
    }


    /// <summary>دانشجو را در رویداد ثبت‌نام می‌کند یا در صورت تکمیل ظرفیت به فهرست انتظار می‌افزاید.</summary>
    [HttpPost("{eventId:guid}/registrations")]
    [Authorize(Roles = nameof(UserRole.Student))]
    [ProducesResponseType<EventRegistrationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [Tags("Event Registrations")]
    public async Task<ActionResult<EventRegistrationDto>> RegisterForEvent(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        try
        {
            var registration = await eventRegistrationService.RegisterAsync(
                eventId,
                userId,
                cancellationToken);
            return Ok(registration);
        }
        catch (EventRegistrationException exception)
        {
            return RegistrationFailure(exception);
        }
    }

    /// <summary>ثبت‌نام دانشجو را لغو و در صورت آزادشدن ظرفیت نفر اول انتظار را ارتقا می‌دهد.</summary>
    [HttpDelete("{eventId:guid}/registrations/me")]
    [Authorize(Roles = nameof(UserRole.Student))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [Tags("Event Registrations")]
    public async Task<IActionResult> CancelMyRegistration(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        try
        {
            var cancelled = await eventRegistrationService.CancelRegistrationAsync(
                eventId,
                userId,
                cancellationToken);
            return cancelled ? NoContent() : RegistrationNotFound();
        }
        catch (EventRegistrationException exception)
        {
            return RegistrationFailure(exception);
        }
    }

    /// <summary>رویدادی ایجاد می‌کند که سازنده و مالک اولیهٔ آن کاربر فعلی است.</summary>
    [HttpPost]
    [Authorize(Roles = "Organizer,Admin")]
    [ProducesResponseType<EventDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [Tags("Events")]
    public async Task<ActionResult<EventDto>> CreateEvent(
        CreateEventRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        try
        {
            var eventDto = await eventManagementService.CreateEventAsync(
                request,
                userId,
                cancellationToken);
            return CreatedAtAction(
                nameof(GetEvent),
                new { eventId = eventDto.Id },
                eventDto);
        }
        catch (EventManagementException exception)
        {
            return Failure(exception);
        }
    }

    /// <summary>رویداد متعلق به کاربر را ویرایش می‌کند؛ Admin به همهٔ رویدادها دسترسی دارد.</summary>
    [HttpPut("{eventId:guid}")]
    [Authorize(Roles = "Organizer,Admin")]
    [ProducesResponseType<EventDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [Tags("Events")]
    public async Task<ActionResult<EventDto>> UpdateEvent(
        Guid eventId,
        UpdateEventRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        try
        {
            var eventDto = await eventManagementService.UpdateEventAsync(
                eventId,
                request,
                userId,
                User.IsInRole(nameof(UserRole.Admin)),
                cancellationToken);
            return eventDto is null ? EventNotFound() : Ok(eventDto);
        }
        catch (EventManagementException exception)
        {
            return Failure(exception);
        }
    }

    /// <summary>رویداد را بدون حذف آن یا سوابق ثبت‌نام لغو می‌کند.</summary>
    [HttpPost("{eventId:guid}/cancel")]
    [Authorize(Roles = "Organizer,Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [Tags("Events")]
    public async Task<IActionResult> CancelEvent(
        Guid eventId,
        EventVersionRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        try
        {
            var cancelled = await eventManagementService.CancelEventAsync(
                eventId,
                request,
                userId,
                User.IsInRole(nameof(UserRole.Admin)),
                cancellationToken);
            return cancelled ? NoContent() : EventNotFound();
        }
        catch (EventManagementException exception)
        {
            return Failure(exception);
        }
    }

    /// <summary>مالک رویداد را به یک برگزارکنندهٔ فعال تغییر می‌دهد؛ فقط برای Admin.</summary>
    [HttpPut("{eventId:guid}/organizer")]
    [Authorize(Roles = nameof(UserRole.Admin))]
    [ProducesResponseType<EventDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [Tags("Events")]
    public async Task<ActionResult<EventDto>> ChangeOrganizer(
        Guid eventId,
        ChangeEventOrganizerRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var eventDto = await eventManagementService.ChangeEventOrganizerAsync(
                eventId,
                request,
                cancellationToken);
            return eventDto is null ? EventNotFound() : Ok(eventDto);
        }
        catch (EventManagementException exception)
        {
            return Failure(exception);
        }
    }

    private string? GetUserId() =>
        User.FindFirstValue(JwtRegisteredClaimNames.Sub);

    private static NotFoundObjectResult EventNotFound() =>
        new(new ProblemDetails
        {
            Status = StatusCodes.Status404NotFound,
            Title = "رویداد پیدا نشد.",
            Detail = "رویداد موردنظر وجود ندارد یا اجازهٔ دسترسی به آن را ندارید."
        });

    private static NotFoundObjectResult RegistrationNotFound() =>
        new(new ProblemDetails
        {
            Status = StatusCodes.Status404NotFound,
            Title = "ثبت‌نام پیدا نشد.",
            Detail = "برای این رویداد ثبت‌نامی برای حساب شما وجود ندارد."
        });

    private static ObjectResult RegistrationFailure(
        EventRegistrationException exception)
    {
        var (statusCode, title, detail) = exception.Failure switch
        {
            EventRegistrationFailure.EventNotFound =>
                (StatusCodes.Status404NotFound, "رویداد پیدا نشد.",
                    "رویداد موردنظر وجود ندارد."),
            EventRegistrationFailure.StudentOnly =>
                (StatusCodes.Status403Forbidden, "دسترسی مجاز نیست.",
                    "فقط دانشجوی فعال می‌تواند در رویداد ثبت‌نام کند."),
            EventRegistrationFailure.Forbidden =>
                (StatusCodes.Status403Forbidden, "دسترسی مجاز نیست.",
                    "فقط برگزارکنندهٔ مالک رویداد یا مدیر سامانه می‌تواند فهرست شرکت‌کنندگان را ببیند."),
            EventRegistrationFailure.EventCancelled =>
                (StatusCodes.Status409Conflict, "ثبت‌نام انجام نشد.",
                    "رویداد لغو شده است."),
            EventRegistrationFailure.EventStarted =>
                (StatusCodes.Status409Conflict, "عملیات انجام نشد.",
                    "پس از شروع رویداد امکان ثبت‌نام یا لغو ثبت‌نام وجود ندارد."),
            EventRegistrationFailure.AlreadyRegistered =>
                (StatusCodes.Status409Conflict, "ثبت‌نام تکراری است.",
                    "شما پیش‌تر برای این رویداد ثبت‌نام کرده‌اید."),
            EventRegistrationFailure.AlreadyCancelled =>
                (StatusCodes.Status409Conflict, "ثبت‌نام قبلاً لغو شده است.",
                    "برای ادامه، ثبت‌نام را دوباره انجام دهید."),
            EventRegistrationFailure.RegistrationNotFound =>
                (StatusCodes.Status404NotFound, "ثبت‌نام پیدا نشد.",
                    "برای این رویداد ثبت‌نامی برای حساب شما وجود ندارد."),
            _ =>
                (StatusCodes.Status400BadRequest, "درخواست معتبر نیست.",
                    "اطلاعات درخواست را بررسی و دوباره تلاش کنید.")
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

    private static ObjectResult Failure(EventManagementException exception)
    {
        var (statusCode, title, detail) = exception.Failure switch
        {
            EventManagementFailure.Forbidden =>
                (StatusCodes.Status403Forbidden, "دسترسی به رویداد مجاز نیست.",
                    "فقط مالک رویداد یا مدیر سامانه می‌تواند این عملیات را انجام دهد."),
            EventManagementFailure.InvalidOrganizer =>
                (StatusCodes.Status400BadRequest, "برگزارکننده معتبر نیست.",
                    "مالک رویداد باید یک حساب فعال با نقش برگزارکننده باشد."),
            EventManagementFailure.CapacityBelowConfirmedRegistrations =>
                (StatusCodes.Status409Conflict, "ظرفیت رویداد قابل کاهش نیست.",
                    "ظرفیت نمی‌تواند کمتر از تعداد ثبت‌نام‌های تأییدشده باشد."),
            EventManagementFailure.EventCancelled =>
                (StatusCodes.Status409Conflict, "ویرایش رویداد انجام نشد.",
                    "رویداد لغوشده قابل ویرایش نیست."),
            EventManagementFailure.ConcurrencyConflict =>
                (StatusCodes.Status409Conflict, "رویداد هم‌زمان تغییر کرده است.",
                    "اطلاعات را دوباره بارگذاری و سپس تغییرات را ارسال کنید."),
            _ =>
                (StatusCodes.Status400BadRequest, "اطلاعات رویداد معتبر نیست.",
                    "عنوان، توضیحات، مکان، ظرفیت، دسته‌بندی و بازهٔ زمانی را بررسی کنید.")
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
