"""P2B coarse terrain generator for western Laren (pure Python + Pillow, no Unity).

Usage
    python terrain.py OUTPUT_DIR        writes terrain.bin, height.png, slope.png,
                                        profiles.png and metrics.json
    python -m unittest -v test_terrain  (run inside tools/p2b)

Frame matches Unity: X east, +Z north, Y up, metres. 1001 x 1001 samples at 2 m,
X -1250..750, Z -750..1250. Row j = (z + 750) / 2, column i = (x + 1250) / 2.
terrain.bin holds float32 little-endian heights in that row-major order. The 16
sectors (4 x 4, 500 m, 250 cells each) share their edge samples, so seams are
exact by construction. Image row 0 is north; atlas pixels scale by 1.25.
"""
from array import array
from bisect import bisect_left
from hashlib import sha256
from math import sin, exp, hypot, atan, degrees
from pathlib import Path
import json
import random
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageOps
from PIL import __version__ as PIL_VERSION

N = 1001
STEP = 2
X0, Z0 = -1250, -750
X1, Z1 = X0 + STEP * (N - 1), Z0 + STEP * (N - 1)
SECTOR = 250
SEED = 2718
# Half-size (m) of the hole kept free for the P1/P2A core. Covers the 28 x 30 m
# playable floor plus its boundary walls (|x| <= 14.6, |z| <= 15.6).
HOLE = 16
# Route measurements stop this far outside the hole; entry into the walled core is P2B.04.
APPROACH = 24
CHANNEL_X = (-520, 230)
CHANNEL_DEPTH = 0.8
CHANNEL_HALF = 5          # 10 m wide like the old P1 stream (Z -5..5)
FLOOD_RISE = 1.0          # "tergenang" scenario: Rami 1 m above normal
BATU_FLOOD_CLEARANCE = 0.45
# Rami centreline from p2b-atlas.html: M-20 300 C212 243 296 362 458 335 S670 305 820 343.
RAMI_BEZIER = [((-20, 300), (212, 243), (296, 362), (458, 335)),
               ((458, 335), (620, 308), (670, 305), (820, 343))]
FIELDS = [[(329, 462), (469, 470), (471, 524), (326, 530)],
          [(347, 582), (464, 577), (484, 683), (321, 673)]]
# Polylines in p2b-atlas.html pixel space (800 px = 2000 m).
ROUTES = {
    "Batu": [(70, 465), (92, 423), (125, 393), (166, 380), (216, 381), (268, 411),
             (301, 405), (340, 408), (375, 418), (413, 437), (502, 496)],
    "Rendah": [(70, 465), (118, 487), (170, 501), (213, 508), (251, 509),
               (310, 510), (365, 521), (424, 542), (502, 496)],
    "Kapur": [(70, 465), (164, 452), (259, 429), (320, 431), (353, 451),
              (335, 469), (413, 484), (502, 496)],
    "Gerbang": [(0, 552), (496, 552), (554, 549), (800, 532)],
}
ROUTE_COLORS = {"Batu": "#ffe4ab", "Rendah": "#78eeee", "Kapur": "#fa9064", "Gerbang": "#eee1c6"}
# Image-space (grid) pixels.
# Regrade only the mill-channel approaches. Keep the western lowland basin.
BANK_BLEND_M = 14
LANDMARKS = [(88, 582, "Dusun Tanggul"), (335, 514, "Pondok Kapur"), (430, 572, "Sumur"),
             (628, 620, "Kincir"), (505, 786, "Ladang Aldren"), (620, 690, "Gerbang barat"),
             (692, 686, "Gandum Emas"), (792, 434, "Lumbung")]


def pixels(path):
    return [(round(u * 1.25), round(v * 1.25)) for u, v in path]


def to_xz(i, j):
    return X0 + STEP * i, Z0 + STEP * j


def smooth(t):
    t = min(1, max(0, t))
    return t * t * (3 - 2 * t)


def surface(x):
    """Rami water level; falls eastward so the river flows east."""
    return -0.18 - x * 0.001


def _rami_table():
    pts = []
    for p0, p1, p2, p3 in RAMI_BEZIER:
        for k in range(0 if not pts else 1, 401):
            s = k / 400
            m = 1 - s
            u = m ** 3 * p0[0] + 3 * m * m * s * p1[0] + 3 * m * s * s * p2[0] + s ** 3 * p3[0]
            v = m ** 3 * p0[1] + 3 * m * m * s * p1[1] + 3 * m * s * s * p2[1] + s ** 3 * p3[1]
            pts.append((X0 + 2.5 * u, Z1 - 2.5 * v))
    return [p[0] for p in pts], [p[1] for p in pts]


_RX, _RZ = _rami_table()


def river(x):
    """Rami centreline Z (north of the core), interpolated from the atlas curve."""
    k = min(max(bisect_left(_RX, x), 1), len(_RX) - 1)
    x0, x1 = _RX[k - 1], _RX[k]
    return _RZ[k - 1] + (_RZ[k] - _RZ[k - 1]) * (x - x0) / (x1 - x0)


def channel_axis(x):
    """Local mill-channel hypothesis; meets the old core stream at Z = 0."""
    return 55 * smooth((-x - 35) / 440) + 163 * smooth((x - 35) / 195)


def channel_bed(x):
    """Bed falls eastward; water (bed + 0.8) equals the P1 stream level -0.18 at X = 0."""
    return -0.98 - 0.0008 * x


def rendah_target(x, phase):
    """Keep the low road near water level; it floods during the +1 m test rise."""
    return max(0.2, surface(x) + 0.4 + 0.3 * sin(x / 53 + phase))


def point_in(poly, u, v):
    inside = False
    for (u0, v0), (u1, v1) in zip(poly, poly[1:] + poly[:1]):
        if (v0 > v) != (v1 > v) and u < u0 + (u1 - u0) * (v - v0) / (v1 - v0):
            inside = not inside
    return inside


def in_hole(x, z, margin=0):
    return abs(x) <= HOLE + margin and abs(z) <= HOLE + margin


def hole_cell(x, z):
    """Cell with min corner (x, z) is omitted by the Unity preview."""
    return -HOLE <= x < HOLE and -HOLE <= z < HOLE


def protected_sample(x, z):
    """Lock the P2A approach, world boundary and each landmark footing."""
    return (in_hole(x, z, 8) or x in (X0, X1) or z in (Z0, Z1)
            or any(abs(x - (X0 + u * STEP)) <= 6 and abs(z - (Z1 - v * STEP)) <= 6
                   for u, v, _ in LANDMARKS))


def grade_channel_banks(a):
    """Round dry banks only. Connected water, the bed and the P2A join stay fixed."""
    for x in range(CHANNEL_X[0] + STEP, CHANNEL_X[1], STEP):
        axis = channel_axis(x)
        level = channel_bed(x) + CHANNEL_DEPTH
        # The east elbow is the steepest part. Taper out at the core and channel endpoints.
        blend = smooth((x - 24) / 36) * smooth((CHANNEL_X[1] - x) / 28)
        if not blend:
            continue
        i = (x - X0) // STEP
        axis_row = round((axis - Z0) / STEP)
        for direction in (-1, 1):
            rows = range(axis_row, axis_row + direction * 23, direction)
            wet_edge = next((j - direction for j in rows if a[j * N + i] >= level), None)
            if wet_edge is None:
                continue
            span = round(BANK_BLEND_M / STEP)
            outer = wet_edge + direction * span
            bank_top = a[outer * N + i]
            for offset in range(1, span):
                j = wet_edge + direction * offset
                k = j * N + i
                z = Z0 + STEP * j
                if a[k] >= level and not protected_sample(x, z):
                    target = level + max(0.0, bank_top - level) * smooth(offset / span)
                    a[k] += (min(a[k], target) - a[k]) * blend


def drain_isolated_channel_pockets(a):
    """Feather the dry western bank depressions to the Rami datum.

    A level comparison alone cannot model a pond. Keep the western closed
    lowland and connected water intact. Correct just the shallow pockets
    left by the artificial channel's bank cut outside its wet cross-section.
    """
    wet = all_water(a)
    for x in range(CHANNEL_X[0] + STEP, -24, STEP):
        i = (x - X0) // STEP
        axis = channel_axis(x)
        level = surface(x)
        lo = max(0, int((axis - 34 - Z0) / STEP))
        hi = min(N, int((axis + 34 - Z0) / STEP) + 1)
        for j in range(lo, hi):
            k = j * N + i
            z = Z0 + STEP * j
            if not wet[k] and 0 < level - a[k] <= .1 and not protected_sample(x, z):
                a[k] = level + .002


def generate(seed=SEED, *, regrade=True):
    phase = random.Random(seed).random() * 6.28
    ridge = Image.new("L", (N, N))
    ImageDraw.Draw(ridge).line(pixels(ROUTES["Kapur"]), 255, 34, joint="curve")
    mask = ridge.filter(ImageFilter.GaussianBlur(9)).load()
    soft_ridge = ridge.filter(ImageFilter.GaussianBlur(11)).load()
    low = Image.new("L", (N, N))
    low_draw = ImageDraw.Draw(low)
    low_points = pixels(ROUTES["Rendah"])
    low_draw.line(low_points, 255, 30, joint="curve")
    for u, v in (low_points[0], low_points[-1]):
        low_draw.ellipse((u - 15, v - 15, u + 15, v + 15), fill=255)
    lowm = low.filter(ImageFilter.GaussianBlur(10)).load()
    batu = Image.new("L", (N, N))
    ImageDraw.Draw(batu).line(pixels(ROUTES["Batu"][1:-1]), 255, 28, joint="curve")
    batum = batu.filter(ImageFilter.GaussianBlur(10)).load()
    fields = Image.new("L", (N, N))
    field_draw = ImageDraw.Draw(fields)
    for poly in FIELDS:
        field_draw.polygon(pixels(poly), fill=255)
    fieldm = fields.filter(ImageFilter.MaxFilter(31)).filter(ImageFilter.GaussianBlur(9)).load()
    rz = [river(X0 + STEP * i) for i in range(N)]
    heights = array("f")
    for j in range(N):
        z = Z0 + STEP * j
        for i in range(N):
            x = X0 + STEP * i
            west = exp(-((x + 1020) / 470) ** 2)
            hills = west * (29 * exp(-((z - 1070) / 320) ** 2) + 21 * exp(-((z + 720) / 210) ** 2))
            h = 1.6 + hills + (0.65 + hills * .09) * sin(x / 76 + phase) * sin(z / 67)
            ridge_row = N - 1 - j
            ridge_weight = mask[i, ridge_row]
            if (regrade and ridge_weight != soft_ridge[i, ridge_row] and not protected_sample(x, z)
                    and not (CHANNEL_X[0] < x < CHANNEL_X[1] and abs(z - channel_axis(x)) < 46)):
                ridge_weight = soft_ridge[i, ridge_row]
            h += 7.2 * ridge_weight / 255
            bw = batum[i, N - 1 - j] / 255
            batu_target = surface(x) + FLOOD_RISE + BATU_FLOOD_CLEARANCE
            h += (batu_target - h) * bw
            w = lowm[i, N - 1 - j] / 255
            h += (rendah_target(x, phase) - h) * w
            fw = fieldm[i, N - 1 - j] / 255
            h += (2.0 - h) * fw
            # Flush with the old floor (Y = 0) at the hole edge.
            h *= smooth((max(abs(x), abs(z)) - HOLE) / 80)
            d = abs(z - rz[i])
            if d < 95:
                bed = surface(x) - 2
                h = bed + (h - bed) * smooth((d - 45) / 50)
            if CHANNEL_X[0] < x < CHANNEL_X[1]:
                cut = smooth((x - CHANNEL_X[0]) / 45) * smooth((CHANNEL_X[1] - x) / 45)
                width = 3 + 22 * smooth((-x - 60) / 180)
                h += (channel_bed(x) - h) * cut * (1 - smooth((abs(z - channel_axis(x)) - CHANNEL_HALF) / width))
            heights.append(h)
    if regrade:
        grade_channel_banks(heights)
        drain_isolated_channel_pockets(heights)
    return heights


def flood(a, seeds, level, blocked=None):
    """4-connected fill of samples below level[i] (per column), starting at seeds."""
    mask = bytearray(N * N)
    stack = [k for k in seeds if a[k] < level[k % N]]
    for k in stack:
        mask[k] = 1
    while stack:
        k = stack.pop()
        i = k % N
        for n in (k - 1 if i else -1, k + 1 if i < N - 1 else -1, k - N, k + N):
            if 0 <= n < N * N and not mask[n] and a[n] < level[n % N] and not (blocked and blocked[n]):
                mask[n] = 1
                stack.append(n)
    return mask


def hole_mask():
    m = bytearray(N * N)
    for j in range(N):
        for i in range(N):
            if in_hole(*to_xz(i, j)):
                m[j * N + i] = 1
    return m


def river_mask(a, west_only=False):
    level = [surface(X0 + STEP * i) for i in range(N)]
    cols = [0] if west_only else range(N)
    seeds = [round((river(X0 + STEP * i) - Z0) / STEP) * N + i for i in cols]
    return flood(a, seeds, level)


def channel_axis_samples(lo, hi):
    """Grid indices on the channel axis for lo <= x <= hi (even metres)."""
    return [round((channel_axis(x) - Z0) / STEP) * N + (x - X0) // STEP for x in range(lo, hi + 1, STEP)]


def channel_mask(a, seed_x):
    level = [channel_bed(X0 + STEP * i) + CHANNEL_DEPTH for i in range(N)]
    return flood(a, channel_axis_samples(seed_x, seed_x), level, hole_mask())


def slopes(a):
    s = array("f", bytes(4 * N * N))
    for j in range(N):
        for i in range(N):
            k = j * N + i
            l, r = (k - 1 if i else k), (k + 1 if i < N - 1 else k)
            d, u = (k - N if j else k), (k + N if j < N - 1 else k)
            gx = (a[r] - a[l]) / (STEP * (r - l))
            gz = (a[u] - a[d]) / (STEP * (u - d) / N)
            s[k] = degrees(atan(hypot(gx, gz)))
    return s


def route_profile(a, path, water=None):
    """[(distance m, height, is_water)] along the polyline, stopping at the core hole."""
    pts, dist, out = pixels(path), 0.0, []
    for (u, v), (s, t) in zip(pts, pts[1:]):
        seg = hypot(s - u, t - v)
        count = max(1, round(seg))
        for k in range(count + 1):
            if k == 0 and out:
                continue
            i, j = round(u + (s - u) * k / count), N - 1 - round(v + (t - v) * k / count)
            x, z = to_xz(i, j)
            if in_hole(x, z, APPROACH):
                return out
            idx = j * N + i
            out.append((dist + STEP * seg * k / count, a[idx], bool(water and water[idx]),
                        a[idx] < surface(x) + FLOOD_RISE))
        dist += STEP * seg
    return out


def route_stats(profile):
    grades, crossings, prev_wet = [], 0, False
    for (d0, h0, w0, _), (d1, h1, w1, _) in zip(profile, profile[1:]):
        if w1 and not prev_wet:
            crossings += 1
        prev_wet = w1
        if not (w0 or w1) and d1 > d0:
            grades.append(abs(h1 - h0) / (d1 - d0))
    hs = [p[1] for p in profile]
    return {
        "length_m": round(profile[-1][0], 1),
        "max_grade_deg": round(degrees(atan(max(grades))), 2),
        "p95_grade_deg": round(degrees(atan(sorted(grades)[int(.95 * len(grades))])), 2),
        "min_y": round(min(hs), 2),
        "max_y": round(max(hs), 2),
        "mean_y": round(sum(hs) / len(hs), 2),
        "share_below_1m": round(sum(h < 1 for h in hs) / len(hs), 3),
        "share_in_5_9m": round(sum(5 <= h <= 9 for h in hs) / len(hs), 3),
        "share_flooded_rise_1m": round(sum(p[3] for p in profile) / len(profile), 3),
        "water_crossings": crossings,
    }


def field_heights(a, wet):
    """Dry heights inside each atlas field polygon."""
    out = []
    for poly in FIELDS:
        g = [(u * 1.25, v * 1.25) for u, v in poly]
        us, vs = [p[0] for p in g], [p[1] for p in g]
        hs = []
        for v in range(int(min(vs)), int(max(vs)) + 1):
            for u in range(int(min(us)), int(max(us)) + 1):
                k = (N - 1 - v) * N + u
                x, z = to_xz(u, N - 1 - v)
                channel_margin = CHANNEL_HALF + 4
                near_channel = CHANNEL_X[0] < x < CHANNEL_X[1] and abs(z - channel_axis(x)) < channel_margin
                if point_in(g, u, v) and not wet[k] and not near_channel:
                    hs.append(a[k])
        out.append(hs)
    return out


def all_water(a):
    river_m = river_mask(a)
    west = channel_mask(a, CHANNEL_X[0] + 60)
    east = channel_mask(a, CHANNEL_X[1] - 60)
    return bytearray(r | w | e for r, w, e in zip(river_m, west, east))


def seam_stats(a):
    seam = interior = 0.0
    for j in range(N):
        for i in range(N - 1):
            dx = abs(a[j * N + i + 1] - a[j * N + i])
            dz = abs(a[(i + 1) * N + j] - a[i * N + j])
            if (i + 1) % SECTOR == 0 or i % SECTOR == 0:
                seam = max(seam, dx, dz)
            interior = max(interior, dx, dz)
    return round(seam, 3), round(interior, 3)


def to_bytes(a):
    b = array("f", a)
    if sys.byteorder != "little":
        b.byteswap()
    return b.tobytes()


def metrics(a, s, water, seed=SEED):
    first = [(a[k], s[k]) for k in range(N * N)
             if abs(to_xz(k % N, k // N)[0]) <= 250 and abs(to_xz(k % N, k // N)[1]) <= 250
             and not in_hole(*to_xz(k % N, k // N))]
    fs = sorted(v for _, v in first)
    seam, interior = seam_stats(a)
    lone = sum(1 for k in range(N * N) if not water[k]
               and not in_hole(*to_xz(k % N, k // N)) and a[k] < surface(X0 + STEP * (k % N)))
    return {
        "seed": seed, "pillow": PIL_VERSION, "grid": [N, N], "step_m": STEP,
        "extent_x": [X0, X1], "extent_z": [Z0, Z1], "sectors": 16, "hole_half_m": HOLE,
        "sha256": sha256(to_bytes(a)).hexdigest(),
        "y_min": round(min(a), 3), "y_max": round(max(a), 3),
        "first_area_250m": {"y_min": round(min(h for h, _ in first), 2), "y_max": round(max(h for h, _ in first), 2),
                            "slope_p95_deg": round(fs[int(.95 * len(fs))], 2), "slope_max_deg": round(fs[-1], 2)},
        "seam_step_max_m": seam, "any_step_max_m": interior,
        "water_cells": sum(water), "below_rami_level_unconnected_cells": lone,
        "fields_dry_y": [[round(min(f), 2), round(max(f), 2)] for f in field_heights(a, water)],
        "routes": {n: route_stats(route_profile(a, p, water)) for n, p in ROUTES.items()},
    }


def draw_overlay(img, water=None):
    draw = ImageDraw.Draw(img)
    for k in range(SECTOR, N - 1, SECTOR):
        draw.line((k, 0, k, N - 1), "#d8dfc0")
        draw.line((0, k, N - 1, k), "#d8dfc0")
    for name, path in ROUTES.items():
        draw.line(pixels(path), ROUTE_COLORS[name], 4)
        u, v = pixels(path)[1 if name == "Gerbang" else 2]
        draw.text((u, v + 4), name, "white", stroke_width=2, stroke_fill="#263b38")
    for x, y, name in LANDMARKS:
        draw.ellipse((x - 4, y - 4, x + 4, y + 4), "#ffedcc")
        draw.text((x + 7, y - 18), name, "white", font_size=14, stroke_width=2, stroke_fill="#263b38")
    c, r = (0 - X0) // STEP, HOLE // STEP
    draw.rectangle((c - r, c - r, c + r, c + r), outline="#ff4fd8", width=2)
    draw.rectangle((c - 125, c - 125, c + 125, c + 125), outline="white", width=1)
    return draw


def export(a, out, seed=SEED):
    out.mkdir(parents=True, exist_ok=True)
    (out / "terrain.bin").write_bytes(to_bytes(a))
    water = all_water(a)
    s = slopes(a)

    gray = Image.new("L", (N, N))
    gray.putdata([round(255 * smooth((h + 4) / 30)) for h in a])
    color = ImageOps.colorize(gray, "#204c45", "#f1d195", "#829f64", midpoint=60)
    shade = Image.new("L", (N, N))
    shade.putdata([round(255 * (1 - 0.45 * min(1, v / 35))) for v in s])
    img = ImageChops.multiply(color, shade.convert("RGB"))
    wet = Image.new("L", (N, N))
    wet.putdata([180 if water[k] else 0 for k in range(N * N)])
    img.paste(Image.new("RGB", (N, N), "#2f86a8"), mask=wet)
    img = img.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    draw = draw_overlay(img)
    draw.text((20, 18), "P2B seed 2718 | +Z north ^ | grid 500 m | magenta = protected core 32 m | white = first area +-250 m",
              "white", font_size=16, stroke_width=2, stroke_fill="#263b38")
    draw.text((60, 360), "RAMI  --->", "white", font_size=18, stroke_width=2, stroke_fill="#263b38")
    img.save(out / "height.png")

    bands = [(8, "#5f9c4c"), (15, "#d8d05a"), (25, "#e89a3c"), (90, "#c8452f")]
    slope_img = Image.new("RGB", (N, N))
    palette = [next(col for lim, col in bands if v < lim) for v in s]
    slope_img.putdata([tuple(int(c[p:p + 2], 16) for p in (1, 3, 5)) for c in palette])
    slope_img = slope_img.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    d = draw_overlay(slope_img)
    d.text((20, 18), "Slope deg: green <8 | yellow 8-15 | orange 15-25 | red >25", "white", font_size=16,
           stroke_width=2, stroke_fill="#263b38")
    slope_img.save(out / "slope.png")

    W, H, pad = 1000, 520, 50
    chart = Image.new("RGB", (W, H), "#1d2b2a")
    cd = ImageDraw.Draw(chart)
    profiles = {n: route_profile(a, p, water) for n, p in ROUTES.items()}
    dmax = max(p[-1][0] for p in profiles.values())
    ylo, yhi = -2, 14
    px = lambda dd: pad + (W - 2 * pad) * dd / dmax
    py = lambda hh: H - pad - (H - 2 * pad) * (hh - ylo) / (yhi - ylo)
    for yy in range(ylo, yhi + 1, 2):
        cd.line((pad, py(yy), W - pad, py(yy)), "#33504c")
        cd.text((8, py(yy) - 8), f"{yy} m", "#c9d6c4", font_size=13)
    for dd in range(0, int(dmax) + 1, 250):
        cd.text((px(dd) - 12, H - pad + 8), f"{dd} m", "#c9d6c4", font_size=13)
    for n, prof in profiles.items():
        cd.line([(px(p[0]), py(p[1])) for p in prof], ROUTE_COLORS[n], 2)
        for p in prof:
            if p[3]:
                cd.ellipse((px(p[0]) - 1, py(p[1]) - 1, px(p[0]) + 1, py(p[1]) + 1), "#3aa7e0")
    for k, n in enumerate(profiles):
        cd.text((pad + 10 + 130 * k, 12), n, ROUTE_COLORS[n], font_size=16)
    cd.text((W - 470, 12), "start -> 40 m core box | blue dots: flooded if Rami +1 m", "#c9d6c4", font_size=14)
    chart.save(out / "profiles.png")

    m = metrics(a, s, water, seed)
    (out / "metrics.json").write_text(json.dumps(m, indent=2), encoding="utf-8")
    return m


if __name__ == "__main__":
    if len(sys.argv) not in (2, 3):
        raise SystemExit("usage: python terrain.py OUTPUT_DIR [SEED]")
    seed = int(sys.argv[2]) if len(sys.argv) == 3 else SEED
    data = generate(seed)
    print(json.dumps(export(data, Path(sys.argv[1]).resolve(), seed), indent=2))
