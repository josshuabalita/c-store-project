# Compression-Aware Column Store

CPSC 4660 · Group 5 · Logan Buye, Ryan Thibault, Cole Mcritchie, Josshua Balita

A column store written from scratch in C# (.NET 8), based on Abadi, Madden and Ferreira (SIGMOD 2006). We test it on
NYC taxi data and check one claim: **queries run faster directly on compressed data than after decompressing it, and
faster than a row store.**

## Where we are

| Date | What |
|---|---|
| Dec 3 | Roles updated, see [Who does what](#who-does-what) |
| **Dec 4** | Report and code due |
| Dec 8 | Demo |

**Built:** the block interface, RLE and uncompressed encoders, sum and count, shared tests.
**Still to build:** column files on disk, scan, GROUP BY, row store, the four configurations, data prep, benchmark driver
and plots. Dictionary and bit-vector are extras.

To see how the pieces fit, start with the pictures in [docs/DIAGRAMS.md](docs/DIAGRAMS.md).

## Who does what

Each task is a GitHub issue with one owner. Roles were changed on Dec 3, see [docs/OWNERSHIP.md](docs/OWNERSHIP.md).

| Owner | Builds | Priority |
|---|---|---|
| Logan | Column file writer and reader, then the final documentation | Must have |
| Josshua | Bytes-read counter, scan, GROUP BY, row store, four configurations, data prep, benchmark driver, plots | Must have |
| Josshua | Dictionary encoder, bit-vector encoder and filter | Extra, last minute |
| Ryan, Cole | Not assigned for now. They can take an extra if they tell Josshua first | - |

Everyone writes their own **summary** of the paper (report section 1). Josshua writes sections 2 to 5 from the work
above, and Logan checks the final documentation. See [docs/REPORT_GUIDE.md](docs/REPORT_GUIDE.md).

If we do not build an extra, the report says so and compares only the schemes that exist.

**Already done:** RLE and uncompressed encoders, sum and count, shared tests. Copy their style.

**Which files you may edit:** [docs/OWNERSHIP.md](docs/OWNERSHIP.md). If you need a change in someone else's file,
ask them in their issue.

## How to work

1. Pick your issue and make a branch: `git switch -c yourname/topic`
2. Build it in small commits.
3. Run `.\scripts\check.ps1` before you push. If the format step fails, run `dotnet format`.
4. Open a pull request that says `Closes #issue-number`. Tests must pass and Josshua reviews and merges.
5. Never commit data, CSVs or results.

## Run it

```powershell
dotnet build
dotnet test
dotnet run --project src/ColumnStore.Bench -- 100    # smoke run
```

Needs the .NET 8 SDK or newer.

## More

| File | What it is for |
|---|---|
| [docs/DIAGRAMS.md](docs/DIAGRAMS.md) | How the system works, as pictures. Read first |
| [docs/OWNERSHIP.md](docs/OWNERSHIP.md) | Who owns which files, the fallback and the extras |
| [docs/DEVELOPING.md](docs/DEVELOPING.md) | How the code fits together and how to add an encoder |
| [docs/REPORT_GUIDE.md](docs/REPORT_GUIDE.md) | What goes in the report |
