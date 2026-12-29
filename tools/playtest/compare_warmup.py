"""Compare matched captures descriptively, without attributing spikes to warmup."""
import argparse
import csv
import math
import re
from pathlib import Path

if __package__:
    from .frame_audit import audit
else:
    from frame_audit import audit


FIELDS = ("scenario_id", "scenario", "resolution", "preset", "preset_desc",
          "cap_fps", "gpu_api", "vsync")
MARKER = "[RAVELDIS_PERF] Started"


def settings(directory, row):
    path = directory / "player.log"
    if not path.exists():
        return None
    with path.open(encoding="utf-8-sig", errors="replace") as log:
        starts = [line.partition(MARKER)[2].strip() for line in log if MARKER in line]
    if not starts:
        return None
    prefix = ("{run_tag} | {scenario_id} ({scenario}) | {resolution} | "
              "capFps={cap_fps} | preset={preset_desc} | ").format_map(row)
    pattern = re.escape(prefix) + r"warmup=(\d+(?:[.,]\d+)?)s \| duration=(\d+(?:[.,]\d+)?)s"
    match = re.fullmatch(pattern, starts[0])
    if len(starts) != 1 or not match:
        raise ValueError(f"{row['run_tag']}: ambiguous or inconsistent Started log")
    values = tuple(float(v.replace(",", ".")) for v in match.groups())
    if not all(math.isfinite(v) and v > 0 for v in values):
        raise ValueError("invalid logged timing")
    return values


def capture(directory):
    result = audit(directory)
    tag = result["run"]
    with (directory / "summary.csv").open(encoding="utf-8-sig", newline="") as f:
        row, = csv.DictReader(f)
    if result["focus_lost"] or not re.fullmatch(r"PERF-\d+", row["scenario_id"]):
        raise ValueError(f"{tag}: focus loss or invalid PERF scenario")
    if any(not row[k].strip() for k in FIELDS) or not math.isfinite(float(row["worst_ms"])):
        raise ValueError(f"{tag}: incomplete metadata")
    with (directory / f"{tag}-frames.csv").open(encoding="utf-8-sig", newline="") as f:
        frames = [float(r["frame_ms"]) for r in csv.DictReader(f)]
    seconds = math.fsum(frames) / 1000
    logged = settings(directory, row)
    if seconds <= 0 or (logged and abs(seconds - logged[1]) > 0.05 * logged[1]):
        raise ValueError(f"{tag}: invalid measured duration")
    spikes = [(i, ms) for i, ms in enumerate(frames) if i and ms > 33]
    return dict(result, metadata={k: row[k] for k in FIELDS}, seconds=seconds,
                logged=logged, spikes=spikes)


def compare(short, long):
    if min(len(short), len(long)) < 2:
        raise ValueError("need at least two reports per group")
    runs = [dict(capture(path), group=group)
            for group, paths in (("short", short), ("long", long)) for path in paths]
    if len({r["run"] for r in runs}) != len(runs):
        raise ValueError("duplicate run tag")
    for key in FIELDS:
        if len({r["metadata"][key] for r in runs}) != 1:
            raise ValueError(f"mismatched {key}")
    times = [r["seconds"] for r in runs]
    if max(times) > min(times) * 1.05:
        raise ValueError("measured durations differ by more than 5%")
    if len({r["logged"][1] for r in runs if r["logged"]}) > 1:
        raise ValueError("mismatched logged duration")
    warmups = {}
    for r in runs:
        if r["logged"]:
            value = r["logged"][0]
            if warmups.setdefault(r["group"], value) != value:
                raise ValueError("inconsistent warmup within group")
    if len(warmups) == 2 and warmups["short"] >= warmups["long"]:
        raise ValueError("short warmup must be less than long warmup")
    return runs


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for group in ("short", "long"):
        parser.add_argument("--" + group, required=True, type=Path, nargs="+")
    args = parser.parse_args()
    try:
        runs = compare(args.short, args.long)
    except (ValueError, OSError, KeyError, TypeError, AttributeError, OverflowError, csv.Error) as exc:
        parser.error(str(exc))
    print(" | ".join(f"{k}={v}" for k, v in runs[0]["metadata"].items()))
    print("Descriptive only. First frame separate from later spikes (>33 ms, index:ms).")
    for r in runs:
        timing = ("warmup=%gs duration=%gs" % r["logged"] if r["logged"]
                  else "warmup/duration unverified (no Started record)")
        spikes = " ".join(f"{i}:{ms:.3f}" for i, ms in r["spikes"]) or "none"
        print(f"{r['group']} {r['run']} {timing} measured={r['seconds']:.4f}s "
              f"first={r['first_ms']:.3f}ms later_max={r['later_max_ms']:.3f}ms "
              f"later_count={r['later_over_33']} [{spikes}]")


if __name__ == "__main__":
    main()