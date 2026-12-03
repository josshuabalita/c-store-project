using ColumnStore.Core.Compression;
using ColumnStore.Core.Operators;

namespace ColumnStore.Tests;

public sealed class GroupByTests
{
    private static IReadOnlyList<ICompressionBlock> Blocks(IColumnEncoder encoder, int[] values) =>
        encoder.ReadBlocks(encoder.Encode(values), 0);

    private static IEnumerable<IColumnEncoder> Encoders() => [new RleEncoder(), new UncompressedEncoder()];

    private static SortedDictionary<int, long> Expected(int[] keys, int[] values)
    {
        var result = new SortedDictionary<int, long>();
        for (var i = 0; i < keys.Length; i++)
        {
            result[keys[i]] = result.GetValueOrDefault(keys[i]) + values[i];
        }

        return result;
    }

    [Theory]
    [MemberData(nameof(TestDatasets.All), MemberType = typeof(TestDatasets))]
    public void Count_DirectMatchesEager(string dataset)
    {
        var keys = TestDatasets.Get(dataset);
        var expected = Expected(keys, Enumerable.Repeat(1, keys.Length).ToArray());

        foreach (var encoder in Encoders())
        {
            var blocks = Blocks(encoder, keys);
            Assert.Equal(expected, GroupBy.CountEager(blocks));
            Assert.Equal(expected, GroupBy.CountDirect(blocks));
        }
    }

    [Theory]
    [MemberData(nameof(TestDatasets.All), MemberType = typeof(TestDatasets))]
    public void Sum_DirectMatchesEager_WithDifferentEncodersForKeysAndValues(string dataset)
    {
        var keys = TestDatasets.Get(dataset);
        var values = keys.Select((_, i) => i % 7).ToArray();
        var expected = Expected(keys, values);

        foreach (var keyEncoder in Encoders())
        {
            foreach (var valueEncoder in Encoders())
            {
                var keyBlocks = Blocks(keyEncoder, keys);
                var valueBlocks = Blocks(valueEncoder, values);
                Assert.Equal(expected, GroupBy.SumEager(keyBlocks, valueBlocks));
                Assert.Equal(expected, GroupBy.SumDirect(keyBlocks, valueBlocks));
            }
        }
    }

    [Fact]
    public void Sum_RunsThatDoNotLineUp_AreSplitCorrectly()
    {
        var keys = new[] { 1, 1, 1, 1, 2, 2, 2, 2 };
        var values = new[] { 5, 5, 5, 9, 9, 3, 3, 3 };

        var result = GroupBy.SumDirect(Blocks(new RleEncoder(), keys), Blocks(new RleEncoder(), values));

        Assert.Equal(new SortedDictionary<int, long> { [1] = 24, [2] = 18 }, result);
    }

    [Fact]
    public void CountDirect_OnOneValueBlock_NeverDecompresses()
    {
        var spy = new SpyBlock(value: 4, size: 1000);

        Assert.Equal(1000, GroupBy.CountDirect([spy])[4]);
        Assert.Equal(0, spy.DecompressCalls);
    }

    [Fact]
    public void SumDirect_OnOneValueBlocks_NeverDecompresses()
    {
        var keys = new SpyBlock(value: 4, size: 1000);
        var values = new SpyBlock(value: 3, size: 1000);

        Assert.Equal(3000, GroupBy.SumDirect([keys], [values])[4]);
        Assert.Equal(0, keys.DecompressCalls + values.DecompressCalls);
    }

    [Fact]
    public void Sum_ValueColumnShorterThanKeys_Throws()
    {
        var keys = Blocks(new RleEncoder(), [1, 1, 1]);
        var values = Blocks(new RleEncoder(), [5, 5]);

        Assert.Throws<ArgumentException>(() => GroupBy.SumDirect(keys, values));
        Assert.Throws<ArgumentException>(() => GroupBy.SumEager(keys, values));
    }

    [Fact]
    public void EmptyColumns_GiveEmptyResult()
    {
        Assert.Empty(GroupBy.CountDirect([]));
        Assert.Empty(GroupBy.SumDirect([], []));
        Assert.Empty(GroupBy.SumEager([], []));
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
