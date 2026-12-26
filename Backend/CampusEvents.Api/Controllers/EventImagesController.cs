
using System.Security.Claims;
using CampusEvents.Application.Events;
using CampusEvents.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusEvents.Api.Controllers;

[ApiController]
[Route("api/events/{eventId:guid}/image")]
[Authorize(Roles = "Organizer,Admin")]
public sealed class EventImagesController(
    IEventManagementService eventManagementService,
    IWebHostEnvironment environment) : ControllerBase
{
    private const long MaxFileSize = 5 * 1024 * 1024;

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxFileSize)]
    public async Task<IActionResult> Upload(
        Guid eventId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0 || file.Length > MaxFileSize)
            return BadRequest("تصویر نامعتبر است یا حجم آن بیشتر از ۵ مگابایت است.");

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp" };

        if (!allowed.Contains(extension))
            return BadRequest("فرمت تصویر باید JPG، PNG یا WebP باشد.");

        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized();

        var isAdmin = User.IsInRole(nameof(UserRole.Admin));

        var eventDto = await eventManagementService.GetManagedEventAsync(
            eventId, userId, isAdmin, cancellationToken);

        if (eventDto is null)
            return NotFound("رویداد پیدا نشد.");

        if (eventDto.IsCancelled)
            return Conflict("برای رویداد لغوشده نمی‌توان تصویر ثبت کرد.");

        var folder = Path.Combine(
            environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"),
            "uploads", "events");

        Directory.CreateDirectory(folder);

        var fileName = $"{Guid.NewGuid():N}{extension}";
        var filePath = Path.Combine(folder, fileName);

        await using (var stream = new FileStream(filePath, FileMode.CreateNew))
        {
            await file.CopyToAsync(stream, cancellationToken);
        }

        try
        {
            var updated = await eventManagementService.UpdateEventImageAsync(
                eventId,
                fileName,
                userId,
                isAdmin,
                cancellationToken);

            if (!updated)
            {
                System.IO.File.Delete(filePath);
                return NotFound("رویداد پیدا نشد.");
            }
        }
        catch
        {
            if (System.IO.File.Exists(filePath))
                System.IO.File.Delete(filePath);

            throw;
        }

        // حذف تصویر قبلی، در صورت وجود
        var oldImageKey = eventDto.CoverImageKey;

        if (!string.IsNullOrWhiteSpace(oldImageKey) &&
            oldImageKey != fileName &&
            Path.GetFileName(oldImageKey) == oldImageKey)
        {
            var oldFilePath = Path.Combine(folder, oldImageKey);

            if (System.IO.File.Exists(oldFilePath))
                System.IO.File.Delete(oldFilePath);
        }

        return Ok(new
        {
            coverImageKey = fileName,
            imageUrl = $"{Request.Scheme}://{Request.Host}/uploads/events/{fileName}"
        });
    }
}
