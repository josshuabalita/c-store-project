# Who owns which files

One task, one owner. If you need a change in a file someone else owns, ask in their issue instead of editing it.

Updated Dec 3 to fit the time left before the Dec 4 deadline. The tasks everything else depends on sit with Logan and
Josshua, and Logan's share is kept small so he can focus on the final documentation. The two encoders that matter least
are extras, open to Ryan and Cole.

## Must have (the system and Q1 to Q4 do not work without these)

| Task | Owner | Files (in `src/ColumnStore.Core/` unless noted) |
|---|---|---|
| Column file writer and reader | Logan | `Storage/` (writer and reader) |
| Bytes-read counter, scan with a predicate | Josshua | `Storage/` (byte counter), `Operators/Scan.cs` |
| COUNT and SUM with GROUP BY (needed for Q1 and Q4) | Josshua | `Operators/GroupBy.cs` |
| Row store baseline | Josshua | `RowStore/` |
| Four configurations and the equivalence test | Josshua | `Queries/` |
| Data prep, synthetic generator, benchmark driver, plots | Josshua | `python/`, `src/ColumnStore.Bench/` |

## Fallback (Josshua)

If Logan's column writer and reader are not merged in time, Josshua builds a simple version behind the same
`IColumnWriter` and `IColumnReader` interfaces, for example one plain file per column. The benchmarks still run, and
the report says storage was simplified. Switch only if the writer and reader have not arrived by the end of Dec 3.

## Extras (open to Ryan and Cole)

| Task | Owner | Files | Needed for |
|---|---|---|---|
| Dictionary encoder | Cole | `Compression/Dictionary*.cs` | Dictionary results and the PULocationID column |
| Bit-vector encoder and filter | Ryan | `Compression/BitVector*.cs`, `Compression/BitstringPositionList.cs`, `Operators/BitVectorFilter.cs` | Bit-vector results (the paper's 10x claim) |

These are not needed for the system or Q1 to Q4 to work. Follow [DEVELOPING.md](DEVELOPING.md) and open a pull request
by the end of Dec 3 so it can be included in the benchmarks. If an extra is not merged by then, it is not built, and the
report says so and compares only the schemes we built (RLE and uncompressed).

Tests belong to whoever owns the code they test.

## Shared files

Everyone agreed on these, so don't change them without all of us approving.

- `Compression/ICompressionBlock.cs`, `Compression/IColumnEncoder.cs`
- `Operators/IPositionList.cs`, `Operators/ArrayPositionList.cs`
- `Storage/IColumnWriter.cs`, `Storage/IColumnReader.cs`
- `Queries/IQueryConfiguration.cs`
- `tests/ColumnStore.Tests/EncoderContractTests.cs` and `TestDatasets.cs`

`RleEncoder`, `UncompressedEncoder` and `Aggregates` are finished and have no owner.

## Dependencies

- Josshua's scan returns an `IPositionList`. Use `ArrayPositionList`; it is enough for Q2 and Q3 without bit-vectors.
- Josshua builds the scan, the bytes-read counter and the four configurations on top of Logan's column files. Until
  they are merged, code against the interfaces and the RLE and uncompressed encoders.

## See also

- [README](../README.md): the short version of this table and the run steps.
- [DIAGRAMS.md](DIAGRAMS.md): where each owner's part sits in the system.
- [DEVELOPING.md](DEVELOPING.md): how to add an encoder (needed for the extras).
- [REPORT_GUIDE.md](REPORT_GUIDE.md): which report section each owner's work feeds.
