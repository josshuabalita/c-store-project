"""Makes one integer column with a chosen number of distinct values and average run length.

Usage: python python/make_synthetic.py ROWS DISTINCT RUN_LENGTH OUTPUT.csv [SEED]

Runs have random lengths averaging RUN_LENGTH, and neighbouring runs never hold the same value.
"""

import sys

import numpy as np


def make_column(rows, distinct, run_length, seed=1):
    if rows < 0 or distinct < 1 or run_length < 1:
        raise ValueError("rows must be >= 0, distinct >= 1 and run_length >= 1")
    if distinct == 1 and rows > 0:
        return np.zeros(rows, dtype=np.int32)

    rng = np.random.default_rng(seed)
    values = np.empty(rows, dtype=np.int32)
    position = 0
    previous = -1
    while position < rows:
        length = int(rng.geometric(1 / run_length))
        value = int(rng.integers(0, distinct))
        while value == previous:
            value = int(rng.integers(0, distinct))
        end = min(rows, position + length)
        values[position:end] = value
        position = end
        previous = value
    return values


def average_run_length(values):
    if len(values) == 0:
        return 0.0
    runs = 1 + int((values[1:] != values[:-1]).sum())
    return len(values) / runs


if __name__ == "__main__":
    if len(sys.argv) not in (5, 6):
        sys.exit(__doc__)
    rows, distinct, run_length = int(sys.argv[1]), int(sys.argv[2]), int(sys.argv[3])
    seed = int(sys.argv[5]) if len(sys.argv) == 6 else 1
    column = make_column(rows, distinct, run_length, seed)
    np.savetxt(sys.argv[4], column, fmt="%d", header="value", comments="")
    print(f"{rows:,} rows, {len(set(column.tolist())):,} distinct, average run {average_run_length(column):.1f}")
