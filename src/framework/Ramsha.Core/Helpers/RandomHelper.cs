namespace Ramsha.Core;

/// <summary>
/// Thread-safe helper methods for generating pseudo-random numbers and shuffling collections.
/// </summary>
public static class RandomHelper
{
    private static readonly Random Rnd = new Random();

    /// <summary>Returns a random integer in [<paramref name="minValue"/>, <paramref name="maxValue"/>).</summary>
    public static int GetRandom(int minValue, int maxValue)
    {
        lock (Rnd)
        {
            return Rnd.Next(minValue, maxValue);
        }
    }

    /// <summary>Returns a non-negative random integer less than <paramref name="maxValue"/>.</summary>
    public static int GetRandom(int maxValue)
    {
        lock (Rnd)
        {
            return Rnd.Next(maxValue);
        }
    }

    /// <summary>Returns a non-negative random integer.</summary>
    public static int GetRandom()
    {
        lock (Rnd)
        {
            return Rnd.Next();
        }
    }

    /// <summary>Selects a random element from <paramref name="objs"/>.</summary>
    public static T GetRandomOf<T>(params T[] objs)
    {
        return objs[GetRandom(0, objs.Length)];
    }

    /// <summary>Selects a random element from <paramref name="list"/>.</summary>
    public static T GetRandomOfList<T>(IList<T> list)
    {
        return list[GetRandom(0, list.Count)];
    }

    /// <summary>Returns a new list containing <paramref name="items"/> in random order.</summary>
    public static List<T> GenerateRandomizedList<T>(IEnumerable<T> items)
    {
        var currentList = new List<T>(items);
        var randomList = new List<T>();

        while (currentList.Any())
        {
            var randomIndex = GetRandom(0, currentList.Count);
            randomList.Add(currentList[randomIndex]);
            currentList.RemoveAt(randomIndex);
        }

        return randomList;
    }
}
