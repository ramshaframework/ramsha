namespace Ramsha.Common.Domain;

/// <summary>
/// Exception thrown when a specification contains more than one primary order chain.
/// </summary>
public class DuplicateOrderChainException : Exception
{
    private const string MESSAGE = "The specification contains more than one Order chain!";

    /// <summary>Initializes a new instance of <see cref="DuplicateOrderChainException"/>.</summary>
    public DuplicateOrderChainException()
        : base(MESSAGE)
    {
    }

    /// <summary>Initializes a new instance of <see cref="DuplicateOrderChainException"/> with an inner exception.</summary>
    public DuplicateOrderChainException(Exception innerException)
        : base(MESSAGE, innerException)
    {
    }
}
