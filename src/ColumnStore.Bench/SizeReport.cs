using ColumnStore.Core.Compression;
using ColumnStore.Core.Queries;
using ColumnStore.Core.RowStore;

namespace ColumnStore.Bench;

public static class SizeReport
{
    public const string Header = "scope,encoding,bytes";

    public static IReadOnlyList<object[]> Measure(TripData data, string rowStorePath)
    {
        RowStoreWriter.Write(rowStorePath, data);
        var rows = new List<object[]> { new object[] { "all columns", "row store", new FileInfo(rowStorePath).Length } };

        (string Name, int[] Values)[] columns =
        [
            ("vendor", data.Vendor),
            ("payment_type", data.PaymentType),
            ("passenger_count", data.PassengerCount),
            ("pickup_day", data.PickupDay),
            ("distance", data.DistanceHundredths),
            ("fare", data.FareCents),
            ("tip", data.TipCents),
        ];
        IColumnEncoder[] encoders = [new UncompressedEncoder(), new RleEncoder()];
        foreach (var (name, values) in columns)
        {
            foreach (var encoder in encoders)
            {
                rows.Add([name, encoder.Kind.ToString().ToLowerInvariant(), EncodedBytes(encoder, values)]);
            }
        }

        return rows;
    }

    public static long EncodedBytes(IColumnEncoder encoder, int[] values)
    {
        long total = 0;
        for (var start = 0; start < values.Length; start += ColumnConfiguration.DefaultChunkRows)
        {
            var rows = Math.Min(ColumnConfiguration.DefaultChunkRows, values.Length - start);
            total += encoder.Encode(values.AsSpan(start, rows)).Length;
        }

        return total;
    }
}
