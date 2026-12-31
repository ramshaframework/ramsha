namespace Ramsha.Common.Domain;

/// <summary>
/// Three-letter ISO currency code value object.
/// </summary>
public readonly record struct CurrencyCode
{
    /// <summary>Gets the normalized uppercase currency code.</summary>
    public string Value { get; }

    /// <summary>Initializes a new instance of <see cref="CurrencyCode"/>.</summary>
    public CurrencyCode(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length != 3)
        {
            throw new RamshaErrorException(
                RamshaResultStatus.Invalid,
                code: RamshaErrorsCodes.InvalidCurrencyCode);
        }

        Value = value.ToUpperInvariant();
    }

    /// <inheritdoc />
    public override string ToString() => Value;
}
