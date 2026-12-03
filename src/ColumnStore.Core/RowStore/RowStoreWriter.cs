using System.Buffers.Binary;
using ColumnStore.Core.Queries;

namespace ColumnStore.Core.RowStore;

/// <summary>Writes trips as whole rows. Layout: row count, then 7 int32 per row in the order of TripData.</summary>
public static class RowStoreWriter
{
    public const int ColumnCount = 7;
    public const int RowBytes = ColumnCount * 4;
    public const int HeaderBytes = 4;

    private const int ChunkRows = 8192;

    public static void Write(string path, TripData data)
    {
        using var file = new FileStream(path, FileMode.Create, FileAccess.Write);
        var header = new byte[HeaderBytes];
        BinaryPrimitives.WriteInt32LittleEndian(header, data.RowCount);
        file.Write(header);

        var buffer = new byte[ChunkRows * RowBytes];
        for (var start = 0; start < data.RowCount; start += ChunkRows)
        {
            var rows = Math.Min(ChunkRows, data.RowCount - start);
            for (var r = 0; r < rows; r++)
            {
                var i = start + r;
                var offset = r * RowBytes;
                Put(buffer, offset, 0, data.Vendor[i]);
                Put(buffer, offset, 1, data.PaymentType[i]);
                Put(buffer, offset, 2, data.PassengerCount[i]);
                Put(buffer, offset, 3, data.PickupDay[i]);
                Put(buffer, offset, 4, data.DistanceHundredths[i]);
                Put(buffer, offset, 5, data.FareCents[i]);
                Put(buffer, offset, 6, data.TipCents[i]);
            }

            file.Write(buffer, 0, rows * RowBytes);
        }
    }

    private static void Put(byte[] buffer, int rowOffset, int column, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(rowOffset + (column * 4)), value);
}
