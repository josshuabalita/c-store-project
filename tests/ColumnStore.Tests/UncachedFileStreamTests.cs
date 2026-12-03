using ColumnStore.Core.Storage;

namespace ColumnStore.Tests;

public sealed class UncachedFileStreamTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"uncached-{Guid.NewGuid():N}.bin");

    public void Dispose()
    {
        if (File.Exists(_path))
        {
            File.Delete(_path);
        }
    }

    private byte[] MakeFile(int size)
    {
        var bytes = new byte[size];
        new Random(5).NextBytes(bytes);
        File.WriteAllBytes(_path, bytes);
        return bytes;
    }

    [Fact]
    public void ReadsTheWholeFile_WhenTheSizeIsNotAMultipleOfASector()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var expected = MakeFile((3 << 20) + 123);
        using var stream = new UncachedFileStream(_path);
        var actual = new byte[expected.Length];

        stream.ReadExactly(actual);

        Assert.Equal(expected, actual);
        Assert.Equal(expected.Length, stream.Length);
        Assert.Equal(0, stream.Read(new byte[10], 0, 10));
    }

    [Fact]
    public void SeekThenRead_ReturnsTheBytesAtThatPlace()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var expected = MakeFile(50_000);
        using var stream = new UncachedFileStream(_path);
        var middle = new byte[700];

        stream.Seek(12_345, SeekOrigin.Begin);
        stream.ReadExactly(middle);
        stream.Seek(-100, SeekOrigin.End);
        var tail = new byte[100];
        stream.ReadExactly(tail);
        stream.Seek(-50, SeekOrigin.Current);
        var again = new byte[50];
        stream.ReadExactly(again);

        Assert.Equal(expected[12_345..13_045], middle);
        Assert.Equal(expected[^100..], tail);
        Assert.Equal(expected[^50..], again);
        Assert.Equal(expected.Length, stream.Position);
    }

    [Fact]
    public void IsReadOnly_AndRejectsABadPosition()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        MakeFile(100);
        using var stream = new UncachedFileStream(_path);

        Assert.True(stream.CanRead && stream.CanSeek && !stream.CanWrite);
        Assert.Throws<NotSupportedException>(() => stream.Write(new byte[1], 0, 1));
        Assert.Throws<NotSupportedException>(() => stream.SetLength(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.Position = -1);
        stream.Flush();
    }

    [Fact]
    public void ReportsTheFileHasEndedEarly_IfItShrinksAfterOpening()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        MakeFile(10_000);
        using var stream = new UncachedFileStream(_path);
        using (var shrink = new FileStream(_path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
        {
            shrink.SetLength(100);
        }

        Assert.Throws<EndOfStreamException>(() => stream.ReadExactly(new byte[10_000]));
    }

    [Fact]
    public void OtherPlatforms_AreToldItIsNotSupported()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        MakeFile(10);

        Assert.Throws<PlatformNotSupportedException>(() => new UncachedFileStream(_path));
    }
}
