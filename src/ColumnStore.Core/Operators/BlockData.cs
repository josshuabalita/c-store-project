using ColumnStore.Core.Compression;

namespace ColumnStore.Core.Operators;

internal static class BlockData
{
    public static int[] Decompress(IEnumerable<ICompressionBlock> blocks)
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
}
