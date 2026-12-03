using ColumnStore.Bench;

namespace ColumnStore.Tests;

public sealed class DemoTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"demo-{Guid.NewGuid():N}");

    public DemoTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Bar_ScalesToTheLargestValue_AndNeverVanishes()
    {
        Assert.Equal(10, DemoFormat.Bar(100, 100, 10).Length);
        Assert.Equal(5, DemoFormat.Bar(50, 100, 10).Length);
        Assert.Equal(1, DemoFormat.Bar(1, 100_000, 10).Length);
        Assert.Equal(string.Empty, DemoFormat.Bar(0, 100, 10));
        Assert.Equal(string.Empty, DemoFormat.Bar(5, 0, 10));
    }

    [Theory]
    [InlineData(12L, "12 bytes")]
    [InlineData(2048L, "2 KB")]
    [InlineData(5L * 1024 * 1024, "5 MB")]
    [InlineData(3L * 1024 * 1024 * 1024, "3 GB")]
    public void Bytes_UsesTheRightUnit(long bytes, string expected)
    {
        Assert.Equal(expected, DemoFormat.Bytes(bytes));
    }

    [Fact]
    public void Millis_Times_AndDollars_ReadNaturally()
    {
        Assert.Equal("12.5 ms", DemoFormat.Millis(12.5));
        Assert.Equal("1.5 s", DemoFormat.Millis(1500));
        Assert.Equal("4x", DemoFormat.Times(8, 2));
        Assert.Equal("1,000x", DemoFormat.Times(1000, 1));
        Assert.Equal("many times", DemoFormat.Times(5, 0));
        Assert.Equal("$12.34", DemoFormat.Dollars(1234));
    }

    [Fact]
    public void Run_ExplainsEveryStep_AndSavesTheCsvFiles()
    {
        var output = new StringWriter();

        Demo.Run(output, pause: null, TestTrips.Make(5000), "made-up taxi trips", Path.Combine(_dir, "work"), Path.Combine(_dir, "out"), runs: 1, sampleRows: 3000);

        var text = output.ToString();
        for (var step = 1; step <= 6; step++)
        {
            Assert.Contains($"Step {step} of 6", text);
        }

        Assert.Contains("identical answers", text);
        Assert.Contains("Shrunk, used directly", text);
        Assert.True(File.Exists(Path.Combine(_dir, "out", "queries.csv")));
        Assert.True(File.Exists(Path.Combine(_dir, "out", "sortorder.csv")));
    }

    [Fact]
    public void Run_WaitsForEnterBetweenSteps_WhenPausing()
    {
        var output = new StringWriter();
        var enters = new StringReader(string.Concat(Enumerable.Repeat("\n", 5)));

        Demo.Run(output, enters, TestTrips.Make(2000), "made-up taxi trips", Path.Combine(_dir, "work"), Path.Combine(_dir, "out"), runs: 1, sampleRows: 1000);

        Assert.Equal(5, output.ToString().Split("press Enter").Length - 1);
        Assert.Null(enters.ReadLine());
    }
}
