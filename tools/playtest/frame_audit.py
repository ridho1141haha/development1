"""Read-only audit of Unity performance reports. No frame is discarded."""
import argparse
import csv
import math
from pathlib import Path


def audit(directory):
    with (directory / "summary.csv").open(encoding="utf-8-sig", newline="") as f:
        summary, = csv.DictReader(f)
    tag = summary["run_tag"]
    if not tag or any(c in tag for c in "/\\:"):
        raise ValueError("invalid run tag")
    later = count = 0
    worst = 0.0
    with (directory / f"{tag}-frames.csv").open(encoding="utf-8-sig", newline="") as f:
        for row in csv.DictReader(f):
            ms = float(row["frame_ms"])
            if int(row["frame_index"]) != count or not math.isfinite(ms) or ms < 0:
                raise ValueError(f"{tag}: invalid sample at {count}")
            if count == 0:
                first = ms
            else:
                later += ms > 33
                worst = max(worst, ms)
            count += 1
    if count < 2 or count != int(summary["samples"]):
        raise ValueError(f"{tag}: incomplete capture")
    if abs(max(first, worst) - float(summary["worst_ms"])) > 0.002:
        raise ValueError(f"{tag}: peak does not match summary")
    with (directory / f"{tag}-memory.csv").open(encoding="utf-8-sig", newline="") as f:
        checkpoints = {r["label"]: int(r["go_count"]) for r in csv.DictReader(f)}
    return dict(run=tag, resolution=summary["resolution"], samples=count,
                first_ms=first, later_max_ms=worst, later_over_33=later,
                objects_start=checkpoints["post_warmup"], objects_end=checkpoints["end"],
                focus_lost=int(summary["focus_lost"]))


if __name__ == "__main__":
    import sys
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reports", type=Path, nargs="+")
    args = parser.parse_args()
    try:
        results = [audit(p) for p in args.reports]
    except (ValueError, OSError, KeyError) as exc:
        parser.error(str(exc))
    writer = csv.DictWriter(sys.stdout, fieldnames=list(results[0]), lineterminator="\n")
    writer.writeheader()
    writer.writerows(results)
