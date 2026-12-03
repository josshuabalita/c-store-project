using ColumnStore.Core.Storage;

namespace ColumnStore.Tests;

public sealed class CountingStreamTests
{
    private static CountingStream Open(int size) => new(new MemoryStream(new byte[size]));

    [Fact]
    public void Read_CountsBytesReturned()
    {
        using var stream = Open(100);
        var buffer = new byte[30];

        var total = stream.Read(buffer, 0, buffer.Length) + stream.Read(buffer, 0, buffer.Length);

        Assert.Equal(60, total);
        Assert.Equal(60, stream.BytesRead);
    }

    [Fact]
    public void Read_NearEndOfStream_CountsOnlyBytesActuallyRead()
    {
        using var stream = Open(10);
        var buffer = new byte[30];

        Assert.Equal(10, stream.Read(buffer, 0, buffer.Length));
        Assert.Equal(0, stream.Read(buffer, 0, buffer.Length));

        Assert.Equal(10, stream.BytesRead);
    }

    [Fact]
    public void Read_SpanOverload_IsCounted()
    {
        using var stream = Open(50);
        Span<byte> buffer = stackalloc byte[20];

        var n = stream.Read(buffer);

        Assert.Equal(20, n);
        Assert.Equal(20, stream.BytesRead);
    }

    [Fact]
    public void Seek_DoesNotCountAsRead()
    {
        using var stream = Open(100);

        stream.Seek(80, SeekOrigin.Begin);

        Assert.Equal(0, stream.BytesRead);
    }

    [Fact]
    public void Reset_ClearsTheCount()
    {
        using var stream = Open(100);
        var n = stream.Read(new byte[40], 0, 40);
        Assert.Equal(40, n);

        stream.Reset();

        Assert.Equal(0, stream.BytesRead);
    }
}
