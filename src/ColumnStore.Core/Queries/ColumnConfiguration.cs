using ColumnStore.Core.Compression;
using ColumnStore.Core.Operators;

namespace ColumnStore.Core.Queries;

/// <summary>
/// Configurations 2, 3 and 4. Each column is stored as encoded chunks and a query reads only the columns it needs.
/// BytesRead counts the encoded size of every column a query reads.
/// </summary>
public sealed class ColumnConfiguration : IQueryConfiguration
{
    public const int DefaultChunkRows = 65_536;

    private enum Col
    {
        Vendor,
        PaymentType,
        PassengerCount,
        PickupDay,
        Distance,
        Fare,
        Tip,
    }

    private readonly StoredColumn[] _columns;
    private readonly bool _direct;

    private ColumnConfiguration(string name, TripData data, bool compressed, bool direct, int chunkRows)
    {
        Name = name;
        _direct = direct;
        _columns =
        [
            Store(data.Vendor, compressed, chunkRows),
            Store(data.PaymentType, compressed, chunkRows),
            Store(data.PassengerCount, false, chunkRows),
            Store(data.PickupDay, compressed, chunkRows),
            Store(data.DistanceHundredths, false, chunkRows),
            Store(data.FareCents, false, chunkRows),
            Store(data.TipCents, false, chunkRows),
        ];
    }

    public string Name { get; }

    public long BytesRead { get; private set; }

    public static ColumnConfiguration Uncompressed(TripData data, int chunkRows = DefaultChunkRows) =>
        new("Columns, uncompressed", data, compressed: false, direct: true, chunkRows);

    public static ColumnConfiguration CompressedEager(TripData data, int chunkRows = DefaultChunkRows) =>
        new("Columns, compressed, eager", data, compressed: true, direct: false, chunkRows);

    public static ColumnConfiguration CompressedDirect(TripData data, int chunkRows = DefaultChunkRows) =>
        new("Columns, compressed, direct", data, compressed: true, direct: true, chunkRows);

    public void ResetCounters() => BytesRead = 0;

    public IReadOnlyDictionary<int, (long TripCount, long FareCents)> Q1()
    {
        var payment = Read(Col.PaymentType);
        var fare = Read(Col.Fare);
        var counts = _direct ? GroupBy.CountDirect(payment) : GroupBy.CountEager(payment);
        var sums = _direct ? GroupBy.SumDirect(payment, fare) : GroupBy.SumEager(payment, fare);
        return counts.ToDictionary(c => c.Key, c => (c.Value, sums[c.Key]));
    }

    public long Q2(int vendorId, int firstDay, int lastDay)
    {
        var vendors = Filter(Read(Col.Vendor), v => v == vendorId);
        var days = Filter(Read(Col.PickupDay), d => d >= firstDay && d <= lastDay);
        return vendors.Intersect(days).Count;
    }

    public (long TipCents, long TripCount) Q3(int paymentType, int minPassengers)
    {
        var payments = Filter(Read(Col.PaymentType), p => p == paymentType);
        var passengers = Filter(Read(Col.PassengerCount), n => n > minPassengers);
        var rows = payments.Intersect(passengers);
        var tips = Read(Col.Tip);
        return (_direct ? SumAt.Direct(tips, rows) : SumAt.Eager(tips, rows), rows.Count);
    }

    public IReadOnlyDictionary<int, long> Q4()
    {
        var day = Read(Col.PickupDay);
        var distance = Read(Col.Distance);
        return _direct ? GroupBy.SumDirect(day, distance) : GroupBy.SumEager(day, distance);
    }

    private static StoredColumn Store(int[] values, bool compress, int chunkRows) =>
        new(values, compress ? new RleEncoder() : new UncompressedEncoder(), chunkRows);

    private List<ICompressionBlock> Read(Col column)
    {
        var stored = _columns[(int)column];
        BytesRead += stored.EncodedBytes;
        return stored.ReadBlocks();
    }

    private IPositionList Filter(List<ICompressionBlock> blocks, Func<int, bool> predicate) =>
        _direct ? Scan.FilterDirect(blocks, predicate) : Scan.FilterEager(blocks, predicate);

    private sealed class StoredColumn
    {
        private readonly IColumnEncoder _encoder;
        private readonly List<(byte[] Bytes, int Start)> _chunks = [];

        public StoredColumn(int[] values, IColumnEncoder encoder, int chunkRows)
        {
            _encoder = encoder;
            for (var start = 0; start < values.Length; start += chunkRows)
            {
                var rows = Math.Min(chunkRows, values.Length - start);
                var bytes = encoder.Encode(values.AsSpan(start, rows));
                _chunks.Add((bytes, start));
                EncodedBytes += bytes.Length;
            }
        }

        public long EncodedBytes { get; }

        public List<ICompressionBlock> ReadBlocks() =>
            _chunks.SelectMany(c => _encoder.ReadBlocks(c.Bytes, c.Start)).ToList();
    }
}
