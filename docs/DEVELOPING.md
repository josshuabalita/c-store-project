# Developer notes

## How it fits together

- Every column is an `int32`. Money is in cents, dates are days since 1970, categories are ids.
- A column is stored in chunks. `IColumnEncoder.Encode` turns a chunk into bytes, and `ReadBlocks` turns the bytes
  back into `ICompressionBlock`s.
- A block says whether it is one value, sorted, and contiguous. Operators use that to skip decompression. For example
  a SUM over a one-value block is `Size * StartValue`. Otherwise they call `AsArray` or `Iterate`.
- Each operator has two modes: eager (decompress, then compute) and direct (use the block properties). Both must give
  the same answer.

## Adding an encoder

Only the extras in [OWNERSHIP.md](OWNERSHIP.md) need this (dictionary and bit-vector). The block flow is drawn in
[DIAGRAMS.md](DIAGRAMS.md).

1. Write your encoder and block in `src/ColumnStore.Core/Compression/`. Look at `RleEncoder` for an example.
2. In `tests/ColumnStore.Tests/` add `public sealed class XyzEncoderContractTests : EncoderContractTests` and return
   your encoder from `CreateEncoder`. That runs the shared checks for free.
3. Add tests for your own format and shortcuts. `RleEncoderTests.SumDirect_OnOneValueBlock_NeverDecompresses` shows
   how to check that a shortcut really skips decompression.
4. Run `.\scripts\check.ps1`.

## Checks

`check.ps1` runs the format check, a build with warnings as errors, the tests, and a coverage check (85% on
`ColumnStore.Core`). GitHub runs the same thing on every push and pull request.

## See also

- [README](../README.md) for the build and run steps.
- [OWNERSHIP.md](OWNERSHIP.md) for who owns which files, and which interfaces are shared and frozen.
- [REPORT_GUIDE.md](REPORT_GUIDE.md) for what the report must say about the implementation.
