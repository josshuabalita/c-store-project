using ColumnStore.Core.Compression;
using ColumnStore.Core.Operators;

namespace ColumnStore.Tests;

public sealed class SumAtTests
{
    private static IReadOnlyList<ICompressionBlock> Blocks(IColumnEncoder encoder, int[] values) =>
        encoder.ReadBlocks(encoder.Encode(values), 0);

    [Theory]
    [MemberData(nameof(TestDatasets.All), MemberType = typeof(TestDatasets))]
    public void Direct_MatchesEager_AndBruteForce(string dataset)
    {
        var values = TestDatasets.Get(dataset);
        var rows = Enumerable.Range(0, values.Length).Where(i => i % 3 != 1).ToArray();
        var positions = new ArrayPositionList(rows);
        var expected = rows.Sum(i => (long)values[i]);

        foreach (IColumnEncoder encoder in new IColumnEncoder[] { new RleEncoder(), new UncompressedEncoder() })
        {
            var blocks = Blocks(encoder, values);
            Assert.Equal(expected, SumAt.Eager(blocks, positions));
            Assert.Equal(expected, SumAt.Direct(blocks, positions));
        }
    }

    [Fact]
    public void NoPositions_SumsToZero()
    {
        var blocks = Blocks(new RleEncoder(), [1, 1, 2]);

        Assert.Equal(0, SumAt.Direct(blocks, new ArrayPositionList([])));
        Assert.Equal(0, SumAt.Eager(blocks, new ArrayPositionList([])));
    }

    [Fact]
    public void PositionBeyondColumn_Throws()
    {
        var blocks = Blocks(new RleEncoder(), [1, 1, 2]);
        var positions = new ArrayPositionList([1, 7]);

        Assert.Throws<ArgumentException>(() => SumAt.Direct(blocks, positions));
        Assert.Throws<ArgumentException>(() => SumAt.Eager(blocks, positions));
    }

    [Fact]
    public void Direct_OnOneValueBlock_NeverDecompresses()
    {
        var spy = new SpyBlock(value: 4, size: 1000);

        Assert.Equal(4 * 500, SumAt.Direct([spy], new ArrayPositionList(Enumerable.Range(0, 500).ToArray())));
        Assert.Equal(0, spy.DecompressCalls);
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
