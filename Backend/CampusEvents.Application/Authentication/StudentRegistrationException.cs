namespace CampusEvents.Application.Authentication;

public enum StudentRegistrationFailure
{
    EmailAlreadyInUse,
    StudentNumberAlreadyInUse,
    ValidationFailed,
    PersistenceFailure
}

public sealed class StudentRegistrationException : Exception
{
    public StudentRegistrationException(
        StudentRegistrationFailure failure,
        IReadOnlyDictionary<string, string[]>? validationErrors = null)
        : base("Student registration could not be completed.")
    {
        Failure = failure;
        ValidationErrors = validationErrors ??
            new Dictionary<string, string[]>();
    }

    public StudentRegistrationFailure Failure { get; }

    public IReadOnlyDictionary<string, string[]> ValidationErrors { get; }
}
