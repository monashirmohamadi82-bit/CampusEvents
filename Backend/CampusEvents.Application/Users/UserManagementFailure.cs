namespace CampusEvents.Application.Users;

public enum UserManagementFailure
{
    UserNotFound,
    EmailAlreadyInUse,
    StudentNumberAlreadyInUse,
    InvalidRole,
    LastAdmin,
    ValidationFailed,
    PersistenceFailure,
    TemporarilyUnavailable
}
