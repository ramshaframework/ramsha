namespace Ramsha.Common.Domain;

/// <summary>
/// Exception thrown when a projected specification defines neither <c>Select()</c> nor <c>SelectMany()</c>.
/// </summary>
public class SelectorNotFoundException : Exception
{
    private const string MESSAGE = "The specification must have a selector transform defined. Ensure either Select() or SelectMany() is used in the specification!";

    /// <summary>Initializes a new instance of <see cref="SelectorNotFoundException"/>.</summary>
    public SelectorNotFoundException()
        : base(MESSAGE)
    {
    }

    /// <summary>Initializes a new instance of <see cref="SelectorNotFoundException"/> with an inner exception.</summary>
    public SelectorNotFoundException(Exception innerException)
        : base(MESSAGE, innerException)
    {
    }
}
