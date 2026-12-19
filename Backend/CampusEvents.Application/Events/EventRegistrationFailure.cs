namespace CampusEvents.Application.Events;

public enum EventRegistrationFailure
{
    InvalidRequest,
    EventNotFound,
    Forbidden,
    EventCancelled,
    EventStarted,
    StudentOnly,
    AlreadyRegistered,
    AlreadyCancelled,
    RegistrationNotFound
}
