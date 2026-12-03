using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ColumnStore.Core.Storage;

/// <summary>
/// A read-only file stream that skips the Windows file cache, so every read goes to the disk. Used for cold-cache
/// timings. Windows only, because it needs sector-aligned reads.
/// </summary>
public sealed class UncachedFileStream : Stream
{
    private const int Sector = 4096;
    private const int BufferBytes = 1 << 20;
    private const FileOptions NoBuffering = (FileOptions)0x20000000;

    private readonly SafeFileHandle _handle;
    private readonly byte[] _buffer = GC.AllocateUninitializedArray<byte>(BufferBytes + Sector, pinned: true);
    private readonly int _offset;
    private readonly long _length;
    private long _position;
    private long _bufferStart;
    private int _bufferLength;

    public UncachedFileStream(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Reading without the file cache is only supported on Windows.");
        }

        _handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, NoBuffering);
        _length = RandomAccess.GetLength(_handle);
        var address = (long)Marshal.UnsafeAddrOfPinnedArrayElement(_buffer, 0);
        _offset = (int)((Sector - (address % Sector)) % Sector);
        _bufferStart = -1;
    }

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => false;

    public override long Length => _length;

    public override long Position
    {
        get => _position;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _position = value;
        }
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var total = 0;
        while (total < buffer.Length && _position < _length)
        {
            if (_position < _bufferStart || _position >= _bufferStart + _bufferLength)
            {
                Fill();
            }

            var start = (int)(_position - _bufferStart);
            var n = Math.Min(_bufferLength - start, buffer.Length - total);
            _buffer.AsSpan(_offset + start, n).CopyTo(buffer[total..]);
            _position += n;
            total += n;
        }

        return total;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        Position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            _ => _length + offset,
        };
        return _position;
    }

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _handle.Dispose();
        }

        base.Dispose(disposing);
    }

    private void Fill()
    {
        _bufferStart = _position / Sector * Sector;
        _bufferLength = RandomAccess.Read(_handle, _buffer.AsSpan(_offset, BufferBytes), _bufferStart);
        if (_bufferLength <= _position - _bufferStart)
        {
            throw new EndOfStreamException("The file ended before its recorded length.");
        }
    }
}
