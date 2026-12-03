using ColumnStore.Core.Compression;
using ColumnStore.Core.Operators;

namespace ColumnStore.Tests;

public sealed class ScanTests
{
    private static IReadOnlyList<ICompressionBlock> Blocks(IColumnEncoder encoder, int[] values) =>
        encoder.ReadBlocks(encoder.Encode(values), 0);

    [Theory]
    [MemberData(nameof(TestDatasets.All), MemberType = typeof(TestDatasets))]
    public void Direct_MatchesEager_OnEveryDatasetAndEncoder(string dataset)
    {
        var values = TestDatasets.Get(dataset);
        Func<int, bool> predicate = v => v % 3 == 0;

        foreach (IColumnEncoder encoder in new IColumnEncoder[] { new RleEncoder(), new UncompressedEncoder() })
        {
            var blocks = Blocks(encoder, values);
            var expected = Enumerable.Range(0, values.Length).Where(i => predicate(values[i])).ToArray();

            Assert.Equal(expected, Scan.FilterEager(blocks, predicate).ToArray());
            Assert.Equal(expected, Scan.FilterDirect(blocks, predicate).ToArray());
        }
    }

    [Fact]
    public void Filter_ReturnsPositionsOfMatchingRows()
    {
        var blocks = Blocks(new RleEncoder(), [2, 2, 2, 1, 1, 2, 2]);

        Assert.Equal([0, 1, 2, 5, 6], Scan.FilterDirect(blocks, v => v == 2).ToArray());
    }

    [Fact]
    public void Filter_NoMatch_ReturnsEmptyList()
    {
        var blocks = Blocks(new RleEncoder(), [1, 1, 2]);

        Assert.Equal(0, Scan.FilterDirect(blocks, v => v == 9).Count);
    }

    [Fact]
    public void Direct_OnOneValueBlock_NeverDecompresses()
    {
        var spy = new SpyBlock(value: 5, size: 1000);

        Assert.Equal(1000, Scan.FilterDirect([spy], v => v == 5).Count);
        Assert.Equal(0, Scan.FilterDirect([spy], v => v == 6).Count);
        Assert.Equal(0, spy.DecompressCalls);
    }

    [Fact]
    public void Eager_AlwaysDecompresses()
    {
        var spy = new SpyBlock(value: 5, size: 10);

        Scan.FilterEager([spy], v => v == 5);

        Assert.True(spy.DecompressCalls > 0);
    }

    private sealed class SpyBlock(int value, int size) : ICompressionBlock
    {
        public int DecompressCalls { get; private set; }

        public bool IsOneValue => true;

        public bool IsValueSorted => true;

        public bool IsPosContiguous => true;

        public int Size => size;

        public int StartPosition => 0;

        public int EndPosition => size - 1;

        public int StartValue => value;

        public int[] AsArray()
        {
            DecompressCalls++;
            return Enumerable.Repeat(value, size).ToArray();
        }

        public int[] GetPositions()
        {
            DecompressCalls++;
            return Enumerable.Range(0, size).ToArray();
        }

        public IEnumerable<(int Position, int Value)> Iterate()
        {
            DecompressCalls++;
            return Enumerable.Range(0, size).Select(i => (i, value));
        }
    }
}
