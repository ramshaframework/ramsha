namespace Ramsha.Common.Domain;

/// <summary>
/// Exception thrown when <c>Skip()</c> is configured more than once on the same specification.
/// </summary>
public class DuplicateSkipException : Exception
{
    private const string MESSAGE = "Duplicate use of Skip(). Ensure you don't use Skip() more than once in the same specification!";

    /// <summary>Initializes a new instance of <see cref="DuplicateSkipException"/>.</summary>
    public DuplicateSkipException()
        : base(MESSAGE)
    {
    }

    /// <summary>Initializes a new instance of <see cref="DuplicateSkipException"/> with an inner exception.</summary>
    public DuplicateSkipException(Exception innerException)
        : base(MESSAGE, innerException)
    {
    }
}
