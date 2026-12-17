namespace CampusEvents.Application.Users;

public sealed class UserProfileException : Exception
{
    public UserProfileException(UserProfileFailure failure)
        : base("The user profile request could not be completed.")
    {
        Failure = failure;
    }

    public UserProfileFailure Failure { get; }
}
