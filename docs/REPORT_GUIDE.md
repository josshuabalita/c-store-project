# Report guide

The report is 4 to 5 pages.

Write about what we actually built. The [README](../README.md) says what is done. If dictionary or bit-vector is not
built, say so, and compare only RLE and uncompressed against the row store.

| # | Section | Pages | Content |
|---|---|---|---|
| 1 | Summary | 0.5 | In your own words: row vs column store, compression, running queries on compressed data, block properties |
| 2 | Implementation | 1.25 | File format, encoders, filters, GROUP BY, row store, benchmark, and the pictures from [DIAGRAMS.md](DIAGRAMS.md) |
| 3 | Evaluation strategy | 0.5 | Four configurations, Q1-Q4, metrics, dataset, cold vs warm cache |
| 4 | Results and analysis | 1.5 | Figures, and a comparison with the paper's numbers |
| 5 | Conclusions | 0.5 | What held up, what didn't, and why |
| 6 | Code | - | The repo. Build and run steps are in the README |

## Figures

The six figures from the real run (36,072,396 trips). The PNG files are in [results/figures](results/figures).

**1. Storage size per column and scheme.** RLE shrinks the three sorted columns to almost nothing, and makes the other four bigger.

![Figure 1](results/figures/fig1_storage_size.png)

**2. Bytes read per query, four configurations.** Compressed columns read far less than the row store. Q2 reads 57 KB.

![Figure 2](results/figures/fig2_bytes_read.png)

**3. Query time per query, warm and cold.** Bars are warm medians and dots are cold runs.

![Figure 3](results/figures/fig3_query_time.png)

**4. Speedup of "operate on compressed" over "eager decompression".** Synthetic data, as run length grows.

![Figure 4](results/figures/fig4_speedup.png)

**5. Best scheme as run length (1 to 1,000) and distinct values (2 to 100,000) change.** Only RLE against uncompressed, because dictionary and bit-vector were not built.

![Figure 5](results/figures/fig5_best_scheme.png)

**6. Sorted against random row order.** RLE size and query time on a 2,000,000-trip sample.

![Figure 6](results/figures/fig6_sort_order.png)

## The demo

This is what the class demo shows. Run `dotnet run -c Release --project src/ColumnStore.Bench -- demo --data data/trips.csv --pause`
(steps are in the [README](../README.md)). The pictures below are the terminal output from that command, drawn as
images. They are not screen captures. The demo uses a 1,000,000-trip sample, so its numbers are smaller than the full
36M run in the figures above. Use these for the demo slide and the full-run figures for the results section.

**Step 1. The trips.** The first five rows of the real data, sorted by vendor, payment type and day.

![Demo step 1](images/demo-step-1.png)

**Step 2. Saving the trips and how much each column shrinks.**

![Demo step 2](images/demo-step-2.png)

**Step 3. The same four questions asked four ways.** Shorter bars are better.

![Demo step 3](images/demo-step-3.png)

**Step 4. All four ways give the same answer.**

![Demo step 4](images/demo-step-4.png)

**Step 5. Sorted against random order.**

![Demo step 5](images/demo-step-5.png)

**Step 6. What we found.**

![Demo step 6](images/demo-step-6.png)

## Things to state

- Row count, months loaded, cleaning rules.
- CPU, RAM, disk, OS, .NET version.
- Time is the median of 5 runs. Say how the cold cache was made.
- That all four configurations gave identical answers.
- Anything that disagrees with the paper, with an explanation. That is a good result too.

## The four queries

Same four questions on every setup. Money is in cents and distance is in hundredths of a mile.

| Query | The question | Columns it reads |
|---|---|---|
| Q1 | For each payment type, the number of trips and the total fare | payment_type, fare |
| Q2 | The number of trips for vendor 1 in the first 30 days of the data | vendor, pickup_day |
| Q3 | For payment type 1 trips with more than 2 passengers, the total tip and the number of trips | payment_type, passenger_count, tip |
| Q4 | For each pickup day, the total distance | pickup_day, distance |

Vendor, payment_type and pickup_day are sorted, so they have long repeats and compress well. Passenger count, fare,
tip and distance have no repeats, so they stay uncompressed. That is why Q4, Q1 and Q2 gain the most from running
directly on compressed data (17x, 5x and 5x faster than eager), and Q3 gains the least (1.5x).

## Paper numbers (section 6.2, runs of 1,000)

Speedup of direct execution over eager decompression: RLE about 3.3x, bit-vector about 10.3x, dictionary about 3.9x
for group-by-self and 1.1x otherwise. Runs and few values favour RLE, no runs favours dictionary, and bit-vector only
wins under about 50 distinct values.

## Our results

Use these for sections 3 and 4. The csv files are in [results](results) and the figures are in
[results/figures](results/figures).

**Setup**

- Data: NYC yellow taxi trips, January to December 2024. 41,169,720 trips read, 36,072,396 kept.
- Dropped rows (5,097,324), counted under the first rule that failed: missing value 4,091,232, passengers outside 1-9
  401,354, fare outside 0-1000 USD 603,898, pickup outside the file's month 416, vendor not 1 or 2 230, distance
  outside 0-500 miles 192, tip outside 0-1000 USD 2, payment type 0.
- Every column is a whole number: money in cents, distance in hundredths of a mile, pickup day as days since 1970.
- Sorted by vendor, payment type, pickup day. Chunks of 65,536 rows.
- Machine: Intel i9-14900HX, 31.7 GB RAM, Windows 11, .NET 10.0.403 SDK (the project targets .NET 8).
- The row store is one file. Each column setup writes one file per column, and a query opens only the files it needs.
  Bytes read is what the program took from those files.
- Warm time is the median of 5 runs with the Windows file cache on. Cold time reads the same files with the file cache
  bypassed (Windows `FILE_FLAG_NO_BUFFERING`), so every read goes to the disk. The drive's own cache is not cleared.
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

**Bytes read from the files**

| Query | Row store | Columns, uncompressed | Compressed (eager and direct) |
|---|---|---|---|
| Q1 | 1,010,027,092 | 288,588,016 | 144,305,140 |
| Q2 | 1,010,027,092 | 288,588,016 | 57,244 |
| Q3 | 1,010,027,092 | 432,882,024 | 288,599,148 |
| Q4 | 1,010,027,092 | 288,588,016 | 144,340,204 |

**Query time in ms, warm median (cold in brackets)**

| Query | Row store | Uncompressed | Eager | Direct | Direct vs eager |
|---|---|---|---|---|---|
| Q1 | 561 (764) | 1,002 (1,077) | 484 (549) | 94 (119) | 5.1x |
| Q2 | 264 (430) | 370 (398) | 179 (201) | 38 (59) | 4.7x |
| Q3 | 261 (453) | 547 (645) | 507 (570) | 333 (425) | 1.5x |
| Q4 | 1,589 (1,805) | 1,160 (1,225) | 1,441 (1,489) | 83 (144) | 17.3x |

**Sensitivity** (synthetic column, run length 1 to 1,000, 2 to 100,000 distinct values): running on RLE data directly is
about 30-38x faster than eager decompression at runs of 1,000, and about 1x when the data has no runs.

**Sorted vs random order** (a random sample of 2,000,000 trips, compressed columns, direct execution). Both orders gave
identical answers.

| | Sorted | Random order |
|---|---|---|
| RLE size, vendor | 508 bytes | 8.6 MB |
| RLE size, payment_type | 580 bytes | 6.7 MB |
| RLE size, pickup_day | 35,620 bytes | 23.9 MB |
| Q1 time | 5.8 ms | 68.3 ms |
| Q2 time | 3.0 ms | 238.3 ms |
| Q3 time | 24.3 ms | 91.1 ms |
| Q4 time | 6.9 ms | 304.7 ms |
| Q2 bytes read | 36,408 | 32,550,312 |

Sorting is what makes RLE work. With random order each run is about one row, so RLE is bigger than the plain column.

**Things to say plainly**

- Direct beats eager by 1.5x to 17x. The paper reports about 3.3x for RLE. Ours is bigger on Q4 because our eager
  baseline is slow, since it decompresses everything into arrays.
- Plain columns are slower than the row store on Q1 to Q3 and faster on Q4. Our GROUP BY handles blocks without runs
  one row at a time, so don't claim columns beat rows on time. The clear win is bytes read and compression.
- Compressed direct beats the row store on Q1, Q2 and Q4 by 6x to 19x, but not on Q3 (333 ms against 261 ms).
  Q3 reads the tip column, which has no runs, so direct only gains 1.5x over eager.
- Cold runs are about 1.1x to 1.7x slower than warm runs. The gap is small because the disk is a fast SSD.
- Times varied between runs of the benchmark on the same machine (an earlier run measured the row store Q1 at about 3 s
  instead of 0.56 s), so compare the setups within one run, not across runs.
- Only RLE and uncompressed are built. Dictionary and bit-vector are in the proposal but not delivered, so figure 5
  shows no distinct-value effect.

## Who writes what

- Logan writes the final report.
- Everyone sends Logan their own section 1, a summary of the paper in their own words.
- Josshua answers questions about the code and the results.

## See also

- [README](../README.md) for status, run steps and a short "How the code fits together" for section 2.
