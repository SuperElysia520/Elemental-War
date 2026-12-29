#!/usr/bin/env python3
"""Download NOAA ISD-Lite 2023 station-year objects from the public NOAA S3 bucket.

The guide writes `.../2023/5*`. Here `5` is the first digit of a station archive
name (not a month); the default `guide-5series` therefore selects 397 station
archives, each already covering the whole of 2023. `all` (13,359 archives) is
provided only for an optional coverage-sensitivity analysis.
"""
from __future__ import annotations

import argparse
import concurrent.futures
import csv
import hashlib
import json
import sys
import time
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET
from pathlib import Path

BUCKET = "https://noaa-isd-pds.s3.amazonaws.com"
PREFIX = "isd-lite/data/2023/"
NS = {"s": "http://s3.amazonaws.com/doc/2006-03-01/"}


def list_objects() -> list[dict]:
    items: list[dict] = []
    token = None
    while True:
        params = {"list-type": "2", "prefix": PREFIX, "max-keys": "1000"}
        if token:
            params["continuation-token"] = token
        request = urllib.request.Request(
            f"{BUCKET}/?{urllib.parse.urlencode(params)}",
            headers={"User-Agent": "WeatherExam/1.0"},
        )
        with urllib.request.urlopen(request, timeout=90) as response:
            root = ET.fromstring(response.read())
        for node in root.findall(".//s:Contents", NS):
            items.append({
                "key": node.find("s:Key", NS).text,
                "size": int(node.find("s:Size", NS).text),
                "etag": node.find("s:ETag", NS).text.strip('"'),
            })
        if root.find("s:IsTruncated", NS).text != "true":
            break
        token = root.find("s:NextContinuationToken", NS).text
    items.sort(key=lambda item: item["key"])
    return items


def md5_file(path: Path) -> str:
    digest = hashlib.md5()
    with path.open("rb") as fh:
        for block in iter(lambda: fh.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def download_one(item: dict, raw_dir: Path, retries: int = 4) -> tuple[str, int, str]:
    name = item["key"].rsplit("/", 1)[-1]
    target = raw_dir / name
    if target.exists() and target.stat().st_size == item["size"]:
        if "-" not in item["etag"] and md5_file(target) == item["etag"]:
            return name, item["size"], "cached"
    url = f"{BUCKET}/{urllib.parse.quote(item['key'])}"
    last_error = None
    for attempt in range(retries):
        try:
            request = urllib.request.Request(url, headers={"User-Agent": "WeatherExam/1.0"})
            with urllib.request.urlopen(request, timeout=90) as response:
                data = response.read()
            if len(data) != item["size"]:
                raise IOError(f"size mismatch {len(data)} != {item['size']}")
            if "-" not in item["etag"] and hashlib.md5(data).hexdigest() != item["etag"]:
                raise IOError("md5 mismatch")
            temp = target.with_suffix(target.suffix + ".part")
            temp.write_bytes(data)
            temp.replace(target)
            return name, item["size"], "downloaded"
        except Exception as exc:  # retry public object fetch
            last_error = exc
            time.sleep(1.5 * (attempt + 1))
    raise RuntimeError(f"{name}: {last_error}")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--raw-dir", type=Path, required=True)
    parser.add_argument("--manifest", type=Path, required=True)
    parser.add_argument("--mode", choices=["guide-5series", "all"], default="guide-5series")
    parser.add_argument("--workers", type=int, default=24)
    args = parser.parse_args()
    args.raw_dir.mkdir(parents=True, exist_ok=True)
    args.manifest.parent.mkdir(parents=True, exist_ok=True)

    print("Listing NOAA public bucket ...", flush=True)
    everything = list_objects()
    if args.mode == "guide-5series":
        selected = [i for i in everything if i["key"].rsplit("/", 1)[-1].startswith("5")]
    else:
        selected = everything
    print(f"objects={len(selected)} compressed_bytes={sum(i['size'] for i in selected)}", flush=True)
    with args.manifest.open("w", newline="", encoding="utf-8-sig") as fh:
        writer = csv.DictWriter(fh, fieldnames=["filename", "size_bytes", "s3_key", "etag_md5"])
        writer.writeheader()
        for item in selected:
            writer.writerow({
                "filename": item["key"].rsplit("/", 1)[-1],
                "size_bytes": item["size"],
                "s3_key": item["key"],
                "etag_md5": item["etag"],
            })

    started = time.time()
    done = 0
    downloaded = 0
    bytes_done = 0
    errors: list[str] = []
    with concurrent.futures.ThreadPoolExecutor(max_workers=args.workers) as pool:
        futures = {pool.submit(download_one, item, args.raw_dir): item for item in selected}
        for future in concurrent.futures.as_completed(futures):
            item = futures[future]
            try:
                name, size, status = future.result()
                done += 1
                bytes_done += size
                if status == "downloaded":
                    downloaded += 1
                if done % 500 == 0 or done == len(selected):
                    elapsed = time.time() - started
                    print(f"progress {done}/{len(selected)} downloaded={downloaded} MB={bytes_done/1e6:.1f} elapsed={elapsed:.1f}s", flush=True)
            except Exception as exc:
                errors.append(str(exc))
                print("ERROR", exc, file=sys.stderr, flush=True)
    print(f"finished done={done} downloaded={downloaded} errors={len(errors)} elapsed={time.time()-started:.1f}s", flush=True)
    if errors:
        print("\n".join(errors[:20]), file=sys.stderr)
        raise SystemExit(1)


if __name__ == "__main__":
    main()
