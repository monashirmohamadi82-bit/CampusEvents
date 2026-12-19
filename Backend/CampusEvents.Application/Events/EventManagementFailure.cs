namespace CampusEvents.Application.Events;

public enum EventManagementFailure
{
    InvalidRequest,
    EventNotFound,
    Forbidden,
    InvalidOrganizer,
    CapacityBelowConfirmedRegistrations,
    EventCancelled,
    ConcurrencyConflict
}
