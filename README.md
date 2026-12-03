# Compression-Aware Column Store

CPSC 4660, Group 5: Logan Buye, Ryan Thibault, Cole Mcritchie, Josshua Balita

We built a small column store in C# (.NET 8) from a research paper by Abadi, Madden and Ferreira (SIGMOD 2006), and
tested it on NYC taxi data. The question we test: is it faster to answer a query straight from shrunk data than to
unpack it first, and is that faster than a plain row store?

## The idea

Think of a spreadsheet of taxi trips with columns like fare, tip and payment type.

- Row store: the file is saved one trip at a time. To add up one column you still have to read every column.
- Column store: the file is saved one column at a time. To add up one column you only read that column.
- Compression: a column often repeats, like `5 5 5 5 5`. We can save it as "5, five times", which is much smaller.
  This way of shrinking is called RLE (run-length encoding).
- The trick in the paper: don't unpack the shrunk column to answer a question. "5, five times" adds up to 5 x 5
  straight away. That is faster than writing out all the 5s again.

The pictures in [docs/DIAGRAMS.md](docs/DIAGRAMS.md) show how a query runs. Look at those first.

## What is built

| What | Where |
|---|---|
| Blocks, RLE and uncompressed encoders | `src/ColumnStore.Core/Compression/` |
| Sum, count, scan, GROUP BY | `src/ColumnStore.Core/Operators/` |
| Column files on disk | `src/ColumnStore.Core/Storage/` |
| Row store | `src/ColumnStore.Core/RowStore/` |
| The four setups and Q1 to Q4 | `src/ColumnStore.Core/Queries/` |
| Benchmark | `src/ColumnStore.Bench/` |
| Data prep and plots | `python/` |
| Results and figures | [docs/results/](docs/results) |

We compare four setups on the same data: a row store, plain columns, shrunk columns that are unpacked first (eager),
and shrunk columns used as they are (direct). All four must give the same answers.

## The four queries

We run the same four questions on every setup.

| Query | The question | What it shows |
|---|---|---|
| Q1 | For each payment type, how many trips and how much total fare? | Grouping on a column with long repeats (payment type), plus adding up a column with no repeats (fare) |
| Q2 | How many trips did vendor 1 have in the first 30 days? | Two filters on columns with long repeats. It reads the least data of all four. |
| Q3 | For payment type 1 trips with more than 2 passengers, what is the total tip and the trip count? | A mix of a repeating column (payment type) and columns without repeats (passengers, tip). The weakest case for compression. |
| Q4 | For each pickup day, how much total distance? | Grouping on a column with long repeats (pickup day) and adding up distance |

In database words these are `GROUP BY` with `COUNT` and `SUM` (Q1, Q4) and `WHERE` filters with a count or a sum
(Q2, Q3). The code is in `src/ColumnStore.Core/Queries/`.

## Who does what

| Who | Task | Status |
|---|---|---|
| Josshua | Everything above, the cold-cache timings and the sorted vs random comparison | Done |
| Logan | Column files on disk (`Storage/ColumnWriter.cs`, `ColumnReader.cs`) and the final report | Partially Done |
| Cole | Dictionary encoder (`Compression/DictionaryEncoder.cs`, `DictionaryBlock.cs`) | To do |
| Ryan | Bit-vector encoder (`Compression/BitVector*.cs`, `BitstringPositionList.cs`, `Operators/BitVectorFilter.cs`) | To do |

Everyone writes their own summary of the paper for the report. See [docs/REPORT_GUIDE.md](docs/REPORT_GUIDE.md).

## Run it

You need the .NET 8 SDK or newer.

```powershell
dotnet build
dotnet test
dotnet run -c Release --project src/ColumnStore.Bench -- demo
```

The demo explains each step in plain words. By default it uses made-up trips. Two options:

- `--data data/trips.csv` uses a sample of the real taxi trips.
- `--pause` waits for Enter after each step, which is handy when presenting.

To get the real taxi data and run the full benchmark (needs python with pandas and pyarrow):

```powershell
python python/prep_taxi.py data/raw data/trips.csv
dotnet run -c Release --project src/ColumnStore.Bench -- trips data/trips.csv
dotnet run -c Release --project src/ColumnStore.Bench -- sortorder data/trips.csv
dotnet run -c Release --project src/ColumnStore.Bench -- sensitivity
python python/plot_results.py
```

The data and results folders are not committed. The monthly files come from the NYC TLC trip record data (yellow
taxi, 2024).

## How the code fits

- Every column holds whole numbers. Money is in cents and dates are days since 1970.
- A column is cut into chunks. An encoder shrinks a chunk, and can read it back as blocks.
- A block knows a few things about itself: is it all one value, is it sorted, does it cover every row in a range.
  The operators use that to skip the unpacking.
- Each operator has two modes. Eager unpacks, then works. Direct uses what the block knows. Both give the same answer.

## Adding an encoder (Cole and Ryan)

1. Write the encoder and block in `src/ColumnStore.Core/Compression/`. Copy `RleEncoder.cs`.
2. In `tests/ColumnStore.Tests/` add a class like `XyzEncoderContractTests : EncoderContractTests` that returns your
   encoder from `CreateEncoder`. That runs the shared checks.
3. Add your own tests. `RleEncoderTests.cs` is an example.
4. Run `.\scripts\check.ps1`.

Don't change these files unless everyone agrees: `ICompressionBlock.cs`, `IColumnEncoder.cs`, `IPositionList.cs`,
`ArrayPositionList.cs`, `IColumnWriter.cs`, `IColumnReader.cs`, `IQueryConfiguration.cs`.

## How we work

1. Make a branch: `git switch -c feature/topic`
2. Commit in small pieces.
3. Run `.\scripts\check.ps1` before you push. If the format check fails, run `dotnet format`.
4. Open a pull request that says `Closes #issue-number`. Josshua reviews and merges.
5. Don't commit data, CSVs or results.

## Docs

- [docs/DIAGRAMS.md](docs/DIAGRAMS.md): pictures of how it works
- [docs/REPORT_GUIDE.md](docs/REPORT_GUIDE.md): what goes in the report, and our results
