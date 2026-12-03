using System.Globalization;
using ColumnStore.Bench;
using ColumnStore.Core.Queries;

const string Usage = """
    Usage:
      Bench demo [rows] [--data FILE.csv] [--pause]
                                             narrated demo on made-up trips, or on a sample of the real trips
      Bench trips FILE.csv [options]         Q1 to Q4, sizes and cold-cache times on the real trips
      Bench sortorder FILE.csv [options]     the same trips sorted and in random order
      Bench sensitivity [options]            run length and distinct values on synthetic columns

    Options:
      --out DIR      where the results go (default results)
      --runs N       timed runs per measurement, median is reported (default 5)
      --pause        in the demo, wait for Enter after each step
      --data FILE    in the demo, use the real trips from FILE.csv (a sample of [rows], default 1000000)
      --rows N       rows per synthetic column for sensitivity, or trips sampled for sortorder (default 1000000)
    """;

if (args.Length == 0)
{
    Console.WriteLine(Usage);
    return 0;
}

var options = Options.Parse(args.Skip(1).ToArray());
var work = Path.Combine(Path.GetTempPath(), $"colstore-bench-{Guid.NewGuid():N}");
Directory.CreateDirectory(work);
try
{
    switch (args[0])
    {
        case "demo":
            var rows = options.Positional.Length > 0 ? int.Parse(options.Positional[0], CultureInfo.InvariantCulture) : 200_000;
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            var (trips, description) = options.Data is null
                ? (TripGenerator.Make(rows), "made-up taxi trips")
                : RealSample(options.Data, options.Positional.Length > 0 ? rows : 1_000_000);
            Demo.Run(Console.Out, options.Pause ? Console.In : null, trips, description, work, options.Out, options.Runs, Math.Min(options.Rows, trips.RowCount));
            break;
        case "trips" when options.Positional.Length == 1:
            RunTrips(TripCsv.Read(options.Positional[0]), options);
            break;
        case "sortorder" when options.Positional.Length == 1:
            RunSortOrder(TripCsv.Read(options.Positional[0]), options);
            break;
        case "sensitivity":
            RunSensitivity(options);
            break;
        default:
            Console.WriteLine(Usage);
            return 1;
    }

    return 0;
}
catch (InvalidOperationException error)
{
    Console.Error.WriteLine($"FAILED: {error.Message}");
    return 1;
}
finally
{
    Directory.Delete(work, recursive: true);
}

static (TripData, string) RealSample(string file, int rows)
{
    Console.WriteLine($"Loading {file} ...");
    var all = TripCsv.Read(file);
    var sample = SortOrder.Sample(all, rows).Sorted;
    return (sample, $"real NYC taxi trips (a random sample of {all.RowCount:N0}, still sorted)");
}

void RunTrips(TripData data, Options o)
{
    Console.WriteLine($"{data.RowCount:N0} trips");
    var configs = QueryBenchmark.BuildConfigurations(data, Path.Combine(work, "trips"));
    var results = QueryBenchmark.Run(configs.Warm, QueryParameters.For(data), o.Runs, configs.Cold);
    ResultsCsv.Write(Path.Combine(o.Out, "queries.csv"), QueryBenchmark.Header, results.Select(QueryBenchmark.ToRow));
    ResultsCsv.Write(Path.Combine(o.Out, "sizes.csv"), SizeReport.Header, SizeReport.Measure(data, Path.Combine(work, "sizes.bin")));
    Console.WriteLine("All four configurations returned identical answers.");
    foreach (var r in results)
    {
        Console.WriteLine($"{r.Query} {r.Configuration,-30} {r.BytesRead,14:N0} bytes {r.MedianMs,10:N2} ms warm {r.ColdMs,10:N2} ms cold");
    }

    Console.WriteLine($"Wrote {o.Out}/queries.csv and sizes.csv");
}

void RunSortOrder(TripData data, Options o)
{
    var (queries, sizes) = SortOrder.Run(data, o.Rows, Path.Combine(work, "sortorder"), o.Runs);
    ResultsCsv.Write(Path.Combine(o.Out, "sortorder.csv"), SortOrder.QueryHeader, queries);
    ResultsCsv.Write(Path.Combine(o.Out, "sortorder_sizes.csv"), SortOrder.SizeHeader, sizes);
    Console.WriteLine("Sorted and shuffled trips returned identical answers.");
    foreach (var row in queries)
    {
        Console.WriteLine($"{row[0],-9} {row[2]} {row[1],-30} {(long)row[3],14:N0} bytes {(double)row[4],10:N2} ms");
    }

    Console.WriteLine($"Wrote {o.Out}/sortorder.csv and sortorder_sizes.csv");
}

void RunSensitivity(Options o)
{
    var rows = Sensitivity.Run(o.Rows, Sensitivity.DefaultDistinct, Sensitivity.DefaultRunLengths, o.Runs).ToList();
    ResultsCsv.Write(Path.Combine(o.Out, "sensitivity.csv"), Sensitivity.Header, rows);
    Console.WriteLine($"Wrote {rows.Count} rows to {o.Out}/sensitivity.csv");
}

internal sealed record Options(string Out, int Runs, int Rows, string[] Positional, bool Pause = false, string? Data = null)
{
    public static Options Parse(string[] args)
    {
        var options = new Options("results", 5, 1_000_000, []);
        var positional = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--out" when i + 1 < args.Length:
                    options = options with { Out = args[++i] };
                    break;
                case "--data" when i + 1 < args.Length:
                    options = options with { Data = args[++i] };
                    break;
                case "--pause":
                    options = options with { Pause = true };
                    break;
                case "--runs" when i + 1 < args.Length:
                    options = options with { Runs = int.Parse(args[++i], CultureInfo.InvariantCulture) };
                    break;
                case "--rows" when i + 1 < args.Length:
                    options = options with { Rows = int.Parse(args[++i], CultureInfo.InvariantCulture) };
                    break;
                default:
                    positional.Add(args[i]);
                    break;
            }
        }

        return options with { Positional = positional.ToArray() };
    }
}
