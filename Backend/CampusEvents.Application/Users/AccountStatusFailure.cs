namespace CampusEvents.Application.Users;

public enum AccountStatusFailure
{
    UserNotFound,
    StudentAccountRequired,
    AdminDeactivatedAccount,
    AccountAlreadyInactive,
    LastActiveAdmin,
    TemporarilyUnavailable
}
