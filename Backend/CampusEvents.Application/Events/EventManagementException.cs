namespace CampusEvents.Application.Events;

public sealed class EventManagementException(EventManagementFailure failure)
    : Exception("عملیات مدیریت رویداد انجام نشد.")
{
    public EventManagementFailure Failure { get; } = failure;
}
