"""Draws the six report figures from the benchmark CSVs.

Usage: python python/plot_results.py [RESULTS_DIR]

Reads queries.csv, sizes.csv, sensitivity.csv, sortorder.csv and sortorder_sizes.csv from RESULTS_DIR (default results)
and writes PNGs to RESULTS_DIR/figures. A figure is skipped if the CSV it needs is missing.
"""

import sys
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
import pandas as pd

CONFIGS = [
    "Row store",
    "Columns, uncompressed",
    "Columns, compressed, eager",
    "Columns, compressed, direct",
]
COLORS = ["#7F7F7F", "#4C78A8", "#F58518", "#54A24B"]
SIZE = (6.5, 4.6)
DPI = 200


def legend_below(ax, gap=0.1):
    ax.legend(loc="upper center", bbox_to_anchor=(0.5, -gap), ncol=2, fontsize=8, frameon=False)


def save(fig, out, name):
    out.mkdir(parents=True, exist_ok=True)
    path = out / name
    fig.tight_layout()
    fig.savefig(path, dpi=DPI)
    plt.close(fig)
    return path


def grouped_bars(ax, table, labels, series, colors):
    width = 0.8 / len(series)
    x = np.arange(len(labels))
    for i, name in enumerate(series):
        ax.bar(x + (i - (len(series) - 1) / 2) * width, table[name].reindex(labels), width, label=name, color=colors[i])
    ax.set_xticks(x)
    ax.set_xticklabels(labels)


def row_store_top(sizes):
    return max(sizes["bytes"]) / 1e6 * 3


def fig1_sizes(sizes, out):
    columns = sizes[sizes["scope"] != "all columns"]
    table = columns.pivot(index="scope", columns="encoding", values="bytes") / 1e6
    order = list(dict.fromkeys(columns["scope"]))
    fig, ax = plt.subplots(figsize=SIZE)
    grouped_bars(ax, table, order, ["uncompressed", "rle"], ["#4C78A8", "#E45756"])
    ax.set_yscale("log")
    ax.set_ylabel("Size (MB, log scale)")
    ax.set_title("Figure 1. Storage size per column and scheme")
    legend_below(ax, gap=0.3)
    plt.setp(ax.get_xticklabels(), rotation=30, ha="right")
    ax.set_ylim(top=row_store_top(sizes))
    row_store = sizes[sizes["scope"] == "all columns"]["bytes"]
    if len(row_store):
        ax.axhline(row_store.iloc[0] / 1e6, color="#7F7F7F", linestyle="--", linewidth=1)
        ax.text(len(order) - 0.5, row_store.iloc[0] / 1e6, "row store, all columns ", ha="right", va="bottom", fontsize=8, color="#555555")
    return save(fig, out, "fig1_storage_size.png")


def fig2_bytes(queries, out):
    table = queries.pivot(index="query", columns="configuration", values="bytes_read") / 1e6
    fig, ax = plt.subplots(figsize=SIZE)
    grouped_bars(ax, table, list(table.index), CONFIGS, COLORS)
    ax.set_yscale("log")
    ax.set_ylabel("Bytes read (MB, log scale)")
    ax.set_title("Figure 2. Bytes read per query")
    legend_below(ax)
    return save(fig, out, "fig2_bytes_read.png")


def fig3_time(queries, out):
    table = queries.pivot(index="query", columns="configuration", values="median_ms")
    has_cold = "cold_ms" in queries and queries["cold_ms"].notna().any()
    dots = queries.pivot(index="query", columns="configuration", values="cold_ms" if has_cold else "first_run_ms")
    fig, ax = plt.subplots(figsize=SIZE)
    grouped_bars(ax, table, list(table.index), CONFIGS, COLORS)
    width = 0.8 / len(CONFIGS)
    for i, name in enumerate(CONFIGS):
        xs = np.arange(len(table.index)) + (i - (len(CONFIGS) - 1) / 2) * width
        ax.scatter(xs, dots[name].reindex(table.index), color="black", s=10, zorder=3, label=("cold cache" if has_cold else "first run") if i == 0 else None)
    ax.set_ylabel("Time (ms, median of warm runs)")
    ax.set_title(f"Figure 3. Query time (dots: {'cold cache' if has_cold else 'first run'})")
    legend_below(ax)
    return save(fig, out, "fig3_query_time.png")


def speedup_table(sens):
    key = ["rows", "distinct", "run_length", "encoding", "operation"]
    wide = sens.pivot_table(index=key, columns="mode", values="median_ms").reset_index()
    wide["speedup"] = wide["eager"] / wide["direct"].where(wide["direct"] > 0)
    return wide.dropna(subset=["speedup"])


def fig4_speedup(sens, out):
    wide = speedup_table(sens)
    fig, ax = plt.subplots(figsize=SIZE)
    for (encoding, operation), group in wide.groupby(["encoding", "operation"]):
        line = group.groupby("run_length")["speedup"].apply(lambda s: float(np.exp(np.log(s).mean())))
        ax.plot(line.index, line.values, marker="o", label=f"{encoding}, {operation}")
    ax.axhline(1, color="#999999", linestyle="--", linewidth=1)
    ax.set_xscale("log")
    ax.set_xlabel("Average run length")
    ax.set_ylabel("Speedup of direct over eager (x)")
    ax.set_title("Figure 4. Operating on compressed data")
    ax.legend(fontsize=8)
    return save(fig, out, "fig4_speedup.png")


def fig5_best_scheme(sens, out):
    sizes = sens.drop_duplicates(["distinct", "run_length", "encoding"])
    bytes_by_scheme = sizes.pivot_table(index="distinct", columns=["run_length", "encoding"], values="bytes")
    distincts = list(bytes_by_scheme.index)
    runs = sorted(sizes["run_length"].unique())
    ratio = np.array([[bytes_by_scheme.loc[d, (r, "rle")] / bytes_by_scheme.loc[d, (r, "uncompressed")] for r in runs] for d in distincts])
    fig, ax = plt.subplots(figsize=SIZE)
    ax.imshow(np.where(ratio < 1, 0, 1), cmap=matplotlib.colors.ListedColormap(["#54A24B", "#BBBBBB"]), aspect="auto")
    for i in range(len(distincts)):
        for j in range(len(runs)):
            label = "RLE" if ratio[i, j] < 1 else "None"
            ax.text(j, i, f"{label}\n{ratio[i, j]:.2f}x", ha="center", va="center", fontsize=8)
    ax.set_xticks(range(len(runs)))
    ax.set_xticklabels(runs)
    ax.set_yticks(range(len(distincts)))
    ax.set_yticklabels(distincts)
    ax.set_xlabel("Average run length")
    ax.set_ylabel("Distinct values")
    ax.set_title("Figure 5. Smaller scheme by data (cell: RLE size / uncompressed size)")
    ax.title.set_fontsize(9)
    return save(fig, out, "fig5_best_scheme.png")


SORT_COLORS = {"sorted": "#54A24B", "shuffled": "#E45756"}


def fig6_sort_order(queries, sizes, out):
    orders = ["sorted", "shuffled"]
    rle = sizes[sizes["encoding"] == "rle"].pivot(index="column", columns="ordering", values="bytes") / 1e6
    columns = list(dict.fromkeys(sizes["column"]))
    direct = queries[queries["configuration"] == "Columns, compressed, direct"]
    times = direct.pivot(index="query", columns="ordering", values="median_ms")
    fig, (left, right) = plt.subplots(1, 2, figsize=(SIZE[0], 3.6))
    grouped_bars(left, rle, columns, orders, [SORT_COLORS[o] for o in orders])
    left.set_yscale("log")
    left.set_ylabel("RLE size (MB, log scale)")
    left.set_title("Storage size", fontsize=9)
    plt.setp(left.get_xticklabels(), rotation=45, ha="right", fontsize=7)
    grouped_bars(right, times, list(times.index), orders, [SORT_COLORS[o] for o in orders])
    right.set_ylabel("Time (ms, median)")
    right.set_title("Query time, compressed direct", fontsize=9)
    right.legend(loc="upper left", fontsize=8, frameon=False)
    fig.suptitle("Figure 6. Sorted vs random row order", fontsize=10)
    return save(fig, out, "fig6_sort_order.png")


def main(results):
    results = Path(results)
    out = results / "figures"
    written = []
    for name, drawers in [("sizes.csv", [fig1_sizes]), ("queries.csv", [fig2_bytes, fig3_time]), ("sensitivity.csv", [fig4_speedup, fig5_best_scheme])]:
        path = results / name
        if not path.exists():
            print(f"skipped, missing {path}")
            continue
        data = pd.read_csv(path)
        written += [draw(data, out) for draw in drawers]
    order_queries, order_sizes = results / "sortorder.csv", results / "sortorder_sizes.csv"
    if order_queries.exists() and order_sizes.exists():
        written.append(fig6_sort_order(pd.read_csv(order_queries), pd.read_csv(order_sizes), out))
    else:
        print("skipped figure 6, missing sortorder.csv or sortorder_sizes.csv")
    for path in written:
        print(f"wrote {path}")


if __name__ == "__main__":
    if len(sys.argv) > 2:
        sys.exit(__doc__)
    main(sys.argv[1] if len(sys.argv) == 2 else "results")
