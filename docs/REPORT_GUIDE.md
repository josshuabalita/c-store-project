# Report guide

4 to 5 pages. Check with the instructor whether it is one report per person or one per group.

The report covers what we actually built. [OWNERSHIP.md](OWNERSHIP.md) lists what is a must-have and what is an extra.
If dictionary or bit-vector is not built, say so and compare only RLE and uncompressed against the row store.

| # | Section | Pages | Content |
|---|---|---|---|
| 1 | Summary | 0.5 | Your own words: row vs column store, compression, running queries on compressed data, block properties |
| 2 | Implementation | 1.25 | File format, encoders, filters, GROUP BY, row store, benchmark driver, plus the block diagram (reuse the pictures in [DIAGRAMS.md](DIAGRAMS.md)) |
| 3 | Evaluation strategy | 0.5 | Four configurations, Q1-Q4, metrics, dataset, cold vs warm cache |
| 4 | Results and analysis | 1.5 | Figures, and a comparison with the paper's 3x, 4x and 10x |
| 5 | Conclusions | 0.5 | What held up, what didn't, and why |
| 6 | Code | - | The repo, tagged before Dec 4, with build and run steps in the README |

## Figures

1. Storage size per column and scheme.
2. Bytes read per query, four configurations.
3. Query time per query, cold and warm.
4. Speedup of "operate on compressed" over "eager decompression".
5. Best scheme as run length (1 to 1,000) and distinct values (2 to 100,000) change.

## Things to state

- Row count, months loaded, cleaning rules.
- CPU, RAM, disk, OS, .NET version.
- Time is the median of 5 runs. Say how the cold cache was made.
- That all four configurations gave identical answers.
- Anything that disagrees with the paper, with an explanation. That is a good result too.

## Paper numbers (section 6.2, runs of 1,000)

Speedup of direct execution over eager decompression: RLE about 3.3x, bit-vector about 10.3x, dictionary about 3.9x
for group-by-self and 1.1x otherwise. Runs and few values favour RLE, no runs favours dictionary, and bit-vector only
wins under about 50 distinct values.

## Who writes what

- Everyone: section 1, their own summary of the paper.
- Josshua: sections 2 to 5, from the work assigned in [OWNERSHIP.md](OWNERSHIP.md).
- Logan: the file format part of section 2, and a final read-through of the whole report and README.

## See also

- [README](../README.md) for status and run steps.
- [DEVELOPING.md](DEVELOPING.md) for how the code fits together.
