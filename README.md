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

## Who did what

| Who | Work |
|---|---|
| Josshua | The engine, benchmark, data scripts, plots, demo, cold-cache timings and the sorted vs random comparison |
| Logan | Column files on disk and the final report |

Dictionary and bit-vector encoding were in our proposal but are not built. The comparison is RLE against uncompressed.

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

To run the full benchmark on the real data, download the 12 monthly yellow taxi Parquet files for 2024 from the NYC TLC
trip record data into `data/raw`. Python needs pandas, pyarrow and matplotlib.

```powershell
pip install pandas pyarrow matplotlib
python python/prep_taxi.py data/raw data/trips.csv
dotnet run -c Release --project src/ColumnStore.Bench -- trips data/trips.csv
dotnet run -c Release --project src/ColumnStore.Bench -- sortorder data/trips.csv --rows 2000000
dotnet run -c Release --project src/ColumnStore.Bench -- sensitivity
python python/plot_results.py
```

The output goes to `results/`. The demo writes there too, so run it before the benchmark or give it `--out demo-results`.
The data and results folders are not committed. The results we quote are in [docs/results/](docs/results).

## How the code fits

- Every column holds whole numbers. Money is in cents and dates are days since 1970.
- A column is cut into chunks. An encoder shrinks a chunk, and can read it back as blocks.
- A block knows a few things about itself: is it all one value, is it sorted, does it cover every row in a range.
  The operators use that to skip the unpacking.
- Each operator has two modes. Eager unpacks, then works. Direct uses what the block knows. Both give the same answer.

## Checks

`.\scripts\check.ps1` runs the same format check, build, tests and coverage gate as CI.

## Docs

- [docs/DIAGRAMS.md](docs/DIAGRAMS.md): pictures of how it works
- [docs/RESULTS.md](docs/RESULTS.md): our results and figures
