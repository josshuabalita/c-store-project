using ColumnStore.Bench;
using ColumnStore.Core.Queries;

namespace ColumnStore.Tests;

public sealed class BenchmarkTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"bench-{Guid.NewGuid():N}");

    public BenchmarkTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string File_(string name) => Path.Combine(_dir, name);

    [Fact]
    public void Run_GivesOneResultPerQueryAndConfiguration()
    {
        var data = TestTrips.Make(3000);
        var configs = QueryBenchmark.BuildConfigurations(data, File_("trips"));

        var results = QueryBenchmark.Run(configs.Warm, QueryParameters.For(data), runs: 2, configs.Cold);

        Assert.Equal(16, results.Count);
        Assert.Equal(["Q1", "Q2", "Q3", "Q4"], results.Select(r => r.Query).Distinct());
        Assert.All(results, r => Assert.True(r.MedianMs >= 0 && r.FirstMs >= 0));
        Assert.All(results, r => Assert.Equal(OperatingSystem.IsWindows(), r.ColdMs >= 0));
    }

    [Fact]
    public void Run_BytesReadFallFromRowStoreToCompressedColumns()
    {
        var data = TestTrips.Make(50_000);
        var configs = QueryBenchmark.BuildConfigurations(data, File_("trips"));

        var q2 = QueryBenchmark.Run(configs.Warm, QueryParameters.For(data), runs: 2).Where(r => r.Query == "Q2").ToArray();

        Assert.True(q2[0].BytesRead > q2[1].BytesRead);
        Assert.True(q2[1].BytesRead > q2[2].BytesRead);
        Assert.Equal(q2[2].BytesRead, q2[3].BytesRead);
    }

    [Fact]
    public void Run_StopsWhenConfigurationsDisagree()
    {
        var data = TestTrips.Make(500);
        var honest = QueryBenchmark.BuildConfigurations(data, File_("trips")).Warm;
        IQueryConfiguration[] configs = [honest[0], new LyingConfiguration(honest[1])];

        var error = Assert.Throws<InvalidOperationException>(() => QueryBenchmark.Run(configs, QueryParameters.For(data), runs: 1));

        Assert.Contains("disagree on Q2", error.Message);
    }

    [Fact]
    public void ToRow_LeavesColdTimeEmptyWhenNotMeasured()
    {
        var withCold = QueryBenchmark.ToRow(new QueryResult("c", "Q1", 10, 1, 2, 3));
        var without = QueryBenchmark.ToRow(new QueryResult("c", "Q1", 10, 1, 2));

        Assert.Equal(3.0, withCold[5]);
        Assert.Equal(string.Empty, without[5]);
    }

    [Fact]
    public void QueryParameters_RejectsEmptyData()
    {
        Assert.Throws<ArgumentException>(() => QueryParameters.For(TestTrips.Make(0)));
    }

    [Fact]
    public void SizeReport_ListsRowStoreAndEveryColumnTwice()
    {
        var rows = SizeReport.Measure(TestTrips.Make(20_000), File_("sizes.bin"));

        Assert.Equal(1 + (7 * 2), rows.Count);
        long Bytes(string scope, string encoding) => (long)rows.Single(r => (string)r[0] == scope && (string)r[1] == encoding)[2];
        Assert.True(Bytes("vendor", "rle") < Bytes("vendor", "uncompressed"));
        Assert.True(Bytes("fare", "rle") > Bytes("fare", "uncompressed"));
    }

    [Fact]
    public void SyntheticColumn_StaysInRangeAndIsRepeatable()
    {
        var a = SyntheticColumn.Make(10_000, 50, 10);

        Assert.All(a, v => Assert.InRange(v, 0, 49));
        Assert.Equal(a, SyntheticColumn.Make(10_000, 50, 10));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(100)]
    public void SyntheticColumn_AverageRunLengthIsCloseToRequested(int requested)
    {
        var column = SyntheticColumn.Make(300_000, 1000, requested);

        Assert.InRange(SyntheticColumn.AverageRunLength(column) / requested, 0.85, 1.15);
    }

    [Fact]
    public void SyntheticColumn_EdgeCases()
    {
        Assert.Empty(SyntheticColumn.Make(0, 5, 5));
        Assert.All(SyntheticColumn.Make(100, 1, 5), v => Assert.Equal(0, v));
        Assert.Equal(0, SyntheticColumn.AverageRunLength([]));
        Assert.Throws<ArgumentException>(() => SyntheticColumn.Make(10, 0, 5));
        Assert.Throws<ArgumentException>(() => SyntheticColumn.Make(10, 5, 0));
    }

    [Fact]
    public void Sensitivity_GivesEightRowsPerCell_AndLongerRunsCompressBetter()
    {
        var rows = Sensitivity.Run(20_000, [10, 100], [1, 100], runs: 1).ToList();

        Assert.Equal(2 * 2 * 8, rows.Count);
        long RleBytes(int distinct, int run) => (long)rows.First(r => (int)r[1] == distinct && (int)r[2] == run && (string)r[4] == "rle")[5];
        Assert.True(RleBytes(10, 100) < RleBytes(10, 1));
    }

    [Fact]
    public void ResultsCsv_WritesHeaderAndInvariantNumbers()
    {
        var path = File_("out/results.csv");

        ResultsCsv.Write(path, "a,b,c", [["x", 12345L, 1.5]]);

        Assert.Equal(["a,b,c", "x,12345,1.5"], File.ReadAllLines(path));
    }

    [Fact]
    public void ResultsCsv_QuotesTextWithCommasOrQuotes()
    {
        var path = File_("quoted.csv");

        ResultsCsv.Write(path, "name,n", [["Columns, compressed", 1], ["say \"hi\"", 2]]);

        Assert.Equal(["name,n", "\"Columns, compressed\",1", "\"say \"\"hi\"\"\",2"], File.ReadAllLines(path));
    }

    [Fact]
    public void Timing_RunsOnceForFirstThenOncePerRun()
    {
        var calls = 0;

        var (first, median) = Timing.Measure(() => calls++, runs: 5);

        Assert.Equal(6, calls);
        Assert.True(first >= 0 && median >= 0);
    }

    private sealed class LyingConfiguration(IQueryConfiguration inner) : IQueryConfiguration
    {
        public string Name => "Liar";

        public long BytesRead => inner.BytesRead;

        public void ResetCounters() => inner.ResetCounters();

        public IReadOnlyDictionary<int, (long TripCount, long FareCents)> Q1() => inner.Q1();

        public long Q2(int vendorId, int firstDay, int lastDay) => inner.Q2(vendorId, firstDay, lastDay) + 1;

        public (long TipCents, long TripCount) Q3(int paymentType, int minPassengers) => inner.Q3(paymentType, minPassengers);

        public IReadOnlyDictionary<int, long> Q4() => inner.Q4();
    }
}
