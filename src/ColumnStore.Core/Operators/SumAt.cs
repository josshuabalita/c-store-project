using ColumnStore.Core.Compression;

namespace ColumnStore.Core.Operators;

/// <summary>Sum of a column at the given row positions. Eager decompresses first, direct uses block properties.</summary>
public static class SumAt
{
    public static long Eager(IEnumerable<ICompressionBlock> blocks, IPositionList positions)
    {
        var data = BlockData.Decompress(blocks);
        long sum = 0;
        foreach (var position in positions.ToArray())
        {
            if (position >= data.Length)
            {
                throw new ArgumentException("Position is beyond the end of the column.");
            }

            sum += data[position];
        }

        return sum;
    }

    public static long Direct(IEnumerable<ICompressionBlock> blocks, IPositionList positions)
    {
        var wanted = positions.ToArray();
        var next = 0;
        long sum = 0;
        foreach (var block in blocks)
        {
            if (next == wanted.Length)
            {
                break;
            }

            if (block.IsOneValue)
            {
                var hits = 0;
                while (next < wanted.Length && wanted[next] <= block.EndPosition)
                {
                    hits++;
                    next++;
                }

                sum += (long)hits * block.StartValue;
                continue;
            }

            int[]? data = null;
            while (next < wanted.Length && wanted[next] <= block.EndPosition)
            {
                data ??= block.AsArray();
                sum += data[wanted[next] - block.StartPosition];
                next++;
            }
        }

        if (next < wanted.Length)
        {
            throw new ArgumentException("Position is beyond the end of the column.");
        }

        return sum;
    }
}
