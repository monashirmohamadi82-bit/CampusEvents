namespace CampusEvents.Application.Users;

public sealed class UserManagementException : Exception
{
    public UserManagementException(
        UserManagementFailure failure,
        IReadOnlyDictionary<string, string[]>? validationErrors = null)
        : base("عملیات مدیریت کاربر انجام نشد.")
    {
        Failure = failure;
        ValidationErrors = validationErrors ??
            new Dictionary<string, string[]>();
    }

    public UserManagementFailure Failure { get; }

    public IReadOnlyDictionary<string, string[]> ValidationErrors { get; }
}
