namespace CampusEvents.Application.Events;

public sealed class EventRegistrationException(EventRegistrationFailure failure)
    : Exception("عملیات ثبت‌نام رویداد انجام نشد.")
{
    public EventRegistrationFailure Failure { get; } = failure;
}
