# Who owns which files

One file, one owner. If you need a change in a file someone else owns, ask in their issue instead of editing it.
Tests belong to whoever owns the code they test.

## Must have

Paths are under `src/ColumnStore.Core/` unless noted.

| Owner | Files | Status |
|---|---|---|
| Josshua | `Storage/CountingStream.cs` | done |
| Josshua | `Operators/Scan.cs`, `Operators/GroupBy.cs` | done |
| Josshua | `RowStore/` | done |
| Josshua | `Queries/` (the four configurations) | done |
| Josshua | `src/ColumnStore.Bench/`, `python/` (data prep, benchmark driver) | done |
| Josshua | `python/plot_results.py` | done |
| Logan | `Storage/ColumnWriter.cs`, `Storage/ColumnReader.cs` | to do |

Logan's storage goes in last. The queries are built first on columns held in memory, and the file reader is swapped in
underneath. If it is not ready, Josshua builds a plain one-file-per-column version behind the same interfaces, and the
report says storage was simplified.

## Extras

Not needed for the system or Q1 to Q4 to work. Follow [DEVELOPING.md](DEVELOPING.md).

| Owner | Files |
|---|---|
| Cole (dictionary) | `Compression/Dictionary*.cs` |
| Ryan (bit-vector) | `Compression/BitVector*.cs`, `Compression/BitstringPositionList.cs`, `Operators/BitVectorFilter.cs` |

An extra that is not merged is not built. The report says so and compares only RLE and uncompressed.

## Shared files

Agreed by everyone. Change one only if all of us approve.

- `Compression/ICompressionBlock.cs`, `Compression/IColumnEncoder.cs`
- `Operators/IPositionList.cs`, `Operators/ArrayPositionList.cs`
- `Storage/IColumnWriter.cs`, `Storage/IColumnReader.cs`
- `Queries/IQueryConfiguration.cs`
- `tests/ColumnStore.Tests/EncoderContractTests.cs` and `TestDatasets.cs`

`RleEncoder`, `UncompressedEncoder` and `Aggregates` are finished and have no owner.

## See also

- [README](../README.md)
- [DIAGRAMS.md](DIAGRAMS.md)
- [DEVELOPING.md](DEVELOPING.md)
- [REPORT_GUIDE.md](REPORT_GUIDE.md)
