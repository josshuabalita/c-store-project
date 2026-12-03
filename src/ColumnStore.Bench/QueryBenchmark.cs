using ColumnStore.Core.Queries;
using ColumnStore.Core.RowStore;

namespace ColumnStore.Bench;

public sealed record QueryResult(string Configuration, string Query, long BytesRead, double FirstMs, double MedianMs, double ColdMs = double.NaN);

/// <summary>The configurations to time. Cold copies read the same files straight from disk (empty if not supported).</summary>
public sealed record ConfigurationSet(IReadOnlyList<IQueryConfiguration> Warm, IReadOnlyList<IQueryConfiguration> Cold);

public sealed record QueryParameters(int Vendor, int FirstDay, int LastDay, int PaymentType, int MinPassengers)
{
    public static QueryParameters For(TripData data)
    {
        if (data.RowCount == 0)
        {
            throw new ArgumentException("No trips to benchmark.");
        }

        var firstDay = data.PickupDay.Min();
        return new QueryParameters(Vendor: 1, firstDay, firstDay + 29, PaymentType: 1, MinPassengers: 2);
    }
}

public static class QueryBenchmark
{
    /// <summary>Writes the row store file and the column files into the directory and returns the four configurations.</summary>
    public static ConfigurationSet BuildConfigurations(TripData data, string directory)
    {
        Directory.CreateDirectory(directory);
        var rowStorePath = Path.Combine(directory, "rows.bin");
        RowStoreWriter.Write(rowStorePath, data);
        var rowStore = new RowStoreConfiguration(rowStorePath);
        var plain = ColumnConfiguration.Uncompressed(data, directory);
        var eager = ColumnConfiguration.CompressedEager(data, directory);
        var direct = ColumnConfiguration.CompressedDirect(data, directory);
        IQueryConfiguration[] cold = OperatingSystem.IsWindows()
            ? [rowStore.WithColdReads(), plain.WithColdReads(), eager.WithColdReads(), direct.WithColdReads()]
            : [];
        return new ConfigurationSet([rowStore, plain, eager, direct], cold);
    }

    /// <summary>Only the two compressed column configurations, for comparing data orders.</summary>
    public static IReadOnlyList<IQueryConfiguration> BuildCompressedColumns(TripData data, string directory) =>
        [ColumnConfiguration.CompressedEager(data, directory), ColumnConfiguration.CompressedDirect(data, directory)];

    /// <summary>Times every query on every configuration. Cold configurations, if given, line up with the warm ones.</summary>
    public static IReadOnlyList<QueryResult> Run(
        IReadOnlyList<IQueryConfiguration> configs,
        QueryParameters p,
        int runs,
        IReadOnlyList<IQueryConfiguration>? cold = null)
    {
        var queries = Queries(p);
        foreach (var (name, run) in queries)
        {
            var expected = Describe(run(configs[0]));
            foreach (var config in configs.Skip(1).Concat(cold ?? []))
            {
                if (Describe(run(config)) != expected)
                {
                    throw new InvalidOperationException($"{config.Name} and {configs[0].Name} disagree on {name}.");
                }
            }
        }

        var results = new List<QueryResult>();
        foreach (var (name, run) in queries)
        {
            for (var i = 0; i < configs.Count; i++)
            {
                var config = configs[i];
                config.ResetCounters();
                var (first, median) = Timing.Measure(() => run(config), runs);
                var bytesPerRun = config.BytesRead / (runs + 1);
                var coldMs = cold is { Count: > 0 } ? Timing.Measure(() => run(cold[i]), runs).MedianMs : double.NaN;
                results.Add(new QueryResult(config.Name, name, bytesPerRun, first, median, coldMs));
            }
        }

        return results;
    }

    /// <summary>The answer to each of Q1 to Q4 as text, for checking that two data orders give the same answers.</summary>
    public static IReadOnlyList<string> Answers(IQueryConfiguration config, QueryParameters p) =>
        Queries(p).Select(q => Describe(q.Run(config))).ToArray();

    public static object[] ToRow(QueryResult r) =>
        [r.Configuration, r.Query, r.BytesRead, r.FirstMs, r.MedianMs, double.IsNaN(r.ColdMs) ? string.Empty : r.ColdMs];

    public const string Header = "configuration,query,bytes_read,first_run_ms,median_ms,cold_ms";

    private static (string Name, Func<IQueryConfiguration, object> Run)[] Queries(QueryParameters p) =>
    [
        ("Q1", c => c.Q1()),
        ("Q2", c => c.Q2(p.Vendor, p.FirstDay, p.LastDay)),
        ("Q3", c => c.Q3(p.PaymentType, p.MinPassengers)),
        ("Q4", c => c.Q4()),
    ];

    private static string Describe(object answer) => answer switch
    {
        IReadOnlyDictionary<int, (long, long)> d => string.Join(';', d.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value}")),
        IReadOnlyDictionary<int, long> d => string.Join(';', d.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value}")),
        _ => answer.ToString() ?? string.Empty,
    };
}
