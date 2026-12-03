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

## Our results

Copy these into sections 3 and 4. The raw files are in [results](results): `queries.csv`, `sizes.csv` and `sensitivity.csv`,
and the five figures are in [results/figures](results/figures).

**Setup**

- Data: NYC yellow taxi trips, January to December 2024. 41,169,720 trips read, 36,072,396 kept.
- Dropped rows (5,097,324), counted under the first rule that failed: missing value 4,091,232, passengers outside 1-9
  401,354, fare outside 0-1000 USD 603,898, pickup outside the file's month 416, vendor not 1 or 2 230, distance
  outside 0-500 miles 192, tip outside 0-1000 USD 2, payment type 0.
- Every column is a whole number: money in cents, distance in hundredths of a mile, pickup day as days since 1970.
- Sorted by vendor, payment type, pickup day. Chunks of 65,536 rows.
- Machine: Intel i9-14900HX, 31.7 GB RAM, Windows 11, .NET 10.0.403 SDK (the project targets .NET 8).
- Time is the first run and the median of 5 runs. We did not flush the OS cache, so the first run is not a true cold
  cache.
- All four configurations gave identical answers for Q1-Q4. The benchmark stops if they don't.

**Storage (bytes)**

| Column | Uncompressed | RLE |
|---|---|---|
| vendor | 144,291,788 | 8,828 |
| payment_type | 144,291,788 | 8,912 |
| pickup_day | 144,291,788 | 43,976 |
| passenger_count | 144,291,788 | 141,946,640 |
| distance | 144,291,788 | 428,867,168 |
| fare | 144,291,788 | 419,401,820 |
| tip | 144,291,788 | 351,365,072 |

Row store file: 1,010,027,092 bytes. RLE shrinks the three sorted columns to almost nothing but makes the four
columns without runs about 3x bigger, so those stay uncompressed in the compressed configurations.

**Bytes read**

| Query | Row store | Columns, uncompressed | Compressed (eager and direct) |
|---|---|---|---|
| Q1 | 1,010,027,092 | 288,583,576 | 144,300,700 |
| Q2 | 1,010,027,092 | 288,583,576 | 52,804 |
| Q3 | 1,010,027,092 | 432,875,364 | 288,592,488 |
| Q4 | 1,010,027,092 | 288,583,576 | 144,335,764 |

**Query time, median in ms**

| Query | Row store | Uncompressed | Eager | Direct | Direct vs eager |
|---|---|---|---|---|---|
| Q1 | 3,132 | 4,392 | 2,964 | 225 | 13x |
| Q2 | 307 | 287 | 177 | 36 | 4.9x |
| Q3 | 309 | 460 | 451 | 310 | 1.5x |
| Q4 | 1,714 | 1,870 | 1,392 | 54 | 26x |

**Sensitivity** (synthetic column, run length 1 to 1,000, 2 to 100,000 distinct values): running on RLE data directly is
about 30-38x faster than eager decompression at runs of 1,000, and about 1x when the data has no runs.

**What to say honestly**

- Direct beats eager by 1.5x to 26x. The paper reports about 3.3x for RLE. Ours is bigger on Q1 and Q4 because our
  eager baseline is slow, since it decompresses everything into arrays.
- Uncompressed columns are not faster than the row store on Q1 and Q4. Our GROUP BY handles blocks without runs one
  row at a time. So don't claim columns beat rows on time. The win is bytes read and compression.
- Q3 is the weak case. It reads the tip column, which has no runs, so direct only gains 1.5x.
- Bytes read for the column setups is the encoded size held in memory. Only the row store reads a real file.
- Only RLE and uncompressed are built. Dictionary and bit-vector are in the proposal but not delivered, so figure 5
  shows no distinct-value effect.
- We did not build a sort-order comparison.

## Who writes what

- Everyone: section 1, their own summary of the paper.
- Josshua: sections 2 to 5, from the work assigned in [OWNERSHIP.md](OWNERSHIP.md).
- Logan: the file format part of section 2, and a final read-through of the whole report and README.

## See also

- [README](../README.md) for status and run steps.
- [DEVELOPING.md](DEVELOPING.md) for how the code fits together.
