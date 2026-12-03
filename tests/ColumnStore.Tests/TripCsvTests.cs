using ColumnStore.Core.Queries;

namespace ColumnStore.Tests;

public sealed class TripCsvTests : IDisposable
{
    private const string Header = "vendor,payment_type,passenger_count,pickup_day,distance_hundredths,fare_cents,tip_cents";

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"trips-{Guid.NewGuid():N}.csv");

    public void Dispose()
    {
        if (File.Exists(_path))
        {
            File.Delete(_path);
        }
    }

    private TripData ReadLines(params string[] lines)
    {
        File.WriteAllLines(_path, lines);
        return TripCsv.Read(_path);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5000)]
    public void WriteThenRead_GivesTheSameTrips(int rows)
    {
        var data = TestTrips.Make(rows);
        TripCsv.Write(_path, data);

        var read = TripCsv.Read(_path);

        Assert.Equal(data.Vendor, read.Vendor);
        Assert.Equal(data.PaymentType, read.PaymentType);
        Assert.Equal(data.PassengerCount, read.PassengerCount);
        Assert.Equal(data.PickupDay, read.PickupDay);
        Assert.Equal(data.DistanceHundredths, read.DistanceHundredths);
        Assert.Equal(data.FareCents, read.FareCents);
        Assert.Equal(data.TipCents, read.TipCents);
    }

    [Fact]
    public void Read_IgnoresBlankLines()
    {
        var data = ReadLines(Header, "1,1,2,100,50,900,100", string.Empty, "1,1,2,101,60,800,0", string.Empty);

        Assert.Equal(2, data.RowCount);
    }

    [Fact]
    public void Read_RejectsWrongHeader()
    {
        Assert.Throws<InvalidDataException>(() => ReadLines("a,b,c", "1,1,1"));
    }

    [Theory]
    [InlineData("1,1,2,100,50,900")]
    [InlineData("1,1,2,100,50,900,100,7")]
    [InlineData("1,1,2,100,5.5,900,100")]
    [InlineData("1,1,two,100,50,900,100")]
    [InlineData("1,1,2,100,50,-900,100")]
    public void Read_RejectsBadRows(string row)
    {
        var error = Assert.Throws<InvalidDataException>(() => ReadLines(Header, row));

        Assert.Contains("Line 2", error.Message);
    }

    [Theory]
    [InlineData("2,1,2,100,5,5,5", "1,1,2,100,5,5,5")]
    [InlineData("1,2,2,100,5,5,5", "1,1,2,100,5,5,5")]
    [InlineData("1,1,2,100,5,5,5", "1,1,2,99,5,5,5")]
    public void Read_RejectsRowsThatAreNotSorted(string first, string second)
    {
        var error = Assert.Throws<InvalidDataException>(() => ReadLines(Header, first, second));

        Assert.Contains("sorted", error.Message);
    }

    [Fact]
    public void Read_AllowsAnyOrderBelowTheSortKeys()
    {
        var data = ReadLines(Header, "1,1,5,100,9,9,9", "1,1,2,100,1,1,1");

        Assert.Equal(2, data.RowCount);
    }

    [Fact]
    public void Read_RejectsEmptyFile()
    {
        File.WriteAllText(_path, string.Empty);

        Assert.Throws<InvalidDataException>(() => TripCsv.Read(_path));
    }

    [Fact]
    public void ReadColumn_ReadsValues()
    {
        File.WriteAllLines(_path, ["value", "3", "3", "7", string.Empty]);

        Assert.Equal([3, 3, 7], TripCsv.ReadColumn(_path));
    }

    [Theory]
    [InlineData("wrong", "1")]
    [InlineData("value", "x")]
    public void ReadColumn_RejectsBadInput(string header, string row)
    {
        File.WriteAllLines(_path, [header, row]);

        Assert.Throws<InvalidDataException>(() => TripCsv.ReadColumn(_path));
    }

    [Fact]
    public void ReadColumn_RejectsEmptyFile()
    {
        File.WriteAllText(_path, string.Empty);

        Assert.Throws<InvalidDataException>(() => TripCsv.ReadColumn(_path));
    }
}
