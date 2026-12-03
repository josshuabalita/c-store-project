using ColumnStore.Core.Compression;
using ColumnStore.Core.Storage;

namespace ColumnStore.Tests;

public sealed class ColumnFileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"colfile-{Guid.NewGuid():N}");

    public ColumnFileTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string PathFor(string name) => Path.Combine(_dir, name);

    private string Write(int[] values, IColumnEncoder encoder, int chunkSize)
    {
        var path = PathFor($"{Guid.NewGuid():N}.col");
        new ColumnWriter().Write(path, values, encoder, chunkSize);
        return path;
    }

    private static int[] Rebuild(IEnumerable<ICompressionBlock> blocks, int rows)
    {
        var values = new int[rows];
        foreach (var (position, value) in blocks.SelectMany(b => b.Iterate()))
        {
            values[position] = value;
        }

        return values;
    }

    private static readonly string[] _encoderNames = ["rle", "plain"];

    private static readonly int[] _chunkSizes = [1, 64, 1000, 65_536];

    public static IEnumerable<object[]> EncodersAndChunks() =>
        from dataset in TestDatasets.All().Select(d => (string)d[0])
        from encoder in _encoderNames
        from chunk in _chunkSizes
        select new object[] { dataset, encoder, chunk };

    private static IColumnEncoder Encoder(string name) => name == "rle" ? new RleEncoder() : new UncompressedEncoder();

    [Theory]
    [MemberData(nameof(EncodersAndChunks))]
    public void WriteThenRead_GivesBackTheSameValues(string dataset, string encoder, int chunkSize)
    {
        var values = TestDatasets.Get(dataset);
        if (chunkSize == 1 && values.Length > 5000)
        {
            return;
        }

        using var reader = new ColumnReader(Write(values, Encoder(encoder), chunkSize));

        Assert.Equal(values.Length, reader.RowCount);
        Assert.Equal(values, Rebuild(reader.ReadBlocks(), values.Length));
    }

    [Fact]
    public void ReadBlocks_StartsEachChunkAtTheRightPosition()
    {
        var values = Enumerable.Range(0, 2500).Select(i => i / 7).ToArray();
        using var reader = new ColumnReader(Write(values, new RleEncoder(), 1000));

        var blocks = reader.ReadBlocks().ToArray();

        Assert.Equal(Enumerable.Range(0, 2500), blocks.SelectMany(b => b.GetPositions()).OrderBy(p => p));
        Assert.Equal(2500, blocks.Sum(b => b.Size));
    }

    [Fact]
    public void BytesRead_CountsTheHeaderAndEveryChunkRead()
    {
        var path = Write(Enumerable.Range(0, 5000).ToArray(), new UncompressedEncoder(), 1000);
        using var reader = new ColumnReader(path);
        var afterOpen = reader.BytesRead;

        _ = reader.ReadBlocks().ToArray();

        Assert.Equal(16 + (5 * 4), afterOpen);
        Assert.Equal(new FileInfo(path).Length, reader.BytesRead);
    }

    [Fact]
    public void BytesRead_StopsGrowingWhenYouStopReading()
    {
        var path = Write(Enumerable.Range(0, 5000).ToArray(), new UncompressedEncoder(), 1000);
        using var reader = new ColumnReader(path);
        reader.ResetBytesRead();

        _ = reader.ReadBlocks().First();

        Assert.True(reader.BytesRead is > 0 and < 5000 * 4);
    }

    [Fact]
    public void ResetBytesRead_ClearsTheCount_AndReadBlocksCanRunAgain()
    {
        var values = Enumerable.Range(0, 3000).ToArray();
        using var reader = new ColumnReader(Write(values, new UncompressedEncoder(), 1000));
        _ = reader.ReadBlocks().ToArray();
        var first = reader.BytesRead;

        reader.ResetBytesRead();
        var again = Rebuild(reader.ReadBlocks(), values.Length);

        Assert.Equal(values, again);
        Assert.Equal(first - 16 - (3 * 4), reader.BytesRead);
    }

    [Fact]
    public void EmptyColumn_HasNoRowsAndNoBlocks()
    {
        using var reader = new ColumnReader(Write([], new RleEncoder(), 100));

        Assert.Equal(0, reader.RowCount);
        Assert.Empty(reader.ReadBlocks());
    }

    [Fact]
    public void Writer_RejectsAChunkSizeOfZero()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ColumnWriter().Write(PathFor("x.col"), [1, 2, 3], new RleEncoder(), 0));
    }

    [Fact]
    public void Reader_NeedsAnEncoderThatCanReadTheFile()
    {
        var path = Write([1, 2, 3], new RleEncoder(), 10);

        var error = Assert.Throws<InvalidDataException>(() => new ColumnReader(path, encoders: [new UncompressedEncoder()]));

        Assert.Contains("kind", error.Message);
    }

    [Fact]
    public void Reader_RejectsAFileThatIsCutShort()
    {
        var path = Write(Enumerable.Range(0, 3000).ToArray(), new UncompressedEncoder(), 1000);
        var bytes = File.ReadAllBytes(path);

        File.WriteAllBytes(path, bytes[..^10]);

        Assert.Throws<InvalidDataException>(() => new ColumnReader(path));
    }

    [Fact]
    public void Reader_RejectsAFileShorterThanItsHeader()
    {
        var path = PathFor("tiny.col");
        File.WriteAllBytes(path, [1, 2, 3]);

        Assert.Throws<InvalidDataException>(() => new ColumnReader(path));
    }

    [Fact]
    public void Reader_RejectsAFileShorterThanItsChunkTable()
    {
        var path = Write(Enumerable.Range(0, 3000).ToArray(), new UncompressedEncoder(), 1000);

        File.WriteAllBytes(path, File.ReadAllBytes(path)[..20]);

        Assert.Throws<InvalidDataException>(() => new ColumnReader(path));
    }

    [Theory]
    [InlineData(4, -1)]
    [InlineData(8, 0)]
    [InlineData(12, 99)]
    public void Reader_RejectsABadHeader(int offset, int value)
    {
        var path = Write(Enumerable.Range(0, 3000).ToArray(), new UncompressedEncoder(), 1000);
        var bytes = File.ReadAllBytes(path);
        BitConverter.GetBytes(value).CopyTo(bytes, offset);
        File.WriteAllBytes(path, bytes);

        Assert.Throws<InvalidDataException>(() => new ColumnReader(path));
    }

    [Fact]
    public void Reader_RejectsANegativeChunkLength()
    {
        var path = Write(Enumerable.Range(0, 3000).ToArray(), new UncompressedEncoder(), 1000);
        var bytes = File.ReadAllBytes(path);
        BitConverter.GetBytes(-5).CopyTo(bytes, 16);
        File.WriteAllBytes(path, bytes);

        Assert.Throws<InvalidDataException>(() => new ColumnReader(path));
    }

    [Fact]
    public void Reader_RejectsChunkLengthsThatDoNotAddUp()
    {
        var path = Write(Enumerable.Range(0, 3000).ToArray(), new UncompressedEncoder(), 1000);
        var bytes = File.ReadAllBytes(path);
        BitConverter.GetBytes(5).CopyTo(bytes, 16);
        File.WriteAllBytes(path, bytes);

        Assert.Throws<InvalidDataException>(() => new ColumnReader(path));
    }

    [Fact]
    public void Reader_CanReadWithoutTheFileCache()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var values = Enumerable.Range(0, 20_000).Select(i => i / 30).ToArray();
        using var reader = new ColumnReader(Write(values, new RleEncoder(), 4096), bypassCache: true);

        Assert.Equal(values, Rebuild(reader.ReadBlocks(), values.Length));
    }
}
