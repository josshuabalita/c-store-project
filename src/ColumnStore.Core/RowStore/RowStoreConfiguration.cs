using System.Buffers.Binary;
using ColumnStore.Core.Queries;
using ColumnStore.Core.Storage;

namespace ColumnStore.Core.RowStore;

/// <summary>Configuration 1. Every query reads the whole file, because rows keep all columns together.</summary>
public sealed class RowStoreConfiguration(string path, bool bypassCache = false) : IQueryConfiguration
{
    private const int ChunkRows = 8192;

    private delegate void RowVisitor(int vendor, int paymentType, int passengers, int day, int distance, int fare, int tip);

    public string Name => "Row store";

    public long BytesRead { get; private set; }

    /// <summary>The same file, read straight from disk without the operating system file cache (Windows only).</summary>
    public RowStoreConfiguration WithColdReads() => new(path, bypassCache: true);

    public void ResetCounters() => BytesRead = 0;

    public IReadOnlyDictionary<int, (long TripCount, long FareCents)> Q1()
    {
        var result = new SortedDictionary<int, (long, long)>();
        ScanRows((_, payment, _, _, _, fare, _) =>
        {
            var (count, sum) = result.GetValueOrDefault(payment);
            result[payment] = (count + 1, sum + fare);
        });
        return result;
    }

    public long Q2(int vendorId, int firstDay, int lastDay)
    {
        long count = 0;
        ScanRows((vendor, _, _, day, _, _, _) =>
        {
            if (vendor == vendorId && day >= firstDay && day <= lastDay)
            {
                count++;
            }
        });
        return count;
    }

    public (long TipCents, long TripCount) Q3(int paymentType, int minPassengers)
    {
        long tips = 0;
        long count = 0;
        ScanRows((_, payment, passengers, _, _, _, tip) =>
        {
            if (payment == paymentType && passengers > minPassengers)
            {
                tips += tip;
                count++;
            }
        });
        return (tips, count);
    }

    public IReadOnlyDictionary<int, long> Q4()
    {
        var result = new SortedDictionary<int, long>();
        ScanRows((_, _, _, day, distance, _, _) =>
        {
            result[day] = result.GetValueOrDefault(day) + distance;
        });
        return result;
    }

    private void ScanRows(RowVisitor visit)
    {
        using var file = new CountingStream(bypassCache ? new UncachedFileStream(path) : new FileStream(path, FileMode.Open, FileAccess.Read));
        try
        {
            var header = new byte[RowStoreWriter.HeaderBytes];
            file.ReadExactly(header);
            var rows = BinaryPrimitives.ReadInt32LittleEndian(header);
            if (rows < 0 || file.Length != RowStoreWriter.HeaderBytes + ((long)rows * RowStoreWriter.RowBytes))
            {
                throw new InvalidDataException("Row store file length does not match its row count.");
            }

            var buffer = new byte[ChunkRows * RowStoreWriter.RowBytes];
            for (var done = 0; done < rows; done += ChunkRows)
            {
                var n = Math.Min(ChunkRows, rows - done);
                file.ReadExactly(buffer, 0, n * RowStoreWriter.RowBytes);
                for (var r = 0; r < n; r++)
                {
                    var o = r * RowStoreWriter.RowBytes;
                    visit(Get(buffer, o, 0), Get(buffer, o, 1), Get(buffer, o, 2), Get(buffer, o, 3), Get(buffer, o, 4), Get(buffer, o, 5), Get(buffer, o, 6));
                }
            }
        }
        finally
        {
            BytesRead += file.BytesRead;
        }
    }

    private static int Get(byte[] buffer, int rowOffset, int column) =>
        BinaryPrimitives.ReadInt32LittleEndian(buffer.AsSpan(rowOffset + (column * 4)));
}
