using ColumnStore.Core.Compression;
using ColumnStore.Core.Operators;
using ColumnStore.Core.Queries;

namespace ColumnStore.Bench;

public static class Sensitivity
{
    public const string Header = "rows,distinct,run_length,actual_run_length,encoding,bytes,operation,mode,median_ms";

    public static readonly int[] DefaultDistinct = [2, 10, 100, 1_000, 10_000, 100_000];

    public static readonly int[] DefaultRunLengths = [1, 10, 100, 1_000];

    public static IEnumerable<object[]> Run(int rows, int[] distinctValues, int[] runLengths, int runs)
    {
        foreach (var distinct in distinctValues)
        {
            foreach (var runLength in runLengths)
            {
                var values = SyntheticColumn.Make(rows, distinct, runLength);
                var actual = SyntheticColumn.AverageRunLength(values);
                foreach (IColumnEncoder encoder in new IColumnEncoder[] { new UncompressedEncoder(), new RleEncoder() })
                {
                    var chunks = Chunks(encoder, values);
                    var bytes = chunks.Sum(c => (long)c.Bytes.Length);
                    foreach (var (operation, eager, direct) in Operations())
                    {
                        foreach (var (mode, action) in new[] { ("eager", eager), ("direct", direct) })
                        {
                            var (_, median) = Timing.Measure(() => action(Read(encoder, chunks)), runs);
                            yield return [rows, distinct, runLength, actual, encoder.Kind.ToString().ToLowerInvariant(), bytes, operation, mode, median];
                        }
                    }
                }
            }
        }
    }

    private static (string Name, Func<List<ICompressionBlock>, object> Eager, Func<List<ICompressionBlock>, object> Direct)[] Operations() =>
    [
        ("sum", b => Aggregates.SumEager(b), b => Aggregates.SumDirect(b)),
        ("scan_equals_0", b => Scan.FilterEager(b, v => v == 0).Count, b => Scan.FilterDirect(b, v => v == 0).Count),
    ];

    private static List<(byte[] Bytes, int Start)> Chunks(IColumnEncoder encoder, int[] values)
    {
        var chunks = new List<(byte[], int)>();
        for (var start = 0; start < values.Length; start += ColumnConfiguration.DefaultChunkRows)
        {
            var rows = Math.Min(ColumnConfiguration.DefaultChunkRows, values.Length - start);
            chunks.Add((encoder.Encode(values.AsSpan(start, rows)), start));
        }

        return chunks;
    }

    private static List<ICompressionBlock> Read(IColumnEncoder encoder, List<(byte[] Bytes, int Start)> chunks) =>
        chunks.SelectMany(c => encoder.ReadBlocks(c.Bytes, c.Start)).ToList();
}
