namespace CampusEvents.Application.Users;

public sealed class AccountStatusException(AccountStatusFailure failure)
    : Exception("The account status operation could not be completed.")
{
    public AccountStatusFailure Failure { get; } = failure;
}
