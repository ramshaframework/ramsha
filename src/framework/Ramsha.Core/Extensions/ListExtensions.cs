namespace Ramsha;

/// <summary>
/// Utility extension methods for <see cref="List{T}"/>.
/// </summary>
public static class ListExtensions
{
    /// <summary>Moves the first item matching <paramref name="selector"/> to <paramref name="targetIndex"/>.</summary>
    public static void MoveItem<T>(this List<T> source, Predicate<T> selector, int targetIndex)
    {
        if (!targetIndex.IsBetween(0, source.Count - 1))
        {
            throw new IndexOutOfRangeException("targetIndex should be between 0 and " + (source.Count - 1));
        }

        var currentIndex = source.FindIndex(0, selector);
        if (currentIndex == targetIndex)
        {
            return;
        }

        var item = source[currentIndex];
        source.RemoveAt(currentIndex);
        source.Insert(targetIndex, item);
    }
}
