using System.Buffers.Binary;
using ColumnStore.Core.Compression;

namespace ColumnStore.Core.Storage;

/// <summary>
/// Reads a column file written by <see cref="ColumnWriter"/>. Opening it reads the header and chunk lengths, and
/// <see cref="ReadBlocks"/> then reads one chunk at a time. BytesRead counts every byte taken from the file.
/// </summary>
public sealed class ColumnReader : IColumnReader
{
    private readonly CountingStream _file;
    private readonly IColumnEncoder _encoder;
    private readonly int _chunkSize;
    private readonly int[] _lengths;
    private readonly long _dataStart;

    /// <summary>Opens the file. Pass the encoders that may have written it, or none to use RLE and uncompressed.</summary>
    /// <param name="path">The column file.</param>
    /// <param name="bypassCache">Read straight from disk, skipping the operating system file cache (Windows only).</param>
    /// <param name="encoders">The encoders that can read this file.</param>
    public ColumnReader(string path, bool bypassCache = false, IEnumerable<IColumnEncoder>? encoders = null)
    {
        _file = new CountingStream(bypassCache ? new UncachedFileStream(path) : new FileStream(path, FileMode.Open, FileAccess.Read));
        try
        {
            var header = new byte[ColumnWriter.HeaderBytes];
            _file.ReadExactly(header);
            var kind = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(0));
            RowCount = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
            _chunkSize = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(8));
            var chunkCount = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(12));

            _encoder = (encoders ?? [new RleEncoder(), new UncompressedEncoder()]).FirstOrDefault(e => (int)e.Kind == kind)
                ?? throw new InvalidDataException($"No encoder can read encoding kind {kind}.");
            if (RowCount < 0 || _chunkSize <= 0 || chunkCount != ((long)RowCount + _chunkSize - 1) / _chunkSize)
            {
                throw new InvalidDataException("Column file header is not valid.");
            }

            _dataStart = ColumnWriter.HeaderBytes + (4L * chunkCount);
            if (_file.Length < _dataStart)
            {
                throw new InvalidDataException("Column file is shorter than its chunk table.");
            }

            var table = new byte[chunkCount * 4];
            _file.ReadExactly(table);
            _lengths = new int[chunkCount];
            long total = 0;
            for (var i = 0; i < chunkCount; i++)
            {
                _lengths[i] = BinaryPrimitives.ReadInt32LittleEndian(table.AsSpan(i * 4));
                total += _lengths[i];
                if (_lengths[i] < 0)
                {
                    throw new InvalidDataException("Column file has a negative chunk length.");
                }
            }

            if (_dataStart + total != _file.Length)
            {
                throw new InvalidDataException("Column file length does not match its chunk lengths.");
            }
        }
        catch (EndOfStreamException)
        {
            _file.Dispose();
            throw new InvalidDataException("Column file is cut short.");
        }
        catch
        {
            _file.Dispose();
            throw;
        }
    }

    public int RowCount { get; }

    public long BytesRead => _file.BytesRead;

    public void ResetBytesRead() => _file.Reset();

    /// <summary>All blocks in position order. Each chunk is read when the loop reaches it. Run one pass at a time.</summary>
    public IEnumerable<ICompressionBlock> ReadBlocks()
    {
        _file.Position = _dataStart;
        for (var i = 0; i < _lengths.Length; i++)
        {
            var bytes = new byte[_lengths[i]];
            _file.ReadExactly(bytes);
            foreach (var block in _encoder.ReadBlocks(bytes, i * _chunkSize))
            {
                yield return block;
            }
        }
    }

    public void Dispose() => _file.Dispose();
}
