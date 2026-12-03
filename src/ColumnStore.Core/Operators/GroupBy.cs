using ColumnStore.Core.Compression;

namespace ColumnStore.Core.Operators;

/// <summary>
/// COUNT and SUM per key. Eager decompresses first, direct uses block properties. Same answer.
/// Blocks must be in position order and the key and value columns must cover the same rows.
/// </summary>
public static class GroupBy
{
    public static SortedDictionary<int, long> CountEager(IEnumerable<ICompressionBlock> keys)
    {
        var result = new SortedDictionary<int, long>();
        foreach (var key in Decompress(keys))
        {
            Add(result, key, 1);
        }

        return result;
    }

    public static SortedDictionary<int, long> CountDirect(IEnumerable<ICompressionBlock> keys)
    {
        var result = new SortedDictionary<int, long>();
        foreach (var block in keys)
        {
            if (block.IsOneValue)
            {
                Add(result, block.StartValue, block.Size);
                continue;
            }

            foreach (var key in block.AsArray())
            {
                Add(result, key, 1);
            }
        }

        return result;
    }

    public static SortedDictionary<int, long> SumEager(
        IEnumerable<ICompressionBlock> keys,
        IEnumerable<ICompressionBlock> values)
    {
        var keyArray = Decompress(keys);
        var valueArray = Decompress(values);
        if (keyArray.Length != valueArray.Length)
        {
            throw new ArgumentException("Key and value columns have different row counts.");
        }

        var result = new SortedDictionary<int, long>();
        for (var i = 0; i < keyArray.Length; i++)
        {
            Add(result, keyArray[i], valueArray[i]);
        }

        return result;
    }

    public static SortedDictionary<int, long> SumDirect(
        IEnumerable<ICompressionBlock> keys,
        IEnumerable<ICompressionBlock> values)
    {
        var result = new SortedDictionary<int, long>();
        var cursor = new ValueCursor(values);
        foreach (var block in keys)
        {
            if (block.IsOneValue && block.IsPosContiguous)
            {
                Add(result, block.StartValue, cursor.SumRange(block.StartPosition, block.EndPosition));
                continue;
            }

            foreach (var (position, key) in block.Iterate())
            {
                Add(result, key, cursor.ValueAt(position));
            }
        }

        return result;
    }

    private static void Add(SortedDictionary<int, long> result, int key, long amount)
    {
        result[key] = result.GetValueOrDefault(key) + amount;
    }

    private static int[] Decompress(IEnumerable<ICompressionBlock> blocks)
    {
        var list = blocks.ToList();
        var rows = list.Count == 0 ? 0 : list.Max(b => b.EndPosition) + 1;
        var result = new int[rows];
        foreach (var block in list)
        {
            var positions = block.GetPositions();
            var data = block.AsArray();
            for (var i = 0; i < data.Length; i++)
            {
                result[positions[i]] = data[i];
            }
        }

        return result;
    }

    private sealed class ValueCursor(IEnumerable<ICompressionBlock> values)
    {
        private readonly IEnumerator<ICompressionBlock> _blocks = values.GetEnumerator();
        private ICompressionBlock? _current;
        private int[]? _cache;

        public long SumRange(int start, int end)
        {
            long sum = 0;
            var position = start;
            while (position <= end)
            {
                var block = BlockAt(position);
                var last = Math.Min(end, block.EndPosition);
                if (block.IsOneValue)
                {
                    sum += (long)(last - position + 1) * block.StartValue;
                }
                else
                {
                    var data = Data(block);
                    for (var p = position; p <= last; p++)
                    {
                        sum += data[p - block.StartPosition];
                    }
                }

                position = last + 1;
            }

            return sum;
        }

        public int ValueAt(int position)
        {
            var block = BlockAt(position);
            return block.IsOneValue ? block.StartValue : Data(block)[position - block.StartPosition];
        }

        private ICompressionBlock BlockAt(int position)
        {
            while (_current is null || position > _current.EndPosition)
            {
                if (!_blocks.MoveNext())
                {
                    throw new ArgumentException("Value column has fewer rows than the key column.");
                }

                _current = _blocks.Current;
                _cache = null;
            }

            return _current;
        }

        private int[] Data(ICompressionBlock block) => _cache ??= block.AsArray();
    }
}
