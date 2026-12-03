using ColumnStore.Core.Queries;

namespace ColumnStore.Bench;

/// <summary>Made-up trips for trying the benchmark without the real data. Sorted by vendor, payment type and day.</summary>
public static class TripGenerator
{
    public static TripData Make(int rows, int seed = 1)
    {
        var rng = new Random(seed);
        var sorted = Enumerable.Range(0, rows)
            .Select(_ => (Vendor: rng.Next(1, 3), Payment: rng.Next(1, 5), Day: rng.Next(19_000, 19_031)))
            .OrderBy(t => t.Vendor)
            .ThenBy(t => t.Payment)
            .ThenBy(t => t.Day)
            .ToArray();

        return new TripData(
            sorted.Select(t => t.Vendor).ToArray(),
            sorted.Select(t => t.Payment).ToArray(),
            sorted.Select(_ => rng.Next(1, 7)).ToArray(),
            sorted.Select(t => t.Day).ToArray(),
            sorted.Select(_ => rng.Next(0, 3000)).ToArray(),
            sorted.Select(_ => rng.Next(250, 9000)).ToArray(),
            sorted.Select(_ => rng.Next(0, 2000)).ToArray());
    }
}
