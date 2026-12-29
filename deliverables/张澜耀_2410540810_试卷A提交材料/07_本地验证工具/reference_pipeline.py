#!/usr/bin/env python3
"""Independent local reference implementation for the 2023 temperature case.

This is deliberately NOT presented as a Hadoop cluster run.  It provides:
  * deterministic decompression/merge of the downloaded NOAA gzip objects;
  * a streaming implementation of the same key/filter/aggregation rules;
  * an independent oracle to cross-check the Java output;
  * enrichment tables and a compact JSON payload for the ECharts page.

Requires Python 3.9+ and the standard library only.
"""
from __future__ import annotations

import argparse
import calendar
import csv
import gzip
import hashlib
import json
import math
import os
import time
from collections import OrderedDict
from pathlib import Path

MISSING = -9999


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as fh:
        while chunk := fh.read(4 * 1024 * 1024):
            digest.update(chunk)
    return digest.hexdigest()


def merge_objects(raw_dir: Path, manifest: Path, output: Path, subset: str) -> list[str]:
    with manifest.open("r", newline="", encoding="utf-8-sig") as fh:
        rows = list(csv.DictReader(fh))
    names = [r["filename"] for r in rows]
    if subset in {"guide-may", "guide-5series"}:
        names = [n for n in names if n.startswith("5")]
    elif subset != "all":
        raise ValueError(subset)
    names.sort()  # same lexicographic order as shell glob *.gz
    output.parent.mkdir(parents=True, exist_ok=True)
    started = time.time()
    raw_bytes = 0
    with output.open("wb", buffering=8 * 1024 * 1024) as dst:
        for index, name in enumerate(names, 1):
            with gzip.open(raw_dir / name, "rb") as src:
                while True:
                    block = src.read(4 * 1024 * 1024)
                    if not block:
                        break
                    dst.write(block)
                    raw_bytes += len(block)
            if index % 1000 == 0:
                print(f"merged {index}/{len(names)} files, {raw_bytes/1e9:.2f} GB raw, {time.time()-started:.1f}s", flush=True)
    print(f"merged files={len(names)} raw_bytes={raw_bytes} seconds={time.time()-started:.2f}", flush=True)
    return names


def analyze(data_file: Path) -> tuple[dict[str, list], Counter]:
    stats: dict[bytes, list] = {}
    metrics = Counter()
    started = time.time()
    with data_file.open("rb", buffering=16 * 1024 * 1024) as fh:
        for raw_line in fh:
            metrics["physical_lines"] += 1
            fields = raw_line.split()
            if len(fields) < 5:
                metrics["malformed_lines"] += 1
                continue
            try:
                month = int(fields[1])
                day = int(fields[2])
                temp = int(fields[4])
            except ValueError:
                metrics["malformed_lines"] += 1
                continue
            if not (1 <= month <= 12 and 1 <= day <= 31):
                metrics["invalid_dates"] += 1
                continue
            metrics["structurally_valid_rows"] += 1
            if temp == MISSING:
                metrics["missing_temperature"] += 1
                continue
            if temp < -600 or temp > 650:
                metrics["outside_plausibility_range_kept"] += 1
            key = fields[1] + b"/" + fields[2]
            row = stats.get(key)
            if row is None:
                stats[key] = [temp, temp, temp, 1]
            else:
                if temp > row[0]:
                    row[0] = temp
                if temp < row[1]:
                    row[1] = temp
                row[2] += temp
                row[3] += 1
            metrics["valid_temperature_rows"] += 1
            if metrics["physical_lines"] % 10_000_000 == 0:
                print(f"parsed {metrics['physical_lines']/1e6:.0f}M lines, {time.time()-started:.1f}s", flush=True)
    print(f"parsed physical_lines={metrics['physical_lines']} valid_temperature_rows={metrics['valid_temperature_rows']} seconds={time.time()-started:.2f}", flush=True)
    return stats, metrics


class Counter(dict):
    def __missing__(self, key):
        return 0


def write_mr_oracle(stats: dict[bytes, list], output: Path) -> None:
    with output.open("w", encoding="ascii", newline="\n") as fh:
        for key in sorted(stats):
            mx, mn, total, count = stats[key]
            avg = total / count
            # Mirror java.lang.Double.toString for finite, ordinary magnitudes.
            fh.write(f"{key.decode('ascii')}\t{float(mx)}\t{float(mn)}\t{avg}\n")


def finite(x):
    return x if x is not None and math.isfinite(x) else None


def enrich(stats: dict[bytes, list], out_dir: Path, scope: str) -> dict:
    rows = []
    for key in sorted(stats):
        month, day = map(int, key.split(b"/"))
        mx, mn, total, count = stats[key]
        avg = total / count
        rows.append({
            "date": f"2023-{month:02d}-{day:02d}",
            "month_day": key.decode("ascii"),
            "month": month,
            "day": day,
            "valid_hour_rows": count,
            "max_raw": mx,
            "min_raw": mn,
            "avg_raw": avg,
            "max_c": mx / 10.0,
            "min_c": mn / 10.0,
            "avg_c": avg / 10.0,
        })
    expected_days = 366 if calendar.isleap(2023) else 365
    summary = {
        "scope": scope,
        "year": 2023,
        "source": "NOAA NCEI Integrated Surface Data Lite (ISD-Lite)",
        "scale": "raw values are tenths of a degree Celsius; Celsius = raw / 10",
        "counted_days": len(rows),
        "expected_calendar_days": expected_days,
        "annual_mean_c": sum(r["avg_c"] for r in rows) / len(rows),
        "annual_max_c": max(r["max_c"] for r in rows),
        "annual_min_c": min(r["min_c"] for r in rows),
        "highest_daily_max": [{"date": r["date"], "value_c": r["max_c"]} for r in rows if r["max_c"] == max(x["max_c"] for x in rows)],
        "lowest_daily_min": [{"date": r["date"], "value_c": r["min_c"]} for r in rows if r["min_c"] == min(x["min_c"] for x in rows)],
        "warmest_daily_mean": [{"date": r["date"], "value_c": r["avg_c"]} for r in rows if r["avg_c"] == max(x["avg_c"] for x in rows)],
        "coldest_daily_mean": [{"date": r["date"], "value_c": r["avg_c"]} for r in rows if r["avg_c"] == min(x["avg_c"] for x in rows)],
    }
    annual = summary["annual_mean_c"]
    rounded = round(annual, 1)
    summary["annual_mean_c_rounded_1dp"] = rounded
    summary["days_above_exact_mean"] = sum(1 for r in rows if r["avg_c"] > annual)
    summary["days_equal_exact_mean"] = sum(1 for r in rows if r["avg_c"] == annual)
    summary["days_below_exact_mean"] = sum(1 for r in rows if r["avg_c"] < annual)
    summary["days_above_rounded_mean"] = sum(1 for r in rows if r["avg_c"] > rounded)
    summary["days_equal_rounded_mean"] = sum(1 for r in rows if r["avg_c"] == rounded)
    summary["days_below_rounded_mean"] = sum(1 for r in rows if r["avg_c"] < rounded)
    summary["max_daily_amplitude_c"] = max(r["max_c"] - r["min_c"] for r in rows)
    summary["mean_daily_amplitude_c"] = sum(r["max_c"] - r["min_c"] for r in rows) / len(rows)
    # Guard against the JSON non-standard NaN token.
    for r in rows:
        for k, v in list(r.items()):
            if isinstance(v, float) and not math.isfinite(v):
                r[k] = None
    out_dir.mkdir(parents=True, exist_ok=True)
    with (out_dir / "daily_temperature.csv").open("w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=list(rows[0].keys()))
        w.writeheader()
        w.writerows(rows)
    with (out_dir / "part-r-00000.oracle.tsv").open("w", encoding="ascii", newline="\n") as fh:
        for r in rows:
            fh.write(f"{r['month_day']}\t{float(r['max_raw'])}\t{float(r['min_raw'])}\t{r['avg_raw']}\n")
    # Monthly aggregate: arithmetic mean of daily means, consistent with yearly Hive query.
    monthly = []
    for month in range(1, 13):
        subset = [r for r in rows if r["month"] == month]
        if not subset:
            continue
        monthly.append({
            "month": f"2023-{month:02d}",
            "days": len(subset),
            "mean_avg_c": sum(r["avg_c"] for r in subset) / len(subset),
            "mean_of_daily_max_c": sum(r["max_c"] for r in subset) / len(subset),
            "mean_of_daily_min_c": sum(r["min_c"] for r in subset) / len(subset),
            "absolute_max_c": max(r["max_c"] for r in subset),
            "absolute_min_c": min(r["min_c"] for r in subset),
            "mean_diurnal_range_c": sum(r["max_c"] - r["min_c"] for r in subset) / len(subset),
        })
    with (out_dir / "monthly_temperature.csv").open("w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=list(monthly[0].keys()))
        w.writeheader()
        w.writerows(monthly)
    summary["monthly_temperature"] = [{"month": m["month"], "mean_avg_c": m["mean_avg_c"], "absolute_max_c": m["absolute_max_c"], "absolute_min_c": m["absolute_min_c"]} for m in monthly]
    with (out_dir / "annual_summary.json").open("w", encoding="utf-8", newline="\n") as fh:
        json.dump(summary, fh, ensure_ascii=False, indent=2)
    # DBeaver's "export result set as JSON" produces a top-level array.  We wrap
    # the identical Tem_* rows in a named array plus metadata so the browser can
    # show provenance.  Values remain on the MySQL raw scale (tenths of °C).
    payload = {
        "meta": {
            "title": "2023年逐日气温变化",
            "year": 2023,
            "source": "NOAA NCEI ISD-Lite",
            "period": "2023-01-01 至 2023-12-31",
            "row_count": len(rows),
            "raw_unit": "tenths of a degree Celsius",
            "conversion": "tC = raw / 10",
            "fields": ["Tem_Max", "Tem_Min", "Tem_Avg"],
            "scope": scope,
        },
        "temperature": [
            OrderedDict([
                ("Tem_Date", r["month_day"]),
                ("Tem_Max", r["max_raw"]),
                ("Tem_Min", r["min_raw"]),
                ("Tem_Avg", r["avg_raw"]),
            ]) for r in rows
        ],
    }
    with (out_dir / "data.json").open("w", encoding="utf-8", newline="\n") as fh:
        json.dump(payload, fh, ensure_ascii=False, separators=(",", ":"), allow_nan=False)
        fh.write("\n")
    return summary


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--raw-dir", type=Path, required=True)
    parser.add_argument("--manifest", type=Path, required=True)
    parser.add_argument("--work-dir", type=Path, required=True)
    parser.add_argument("--scope", choices=["all", "guide-may", "guide-5series"], default="guide-5series")
    parser.add_argument("--skip-merge", action="store_true")
    args = parser.parse_args()
    work = args.work_dir
    work.mkdir(parents=True, exist_ok=True)
    data_file = work / f"data_{args.scope.replace('-', '_')}.txt"
    if not args.skip_merge:
        merge_objects(args.raw_dir, args.manifest, data_file, args.scope)
    print(f"data_file={data_file} bytes={data_file.stat().st_size}", flush=True)
    stats, metrics = analyze(data_file)
    output = work / f"reference_{args.scope.replace('-', '_')}"
    output.mkdir(parents=True, exist_ok=True)
    summary = enrich(stats, output, args.scope)
    metrics["data_file_sha256"] = sha256_file(data_file)
    metrics["data_file_bytes"] = data_file.stat().st_size
    metrics["distinct_days"] = len(stats)
    with (output / "reference_metrics.json").open("w", encoding="utf-8") as fh:
        json.dump(dict(metrics), fh, indent=2)
    print(json.dumps({"metrics": dict(metrics), "summary": summary}, ensure_ascii=False, indent=2), flush=True)


if __name__ == "__main__":
    main()
