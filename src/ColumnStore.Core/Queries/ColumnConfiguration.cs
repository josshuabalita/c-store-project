using ColumnStore.Core.Compression;
using ColumnStore.Core.Operators;
using ColumnStore.Core.Storage;

namespace ColumnStore.Core.Queries;

/// <summary>
/// Configurations 2, 3 and 4. Each column is written to its own file, and a query opens only the files it needs.
/// BytesRead counts the bytes actually read from those files.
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

    private readonly string[] _paths;
    private readonly bool _direct;
    private readonly bool _bypassCache;

    private ColumnConfiguration(string name, string folder, TripData data, bool compressed, bool direct, int chunkRows)
    {
        Name = name;
        _direct = direct;
        Directory.CreateDirectory(folder);
        var writer = new ColumnWriter();
        _paths = new string[7];
        Save(writer, folder, Col.Vendor, data.Vendor, compressed, chunkRows);
        Save(writer, folder, Col.PaymentType, data.PaymentType, compressed, chunkRows);
        Save(writer, folder, Col.PassengerCount, data.PassengerCount, false, chunkRows);
        Save(writer, folder, Col.PickupDay, data.PickupDay, compressed, chunkRows);
        Save(writer, folder, Col.Distance, data.DistanceHundredths, false, chunkRows);
        Save(writer, folder, Col.Fare, data.FareCents, false, chunkRows);
        Save(writer, folder, Col.Tip, data.TipCents, false, chunkRows);
    }

    private ColumnConfiguration(ColumnConfiguration other, bool bypassCache)
    {
        Name = other.Name;
        _paths = other._paths;
        _direct = other._direct;
        _bypassCache = bypassCache;
    }

    public string Name { get; }

    public long BytesRead { get; private set; }

    /// <summary>Writes the column files into a new folder under <paramref name="directory"/>.</summary>
    public static ColumnConfiguration Uncompressed(TripData data, string directory, int chunkRows = DefaultChunkRows) =>
        new("Columns, uncompressed", Path.Combine(directory, "uncompressed"), data, compressed: false, direct: true, chunkRows);

    public static ColumnConfiguration CompressedEager(TripData data, string directory, int chunkRows = DefaultChunkRows) =>
        new("Columns, compressed, eager", Path.Combine(directory, "compressed-eager"), data, compressed: true, direct: false, chunkRows);

    public static ColumnConfiguration CompressedDirect(TripData data, string directory, int chunkRows = DefaultChunkRows) =>
        new("Columns, compressed, direct", Path.Combine(directory, "compressed-direct"), data, compressed: true, direct: true, chunkRows);

    /// <summary>The same files, read straight from disk without the operating system file cache (Windows only).</summary>
    public ColumnConfiguration WithColdReads() => new(this, bypassCache: true);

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

    private void Save(ColumnWriter writer, string folder, Col column, int[] values, bool compress, int chunkRows)
    {
        var path = Path.Combine(folder, $"{column.ToString().ToLowerInvariant()}.col");
        writer.Write(path, values, compress ? new RleEncoder() : new UncompressedEncoder(), chunkRows);
        _paths[(int)column] = path;
    }

    private List<ICompressionBlock> Read(Col column)
    {
        using var reader = new ColumnReader(_paths[(int)column], _bypassCache);
        var blocks = reader.ReadBlocks().ToList();
        BytesRead += reader.BytesRead;
        return blocks;
    }

    private IPositionList Filter(List<ICompressionBlock> blocks, Func<int, bool> predicate) =>
        _direct ? Scan.FilterDirect(blocks, predicate) : Scan.FilterEager(blocks, predicate);
}
