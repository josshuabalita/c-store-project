using ColumnStore.Core.Compression;

namespace ColumnStore.Core.Operators;

/// <summary>Finds the rows whose value matches a predicate. Eager decompresses first, direct uses block properties.</summary>
public static class Scan
{
    public static IPositionList FilterEager(IEnumerable<ICompressionBlock> blocks, Func<int, bool> predicate)
    {
        var result = new List<int>();
        foreach (var block in blocks)
        {
            var values = block.AsArray();
            var positions = block.GetPositions();
            for (var i = 0; i < values.Length; i++)
            {
                if (predicate(values[i]))
                {
                    result.Add(positions[i]);
                }
            }
        }

        return new ArrayPositionList(result.ToArray());
    }

    public static IPositionList FilterDirect(IEnumerable<ICompressionBlock> blocks, Func<int, bool> predicate)
    {
        var result = new List<int>();
        foreach (var block in blocks)
        {
            if (block.IsOneValue)
            {
                if (predicate(block.StartValue))
                {
                    result.AddRange(block.IsPosContiguous
                        ? Enumerable.Range(block.StartPosition, block.Size)
                        : block.GetPositions());
                }

                continue;
            }

            foreach (var (position, value) in block.Iterate())
            {
                if (predicate(value))
                {
                    result.Add(position);
                }
            }
        }

        return new ArrayPositionList(result.ToArray());
    }
}
