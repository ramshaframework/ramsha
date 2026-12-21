namespace Ramsha;

/// <summary>
/// Extension methods for <see cref="IComparable{T}"/> values.
/// </summary>
public static class ComparableExtensions
{
    /// <summary>Returns <see langword="true"/> when <paramref name="value"/> is inclusively between <paramref name="minInclusiveValue"/> and <paramref name="maxInclusiveValue"/>.</summary>
    public static bool IsBetween<T>(this T value, T minInclusiveValue, T maxInclusiveValue) where T : IComparable<T>
    {
        return value.CompareTo(minInclusiveValue) >= 0 && value.CompareTo(maxInclusiveValue) <= 0;
    }
}
