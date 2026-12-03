using ColumnStore.Core.Queries;
using ColumnStore.Core.RowStore;

namespace ColumnStore.Bench;

public sealed record QueryResult(string Configuration, string Query, long BytesRead, double FirstMs, double MedianMs);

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
    public static IReadOnlyList<IQueryConfiguration> BuildConfigurations(TripData data, string rowStorePath)
    {
        RowStoreWriter.Write(rowStorePath, data);
        return
        [
            new RowStoreConfiguration(rowStorePath),
            ColumnConfiguration.Uncompressed(data),
            ColumnConfiguration.CompressedEager(data),
            ColumnConfiguration.CompressedDirect(data),
        ];
    }

    public static IReadOnlyList<QueryResult> Run(IReadOnlyList<IQueryConfiguration> configs, QueryParameters p, int runs)
    {
        var queries = Queries(p);
        foreach (var (name, run) in queries)
        {
            var expected = Describe(run(configs[0]));
            foreach (var config in configs.Skip(1))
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
            foreach (var config in configs)
            {
                config.ResetCounters();
                var (first, median) = Timing.Measure(() => run(config), runs);
                var bytesPerRun = config.BytesRead / (runs + 1);
                results.Add(new QueryResult(config.Name, name, bytesPerRun, first, median));
            }
        }

        return results;
    }

    public static object[] ToRow(QueryResult r) => [r.Configuration, r.Query, r.BytesRead, r.FirstMs, r.MedianMs];

    public const string Header = "configuration,query,bytes_read,first_run_ms,median_ms";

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
