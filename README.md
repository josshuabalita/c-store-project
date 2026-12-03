# Compression-Aware Column Store

CPSC 4660 · Group 5 · Logan Buye, Ryan Thibault, Cole Mcritchie, Josshua Balita

A column store written from scratch in C# (.NET 8), based on Abadi, Madden and Ferreira (SIGMOD 2006). We test it on
NYC taxi data and check one claim: **queries run faster directly on compressed data than after decompressing it, and
faster than a row store.**

## The idea

- A **row store** keeps each trip together, so a query reads every column even if it needs one.
- A **column store** keeps each column on its own, so a query reads only the columns it needs.
- **Compression** shrinks a column. **Run-length encoding (RLE)** turns `5 5 5 5 5` into "5, five times".
- **Operating on compressed data** means answering a query from the shrunk form. A sum over `5, five times` is
  `5 x 5`, with no unpacking.

Pictures of how a query runs are in [docs/DIAGRAMS.md](docs/DIAGRAMS.md). Start there.

## What is built

| Part | Where |
|---|---|
| Block interface, RLE and uncompressed encoders | `src/ColumnStore.Core/Compression/` |
| Sum, count, scan, GROUP BY | `src/ColumnStore.Core/Operators/` |
| Column files on disk (writer, reader, bytes-read counter, cold reads) | `src/ColumnStore.Core/Storage/` |
| Row store | `src/ColumnStore.Core/RowStore/` |
| The four configurations (Q1 to Q4) | `src/ColumnStore.Core/Queries/` |
| Benchmark driver | `src/ColumnStore.Bench/` |
| Data prep, synthetic data, plots | `python/` |
| Results, tables and figures | [docs/results/](docs/results) |

The four configurations are: row store, uncompressed columns, compressed columns with eager decompression, and
compressed columns operating directly. All four must give the same answers.

## Who does what

| Who | Task | Status |
|---|---|---|
| Josshua | Everything above, the cold-cache timings and the sorted vs random comparison | Done |
| Josshua and Logan | Column files on disk (`Storage/ColumnWriter.cs`, `ColumnReader.cs`) | Done |
| Logan | The final report | To do |
| Cole | Dictionary encoder (`Compression/DictionaryEncoder.cs`, `DictionaryBlock.cs`) | To do |
| Ryan | Bit-vector encoder (`Compression/BitVector*.cs`, `BitstringPositionList.cs`, `Operators/BitVectorFilter.cs`) | To do |

Everyone writes their own summary of the paper for report section 1. See [docs/REPORT_GUIDE.md](docs/REPORT_GUIDE.md).

## Run it

```powershell
dotnet build
dotnet test
dotnet run -c Release --project src/ColumnStore.Bench -- demo    # made-up trips
```

Needs the .NET 8 SDK or newer. To run on the real taxi data:

```powershell
python python/prep_taxi.py data/raw data/trips.csv               # needs pandas and pyarrow
dotnet run -c Release --project src/ColumnStore.Bench -- trips data/trips.csv       # Q1-Q4, warm and cold
dotnet run -c Release --project src/ColumnStore.Bench -- sortorder data/trips.csv    # sorted vs random order
dotnet run -c Release --project src/ColumnStore.Bench -- sensitivity
python python/plot_results.py                                    # six figures in results/figures
```

Data and results are never committed.

## How the code fits together

- Every column is an `int32`. Money is in cents, dates are days since 1970, categories are ids.
- A column is cut into chunks. An **encoder** turns a chunk into bytes, and reads the bytes back as **blocks**.
- A block says whether it is one value, sorted and contiguous. Operators use that to skip decompression.
- Each operator has two modes: eager (decompress, then compute) and direct (use the block properties). Both must give
  the same answer.

## Adding an encoder (Cole and Ryan)

1. Write the encoder and block in `src/ColumnStore.Core/Compression/`. `RleEncoder.cs` is the example to copy.
2. In `tests/ColumnStore.Tests/` add `public sealed class XyzEncoderContractTests : EncoderContractTests` and return
   your encoder from `CreateEncoder`. That runs the shared checks for free.
3. Add tests for your own format and shortcuts. `RleEncoderTests.cs` shows how.
4. Run `.\scripts\check.ps1`.

These files are shared and change only if everyone agrees: `ICompressionBlock.cs`, `IColumnEncoder.cs`,
`IPositionList.cs`, `ArrayPositionList.cs`, `IColumnWriter.cs`, `IColumnReader.cs`, `IQueryConfiguration.cs`.

## How to work

1. Make a branch: `git switch -c feature/topic`
2. Build it in small commits.
3. Run `.\scripts\check.ps1` before you push. It checks format, build, tests and coverage. If the format step fails,
   run `dotnet format`.
4. Open a pull request that says `Closes #issue-number`. Josshua reviews and merges.
5. Never commit data, CSVs or results.

## Docs

| File | What it is for |
|---|---|
| [docs/DIAGRAMS.md](docs/DIAGRAMS.md) | How the system works, as pictures |
| [docs/REPORT_GUIDE.md](docs/REPORT_GUIDE.md) | What goes in the report, plus our results |
