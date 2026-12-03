using ColumnStore.Core.Queries;
using ColumnStore.Core.RowStore;

namespace ColumnStore.Tests;

public sealed class RowStoreTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"rowstore-{Guid.NewGuid():N}.bin");

    public void Dispose()
    {
        if (File.Exists(_path))
        {
            File.Delete(_path);
        }
    }

    private RowStoreConfiguration Build(TripData data)
    {
        RowStoreWriter.Write(_path, data);
        return new RowStoreConfiguration(_path);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(8192)]
    [InlineData(20_000)]
    public void Queries_MatchBruteForce(int rows)
    {
        var data = TestTrips.Make(rows);
        var store = Build(data);
        var all = Enumerable.Range(0, rows).ToArray();

        var q1 = all.GroupBy(i => data.PaymentType[i]).ToDictionary(g => g.Key, g => ((long)g.Count(), g.Sum(i => (long)data.FareCents[i])));
        Assert.Equal(q1, store.Q1().ToDictionary(p => p.Key, p => p.Value));

        Assert.Equal(all.Count(i => data.Vendor[i] == 2 && data.PickupDay[i] >= 5 && data.PickupDay[i] <= 20), store.Q2(2, 5, 20));

        var q3 = all.Where(i => data.PaymentType[i] == 1 && data.PassengerCount[i] > 2).ToArray();
        Assert.Equal((q3.Sum(i => (long)data.TipCents[i]), (long)q3.Length), store.Q3(1, 2));

        var q4 = all.GroupBy(i => data.PickupDay[i]).ToDictionary(g => g.Key, g => g.Sum(i => (long)data.DistanceHundredths[i]));
        Assert.Equal(q4, store.Q4().ToDictionary(p => p.Key, p => p.Value));
    }

    [Fact]
    public void EveryQuery_ReadsTheWholeFile()
    {
        var store = Build(TestTrips.Make(5000));
        var fileSize = new FileInfo(_path).Length;

        store.Q1();
        Assert.Equal(fileSize, store.BytesRead);

        store.Q2(1, 0, 10);
        store.Q3(1, 2);
        store.Q4();
        Assert.Equal(4 * fileSize, store.BytesRead);
    }

    [Fact]
    public void ResetCounters_ClearsBytesRead()
    {
        var store = Build(TestTrips.Make(100));
        store.Q1();

        store.ResetCounters();

        Assert.Equal(0, store.BytesRead);
    }

    [Fact]
    public void TruncatedFile_Throws()
    {
        var store = Build(TestTrips.Make(100));
        using (var file = new FileStream(_path, FileMode.Open))
        {
            file.SetLength(file.Length - 5);
        }

        Assert.Throws<InvalidDataException>(() => store.Q1());
    }

    [Fact]
    public void TripData_RejectsColumnsOfDifferentLength()
    {
        Assert.Throws<ArgumentException>(() => new TripData([1], [1], [1], [1], [1], [1], [1, 2]));
    }
}
