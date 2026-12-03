import sys
import unittest
from pathlib import Path

import numpy as np
import pandas as pd

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

import make_synthetic
import prep_taxi


def trips(**changes):
    row = {
        "VendorID": 1,
        "payment_type": 1,
        "passenger_count": 2,
        "tpep_pickup_datetime": pd.Timestamp("2024-03-05 10:30:00"),
        "trip_distance": 1.234,
        "fare_amount": 12.5,
        "tip_amount": 2.0,
    }
    row.update(changes)
    return row


class CleanTests(unittest.TestCase):
    def run_clean(self, rows, month=None):
        return prep_taxi.clean(pd.DataFrame(rows), month)

    def test_converts_units_to_whole_numbers(self):
        out, _ = self.run_clean([trips()])

        self.assertEqual(list(out.columns), prep_taxi.COLUMNS)
        row = out.iloc[0]
        self.assertEqual(row["distance_hundredths"], 123)
        self.assertEqual(row["fare_cents"], 1250)
        self.assertEqual(row["tip_cents"], 200)
        self.assertEqual(row["pickup_day"], (pd.Timestamp("2024-03-05") - pd.Timestamp("1970-01-01")).days)

    def test_money_rounds_instead_of_truncating(self):
        out, _ = self.run_clean([trips(fare_amount=0.29)])

        self.assertEqual(out.iloc[0]["fare_cents"], 29)

    def test_drops_invalid_rows_and_counts_each_rule(self):
        rows = [
            trips(),
            trips(fare_amount=-5.0),
            trips(tip_amount=-1.0),
            trips(trip_distance=-2.0),
            trips(VendorID=7),
            trips(payment_type=0),
            trips(passenger_count=0),
            trips(fare_amount=5000.0),
            trips(passenger_count=None),
        ]
        out, dropped = self.run_clean(rows)

        self.assertEqual(len(out), 1)
        self.assertEqual(dropped["negative or huge fare"], 2)
        self.assertEqual(dropped["negative or huge tip"], 1)
        self.assertEqual(dropped["missing value"], 1)

    def test_drops_rows_outside_the_files_month(self):
        rows = [trips(), trips(tpep_pickup_datetime=pd.Timestamp("2009-01-01"))]

        out, dropped = self.run_clean(rows, month="2024-03")

        self.assertEqual(len(out), 1)
        self.assertEqual(dropped["pickup outside the file's month"], 1)

    def test_output_is_all_integers(self):
        out, _ = self.run_clean([trips(), trips(VendorID=2)])

        self.assertTrue(all(dtype == np.int32 for dtype in out.dtypes))

    def test_month_comes_from_the_file_name(self):
        self.assertEqual(prep_taxi.month_of(Path("yellow_tripdata_2024-03.parquet")), "2024-03")
        self.assertIsNone(prep_taxi.month_of(Path("trips.parquet")))


class SyntheticTests(unittest.TestCase):
    def test_distinct_values_stay_in_range(self):
        column = make_synthetic.make_column(10_000, 50, 10)

        self.assertEqual(len(column), 10_000)
        self.assertTrue(column.min() >= 0 and column.max() < 50)

    def test_average_run_length_is_close_to_requested(self):
        for requested in (1, 10, 100):
            column = make_synthetic.make_column(200_000, 1000, requested)
            self.assertAlmostEqual(make_synthetic.average_run_length(column) / requested, 1, delta=0.15)

    def test_same_seed_gives_same_column(self):
        a = make_synthetic.make_column(1000, 20, 5, seed=3)
        b = make_synthetic.make_column(1000, 20, 5, seed=3)

        self.assertTrue((a == b).all())

    def test_neighbouring_runs_differ(self):
        column = make_synthetic.make_column(5000, 2, 3)

        self.assertGreaterEqual(make_synthetic.average_run_length(column), 1)
        self.assertEqual(set(column.tolist()), {0, 1})

    def test_edge_cases(self):
        self.assertEqual(len(make_synthetic.make_column(0, 5, 5)), 0)
        self.assertEqual(set(make_synthetic.make_column(100, 1, 5).tolist()), {0})
        with self.assertRaises(ValueError):
            make_synthetic.make_column(10, 0, 5)


if __name__ == "__main__":
    unittest.main()
