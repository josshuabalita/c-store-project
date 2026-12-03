using ColumnStore.Core.Queries;
using ColumnStore.Core.RowStore;

namespace ColumnStore.Tests;

public sealed class ConfigurationEquivalenceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"equiv-{Guid.NewGuid():N}");

    public ConfigurationEquivalenceTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string RowStorePath => Path.Combine(_dir, "rows.bin");

    private IQueryConfiguration[] All(TripData data, int chunkRows)
    {
        RowStoreWriter.Write(RowStorePath, data);
        return
        [
            new RowStoreConfiguration(RowStorePath),
            ColumnConfiguration.Uncompressed(data, _dir, chunkRows),
            ColumnConfiguration.CompressedEager(data, _dir, chunkRows),
            ColumnConfiguration.CompressedDirect(data, _dir, chunkRows),
        ];
    }

    [Theory]
    [InlineData(0, 1000)]
    [InlineData(1, 1000)]
    [InlineData(999, 1000)]
    [InlineData(1000, 1000)]
    [InlineData(25_000, 1000)]
    [InlineData(25_000, 65_536)]
    public void AllFourConfigurations_ReturnIdenticalAnswers(int rows, int chunkRows)
    {
        var configs = All(TestTrips.Make(rows), chunkRows);

        Same(configs, c => c.Q1().OrderBy(p => p.Key).ToArray());
        Same(configs, c => c.Q4().OrderBy(p => p.Key).ToArray());
        foreach (var (vendor, first, last) in new[] { (1, 0, 30), (2, 5, 20), (1, 10, 10), (3, 0, 30), (2, 20, 5) })
        {
            Same(configs, c => c.Q2(vendor, first, last));
        }

        foreach (var (payment, min) in new[] { (1, 0), (2, 2), (4, 5), (9, 1) })
        {
            Same(configs, c => c.Q3(payment, min));
        }
    }

    [Fact]
    public void Answers_MatchBruteForce()
    {
        var data = TestTrips.Make(5000);
        var all = Enumerable.Range(0, data.RowCount).ToArray();
        var configs = All(data, 1000);
        var expectedQ3 = all.Where(i => data.PaymentType[i] == 2 && data.PassengerCount[i] > 2).ToArray();

        foreach (var config in configs)
        {
            Assert.Equal(all.Count(i => data.Vendor[i] == 1 && data.PickupDay[i] is >= 3 and <= 9), config.Q2(1, 3, 9));
            Assert.Equal((expectedQ3.Sum(i => (long)data.TipCents[i]), (long)expectedQ3.Length), config.Q3(2, 2));
        }
    }

    [Fact]
    public void BytesRead_FallsFromRowStoreToColumnsToCompressedColumns()
    {
        var configs = All(TestTrips.Make(50_000), ColumnConfiguration.DefaultChunkRows);
        var (rowStore, plain, eager, direct) = (configs[0], configs[1], configs[2], configs[3]);

        foreach (var config in configs)
        {
            config.Q2(1, 0, 30);
        }

        Assert.True(rowStore.BytesRead > plain.BytesRead);
        Assert.True(plain.BytesRead > eager.BytesRead);
        Assert.Equal(eager.BytesRead, direct.BytesRead);
    }

    [Fact]
    public void BytesRead_IsTheSizeOfTheColumnFilesTheQueryOpened()
    {
        var plain = ColumnConfiguration.Uncompressed(TestTrips.Make(30_000), _dir, 1000);

        plain.Q4();

        var folder = Path.Combine(_dir, "uncompressed");
        var expected = new FileInfo(Path.Combine(folder, "pickupday.col")).Length + new FileInfo(Path.Combine(folder, "distance.col")).Length;
        Assert.Equal(expected, plain.BytesRead);
    }

    [Fact]
    public void ColdReads_ReturnTheSameAnswersAndTheSameBytes()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var data = TestTrips.Make(30_000);
        var rowStore = new RowStoreConfiguration(RowStorePath);
        RowStoreWriter.Write(RowStorePath, data);
        var direct = ColumnConfiguration.CompressedDirect(data, _dir, 1000);
        var cold = new IQueryConfiguration[] { rowStore.WithColdReads(), direct.WithColdReads() };
        var warm = new IQueryConfiguration[] { rowStore, direct };

        for (var i = 0; i < warm.Length; i++)
        {
            Assert.Equal(warm[i].Q1().OrderBy(p => p.Key), cold[i].Q1().OrderBy(p => p.Key));
            Assert.Equal(warm[i].Q3(1, 2), cold[i].Q3(1, 2));
            Assert.Equal(warm[i].BytesRead, cold[i].BytesRead);
        }
    }

    [Fact]
    public void ResetCounters_ClearsEveryConfiguration()
    {
        var configs = All(TestTrips.Make(100), 1000);

        foreach (var config in configs)
        {
            config.Q4();
            config.ResetCounters();
            Assert.Equal(0, config.BytesRead);
        }
    }

    private static void Same<T>(IQueryConfiguration[] configs, Func<IQueryConfiguration, T> query)
    {
        var expected = query(configs[0]);
        foreach (var config in configs.Skip(1))
        {
            Assert.Equal(expected, query(config));
        }
    }
}
