import sys
import tempfile
import unittest
from pathlib import Path

import pandas as pd

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

import plot_results

CONFIGS = plot_results.CONFIGS


def write_results(folder, queries=True, sizes=True, sensitivity=True, sortorder=False, cold=False):
    if queries:
        rows = [(c, q, 1000 * (i + 1), 2.0 + i, 1.0 + i, 5.0 + i if cold else None) for q in ["Q1", "Q2", "Q3", "Q4"] for i, c in enumerate(CONFIGS)]
        frame = pd.DataFrame(rows, columns=["configuration", "query", "bytes_read", "first_run_ms", "median_ms", "cold_ms"])
        frame.to_csv(folder / "queries.csv", index=False)
    if sortorder:
        rows = [(o, "Columns, compressed, direct", q, 1000, 1.0 if o == "sorted" else 4.0) for o in ("sorted", "shuffled") for q in ["Q1", "Q2", "Q3", "Q4"]]
        pd.DataFrame(rows, columns=["ordering", "configuration", "query", "bytes_read", "median_ms"]).to_csv(folder / "sortorder.csv", index=False)
        rows = [(o, c, e, 100 if (e == "rle" and o == "sorted") else 3000) for o in ("sorted", "shuffled") for c in ("vendor", "fare") for e in ("uncompressed", "rle")]
        pd.DataFrame(rows, columns=["ordering", "column", "encoding", "bytes"]).to_csv(folder / "sortorder_sizes.csv", index=False)
    if sizes:
        rows = [("all columns", "row store", 9_000_000)]
        for column in ["vendor", "payment_type", "fare"]:
            rows += [(column, "uncompressed", 1_000_000), (column, "rle", 50)]
        pd.DataFrame(rows, columns=["scope", "encoding", "bytes"]).to_csv(folder / "sizes.csv", index=False)
    if sensitivity:
        rows = []
        for distinct in (2, 100):
            for run in (1, 100):
                for encoding in ("uncompressed", "rle"):
                    size = 1_000_000 if encoding == "uncompressed" else (3_000_000 if run == 1 else 30_000)
                    for operation in ("sum", "scan_equals_0"):
                        for mode, ms in (("eager", 10.0), ("direct", 10.0 if encoding == "uncompressed" else 10.0 / run)):
                            rows.append((1000, distinct, run, run, encoding, size, operation, mode, ms))
        columns = ["rows", "distinct", "run_length", "actual_run_length", "encoding", "bytes", "operation", "mode", "median_ms"]
        pd.DataFrame(rows, columns=columns).to_csv(folder / "sensitivity.csv", index=False)


class PlotTests(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.folder = Path(self._tmp.name)

    def tearDown(self):
        self._tmp.cleanup()

    def test_draws_the_five_main_figures(self):
        write_results(self.folder)

        plot_results.main(self.folder)

        names = sorted(p.name for p in (self.folder / "figures").glob("*.png"))
        self.assertEqual(
            names,
            ["fig1_storage_size.png", "fig2_bytes_read.png", "fig3_query_time.png", "fig4_speedup.png", "fig5_best_scheme.png"],
        )
        self.assertTrue(all(p.stat().st_size > 1000 for p in (self.folder / "figures").glob("*.png")))

    def test_draws_the_sort_order_figure_when_its_csvs_exist(self):
        write_results(self.folder, sortorder=True)

        plot_results.main(self.folder)

        self.assertTrue((self.folder / "figures" / "fig6_sort_order.png").stat().st_size > 1000)

    def test_query_time_figure_uses_cold_times_when_present(self):
        write_results(self.folder, cold=True)

        plot_results.main(self.folder)

        self.assertTrue((self.folder / "figures" / "fig3_query_time.png").stat().st_size > 1000)

    def test_skips_figures_whose_csv_is_missing(self):
        write_results(self.folder, sizes=False, sensitivity=False)

        plot_results.main(self.folder)

        names = sorted(p.name for p in (self.folder / "figures").glob("*.png"))
        self.assertEqual(names, ["fig2_bytes_read.png", "fig3_query_time.png"])

    def test_speedup_is_eager_over_direct(self):
        write_results(self.folder)
        sens = pd.read_csv(self.folder / "sensitivity.csv")

        wide = plot_results.speedup_table(sens)

        rle_long = wide[(wide["encoding"] == "rle") & (wide["run_length"] == 100)]
        self.assertTrue(all(abs(s - 100) < 1e-9 for s in rle_long["speedup"]))
        uncompressed = wide[wide["encoding"] == "uncompressed"]
        self.assertTrue(all(abs(s - 1) < 1e-9 for s in uncompressed["speedup"]))

    def test_speedup_ignores_zero_direct_times(self):
        sens = pd.DataFrame(
            [(1, 2, 1, "rle", "sum", "eager", 5.0), (1, 2, 1, "rle", "sum", "direct", 0.0)],
            columns=["rows", "distinct", "run_length", "encoding", "operation", "mode", "median_ms"],
        )

        self.assertEqual(len(plot_results.speedup_table(sens)), 0)


if __name__ == "__main__":
    unittest.main()
