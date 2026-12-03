using ColumnStore.Core.Compression;
using ColumnStore.Core.Queries;

namespace ColumnStore.Bench;

/// <summary>
/// Compares the same trips stored sorted (by vendor, payment type, pickup day) and in random order.
/// Run-length encoding only helps when equal values sit next to each other.
/// </summary>
public static class SortOrder
{
    public const string QueryHeader = "ordering,configuration,query,bytes_read,median_ms";

    public const string SizeHeader = "ordering,column,encoding,bytes";

    /// <summary>Picks a random sample of the trips and returns it twice: sorted, and in random order.</summary>
    public static (TripData Sorted, TripData Shuffled) Sample(TripData source, int rows, int seed = 1)
    {
        var order = Enumerable.Range(0, source.RowCount).ToArray();
        new Random(seed).Shuffle(order);
        var shuffled = order[..Math.Min(rows, source.RowCount)];
        var sorted = shuffled.ToArray();
        Array.Sort(sorted, (a, b) => Compare(source, a, b));
        return (Gather(source, sorted), Gather(source, shuffled));
    }

    /// <summary>Runs Q1 to Q4 and measures column sizes for both orders. Both orders must give the same answers.</summary>
    public static (IReadOnlyList<object[]> Queries, IReadOnlyList<object[]> Sizes) Run(
        TripData source,
        int sampleRows,
        string directory,
        int runs)
    {
        var (sorted, shuffled) = Sample(source, sampleRows);
        var parameters = QueryParameters.For(sorted);
        var queries = new List<object[]>();
        var sizes = new List<object[]>();
        string? expected = null;
        foreach (var (ordering, data) in new[] { ("sorted", sorted), ("shuffled", shuffled) })
        {
            var configs = QueryBenchmark.BuildCompressedColumns(data, Path.Combine(directory, ordering));
            var answers = string.Join('|', QueryBenchmark.Answers(configs[0], parameters));
            if (expected is not null && answers != expected)
            {
                throw new InvalidOperationException("Sorted and shuffled trips gave different answers.");
            }

            expected = answers;
            queries.AddRange(QueryBenchmark.Run(configs, parameters, runs)
                .Select(r => new object[] { ordering, r.Configuration, r.Query, r.BytesRead, r.MedianMs }));
            sizes.AddRange(ColumnSizes(ordering, data));
        }

        return (queries, sizes);
    }

    private static IEnumerable<object[]> ColumnSizes(string ordering, TripData data)
    {
        (string Name, int[] Values)[] columns =
        [
            ("vendor", data.Vendor),
            ("payment_type", data.PaymentType),
            ("passenger_count", data.PassengerCount),
            ("pickup_day", data.PickupDay),
            ("distance", data.DistanceHundredths),
            ("fare", data.FareCents),
            ("tip", data.TipCents),
        ];
        IColumnEncoder[] encoders = [new UncompressedEncoder(), new RleEncoder()];
        return columns.SelectMany(c => encoders.Select(e =>
            new object[] { ordering, c.Name, e.Kind.ToString().ToLowerInvariant(), SizeReport.EncodedBytes(e, c.Values) }));
    }

    private static int Compare(TripData d, int a, int b)
    {
        var result = d.Vendor[a].CompareTo(d.Vendor[b]);
        result = result != 0 ? result : d.PaymentType[a].CompareTo(d.PaymentType[b]);
        result = result != 0 ? result : d.PickupDay[a].CompareTo(d.PickupDay[b]);
        return result != 0 ? result : a.CompareTo(b);
    }

    private static TripData Gather(TripData d, int[] rows) => new(
        Pick(d.Vendor, rows),
        Pick(d.PaymentType, rows),
        Pick(d.PassengerCount, rows),
        Pick(d.PickupDay, rows),
        Pick(d.DistanceHundredths, rows),
        Pick(d.FareCents, rows),
        Pick(d.TipCents, rows));

    private static int[] Pick(int[] column, int[] rows) => rows.Select(r => column[r]).ToArray();
}
