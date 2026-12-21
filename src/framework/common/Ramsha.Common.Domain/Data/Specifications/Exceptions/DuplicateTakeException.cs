namespace Ramsha.Common.Domain;

/// <summary>
/// Exception thrown when <c>Take()</c> is configured more than once on the same specification.
/// </summary>
public class DuplicateTakeException : Exception
{
    private const string MESSAGE = "Duplicate use of Take(). Ensure you don't use Take() more than once in the same specification!";

    /// <summary>Initializes a new instance of <see cref="DuplicateTakeException"/>.</summary>
    public DuplicateTakeException()
        : base(MESSAGE)
    {
    }

    /// <summary>Initializes a new instance of <see cref="DuplicateTakeException"/> with an inner exception.</summary>
    public DuplicateTakeException(Exception innerException)
        : base(MESSAGE, innerException)
    {
    }
}
