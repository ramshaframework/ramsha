namespace Ramsha.Common.Domain;

/// <summary>
/// Exception thrown when an in-memory SQL LIKE search pattern cannot be compiled or evaluated.
/// </summary>
public class InvalidSearchPatternException : Exception
{
    private const string MESSAGE = "Invalid search pattern: ";

    /// <summary>Initializes a new instance of <see cref="InvalidSearchPatternException"/>.</summary>
    public InvalidSearchPatternException(string searchPattern)
        : base($"{MESSAGE}{searchPattern}")
    {
    }

    /// <summary>Initializes a new instance of <see cref="InvalidSearchPatternException"/> with an inner exception.</summary>
    public InvalidSearchPatternException(string searchPattern, Exception innerException)
        : base($"{MESSAGE}{searchPattern}", innerException)
    {
    }
}
