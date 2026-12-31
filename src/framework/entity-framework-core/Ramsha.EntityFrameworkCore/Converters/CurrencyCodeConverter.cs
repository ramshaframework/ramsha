using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Ramsha.Common.Domain;

namespace Ramsha.EntityFrameworkCore.Converters;

/// <summary>
/// Converts <see cref="CurrencyCode"/> values to and from their three-character string representation.
/// </summary>
public class CurrencyCodeConverter : ValueConverter<CurrencyCode, string>
{
    /// <summary>Initializes a new instance of <see cref="CurrencyCodeConverter"/>.</summary>
    public CurrencyCodeConverter()
        : base(
            code => code.Value,
            value => new CurrencyCode(value))
    {
    }
}

/// <summary>
/// Snapshot comparer for <see cref="CurrencyCode"/> change tracking.
/// </summary>
public class CurrencyCodeComparer : ValueComparer<CurrencyCode>
{
    /// <summary>Initializes a new instance of <see cref="CurrencyCodeComparer"/>.</summary>
    public CurrencyCodeComparer()
        : base(
            (a, b) => a.Value == b.Value,
            c => c.Value.GetHashCode(),
            c => new CurrencyCode(c.Value))
    {
    }
}
