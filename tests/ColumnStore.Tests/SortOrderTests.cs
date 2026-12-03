using ColumnStore.Bench;

namespace ColumnStore.Tests;

public sealed class SortOrderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"sortorder-{Guid.NewGuid():N}");

    public SortOrderTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Sample_GivesTheSameRowsInTwoOrders()
    {
        var source = TestTrips.Make(5000);

        var (sorted, shuffled) = SortOrder.Sample(source, 2000);

        Assert.Equal(2000, sorted.RowCount);
        Assert.Equal(2000, shuffled.RowCount);
        Assert.Equal(sorted.FareCents.Sum(x => (long)x), shuffled.FareCents.Sum(x => (long)x));
        Assert.Equal(sorted.Vendor.OrderBy(x => x), shuffled.Vendor.OrderBy(x => x));
    }

    [Fact]
    public void Sample_SortedIsInOrder_AndShuffledIsNot()
    {
        var source = TestTrips.Make(3000);

        var (sorted, shuffled) = SortOrder.Sample(source, 3000);

        var keys = Enumerable.Range(0, sorted.RowCount).Select(i => (sorted.Vendor[i], sorted.PaymentType[i], sorted.PickupDay[i])).ToArray();
        Assert.Equal(keys.OrderBy(k => k.Item1).ThenBy(k => k.Item2).ThenBy(k => k.Item3), keys);
        Assert.NotEqual(sorted.PickupDay, shuffled.PickupDay);
    }

    [Fact]
    public void Sample_KeepsEveryRowTogether()
    {
        var source = TestTrips.Make(2000);

        var (_, shuffled) = SortOrder.Sample(source, 2000);

        var original = Enumerable.Range(0, source.RowCount).Select(i => (source.Vendor[i], source.FareCents[i], source.TipCents[i])).OrderBy(r => r);
        var mixed = Enumerable.Range(0, shuffled.RowCount).Select(i => (shuffled.Vendor[i], shuffled.FareCents[i], shuffled.TipCents[i])).OrderBy(r => r);
        Assert.Equal(original, mixed);
    }

    [Fact]
    public void Sample_AskingForMoreRowsThanExistGivesAllOfThem()
    {
        var (sorted, _) = SortOrder.Sample(TestTrips.Make(100), 5000);

        Assert.Equal(100, sorted.RowCount);
    }

    [Fact]
    public void Run_GivesRowsForBothOrders_AndSortedDataCompressesBetter()
    {
        var (queries, sizes) = SortOrder.Run(TestTrips.Make(20_000), 20_000, _dir, runs: 1);

        Assert.Equal(2 * 2 * 4, queries.Count);
        Assert.Equal(2 * 7 * 2, sizes.Count);
        long Rle(string ordering, string column) =>
            (long)sizes.Single(r => (string)r[0] == ordering && (string)r[1] == column && (string)r[2] == "rle")[3];
        Assert.True(Rle("sorted", "vendor") < Rle("shuffled", "vendor") / 10);
        Assert.True(Rle("sorted", "pickup_day") < Rle("shuffled", "pickup_day"));
    }

    [Fact]
    public void Run_ReadsFewerBytesFromSortedData()
    {
        var (queries, _) = SortOrder.Run(TestTrips.Make(20_000), 20_000, _dir, runs: 1);

        long Bytes(string ordering) =>
            queries.Where(r => (string)r[0] == ordering && (string)r[1] == "Columns, compressed, direct" && (string)r[2] == "Q2").Sum(r => (long)r[3]);
        Assert.True(Bytes("sorted") < Bytes("shuffled"));
    }
}
