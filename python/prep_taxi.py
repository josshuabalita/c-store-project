"""Turns NYC yellow taxi Parquet files into one clean, sorted CSV of whole numbers.

Usage: python python/prep_taxi.py INPUT_DIR OUTPUT.csv

Output columns (all integers), sorted by vendor, payment_type, pickup_day:
vendor, payment_type, passenger_count, pickup_day, distance_hundredths, fare_cents, tip_cents
"""

import re
import sys
from pathlib import Path

import pandas as pd

COLUMNS = ["vendor", "payment_type", "passenger_count", "pickup_day", "distance_hundredths", "fare_cents", "tip_cents"]
SORT_ORDER = ["vendor", "payment_type", "pickup_day"]

SOURCE = {
    "VendorID": "vendor",
    "payment_type": "payment_type",
    "passenger_count": "passenger_count",
    "tpep_pickup_datetime": "pickup",
    "trip_distance": "distance",
    "fare_amount": "fare",
    "tip_amount": "tip",
}

VENDORS = (1, 2)
PAYMENT_TYPES = range(1, 7)
PASSENGERS = range(1, 10)
MAX_DISTANCE_MILES = 500
MAX_MONEY_DOLLARS = 1000


def clean(df, month=None):
    """Returns (clean integer table, dict of how many rows each rule dropped)."""
    df = df[list(SOURCE)].rename(columns=SOURCE)
    dropped = {}

    def keep(name, mask):
        nonlocal df
        dropped[name] = int((~mask).sum())
        df = df[mask]

    keep("missing value", df.notna().all(axis=1))
    keep("vendor not 1 or 2", df["vendor"].isin(VENDORS))
    keep("payment type not 1 to 6", df["payment_type"].isin(PAYMENT_TYPES))
    keep("passengers not 1 to 9", df["passenger_count"].isin(PASSENGERS))
    keep("negative or huge distance", df["distance"].between(0, MAX_DISTANCE_MILES))
    keep("negative or huge fare", df["fare"].between(0, MAX_MONEY_DOLLARS))
    keep("negative or huge tip", df["tip"].between(0, MAX_MONEY_DOLLARS))
    if month is not None:
        keep("pickup outside the file's month", df["pickup"].dt.strftime("%Y-%m") == month)

    out = pd.DataFrame(
        {
            "vendor": df["vendor"].astype("int32"),
            "payment_type": df["payment_type"].astype("int32"),
            "passenger_count": df["passenger_count"].astype("int32"),
            "pickup_day": ((df["pickup"].dt.normalize() - pd.Timestamp("1970-01-01")).dt.days).astype("int32"),
            "distance_hundredths": (df["distance"] * 100).round().astype("int32"),
            "fare_cents": (df["fare"] * 100).round().astype("int32"),
            "tip_cents": (df["tip"] * 100).round().astype("int32"),
        }
    )
    return out[COLUMNS], dropped


def month_of(path):
    match = re.search(r"(\d{4}-\d{2})", path.name)
    return match.group(1) if match else None


def main(input_dir, output):
    files = sorted(Path(input_dir).glob("*.parquet"))
    if not files:
        sys.exit(f"No .parquet files in {input_dir}")

    parts = []
    read = 0
    total_dropped = {}
    for file in files:
        df = pd.read_parquet(file, columns=list(SOURCE))
        read += len(df)
        part, dropped = clean(df, month_of(file))
        parts.append(part)
        for name, count in dropped.items():
            total_dropped[name] = total_dropped.get(name, 0) + count
        print(f"{file.name}: {len(df):,} rows read, {len(part):,} kept")

    table = pd.concat(parts, ignore_index=True).sort_values(SORT_ORDER, kind="stable")
    table.to_csv(output, index=False)

    print(f"\nFiles: {len(files)}")
    print(f"Rows read: {read:,}")
    for name, count in total_dropped.items():
        print(f"  dropped, {name}: {count:,}")
    print(f"Rows written: {len(table):,} to {output}")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
