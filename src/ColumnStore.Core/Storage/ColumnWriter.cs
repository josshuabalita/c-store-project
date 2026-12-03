using System.Buffers.Binary;
using ColumnStore.Core.Compression;

namespace ColumnStore.Core.Storage;

/// <summary>
/// Writes one column to one file. Layout: encoding kind, row count, chunk size and chunk count (4 bytes each), then the
/// length of every chunk (4 bytes each), then the encoded chunks one after another.
/// </summary>
public sealed class ColumnWriter : IColumnWriter
{
    internal const int HeaderBytes = 16;

    public void Write(string path, ReadOnlySpan<int> values, IColumnEncoder encoder, int chunkSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunkSize);

        var chunks = new List<byte[]>();
        for (var start = 0; start < values.Length; start += chunkSize)
        {
            chunks.Add(encoder.Encode(values.Slice(start, Math.Min(chunkSize, values.Length - start))));
        }

        var table = new byte[HeaderBytes + (chunks.Count * 4)];
        BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(0), (int)encoder.Kind);
        BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(4), values.Length);
        BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(8), chunkSize);
        BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(12), chunks.Count);
        for (var i = 0; i < chunks.Count; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(HeaderBytes + (i * 4)), chunks[i].Length);
        }

        using var file = new FileStream(path, FileMode.Create, FileAccess.Write);
        file.Write(table);
        foreach (var chunk in chunks)
        {
            file.Write(chunk);
        }
    }
}
