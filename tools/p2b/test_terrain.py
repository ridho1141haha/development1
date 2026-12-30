"""Unity-free acceptance checks for the P2B coarse terrain (python -m unittest -v test_terrain)."""
from pathlib import Path
import re
import tempfile
import unittest

import terrain as t

ROOT = Path(__file__).resolve().parents[2]
GRAYBOX = ROOT / "unity/Raveldis/Assets/Raveldis/P1/World/GrayboxWorld.cs"
PREVIEW = ROOT / "unity/Raveldis/Assets/Editor/P2B/TerrainPreview.cs"
A = t.generate(t.SEED)
RIVER = t.river_mask(A)
WATER = t.all_water(A)
BASELINE = t.generate(t.SEED, regrade=False)
BASELINE_WATER = t.all_water(BASELINE)


def at(x, z):
    return A[((z - t.Z0) // t.STEP) * t.N + (x - t.X0) // t.STEP]


class Determinism(unittest.TestCase):
    def test_same_seed_same_bytes_other_seed_differs(self):
        self.assertEqual(t.to_bytes(A), t.to_bytes(t.generate(t.SEED)))
        self.assertNotEqual(t.to_bytes(A), t.to_bytes(t.generate(t.SEED + 1)))

    def test_bin_roundtrip(self):
        with tempfile.TemporaryDirectory() as d:
            p = Path(d) / "terrain.bin"
            p.write_bytes(t.to_bytes(A))
            self.assertEqual(p.stat().st_size, t.N * t.N * 4)
            self.assertEqual(p.read_bytes(), t.to_bytes(A))


class Bounds(unittest.TestCase):
    def test_extent_and_sectors(self):
        self.assertEqual((t.X0, t.X1, t.Z0, t.Z1), (-1250, 750, -750, 1250))
        self.assertEqual((t.N - 1) % t.SECTOR, 0)
        self.assertEqual(t.SECTOR * t.STEP, 500)
        self.assertEqual(((t.N - 1) // t.SECTOR) ** 2, 16)

    def test_elevation_range(self):
        self.assertEqual(len(A), t.N * t.N)
        self.assertTrue(all(-4 < h < 35 for h in A))
        self.assertLess(min(A), 0)          # river bed below the old floor
        self.assertGreater(max(A), 15)      # western hills 15-35 m (p2b-terrain.md)


class Seams(unittest.TestCase):
    def tile_vertices(self, col, row):
        """Mirror of TerrainPreview.cs: tile (col,row) covers indices col*250..col*250+250."""
        return {(u, v): (t.X0 + t.STEP * (col * t.SECTOR + u), A[(row * t.SECTOR + v) * t.N + col * t.SECTOR + u],
                         t.Z0 + t.STEP * (row * t.SECTOR + v))
                for v in range(t.SECTOR + 1) for u in range(t.SECTOR + 1) if u in (0, t.SECTOR) or v in (0, t.SECTOR)}

    def test_shared_edges_are_identical(self):
        tiles = {(c, r): self.tile_vertices(c, r) for c in range(4) for r in range(4)}
        for (c, r), verts in tiles.items():
            if c < 3:
                right = tiles[(c + 1, r)]
                for v in range(t.SECTOR + 1):
                    self.assertEqual(verts[(t.SECTOR, v)], right[(0, v)])
            if r < 3:
                up = tiles[(c, r + 1)]
                for u in range(t.SECTOR + 1):
                    self.assertEqual(verts[(u, t.SECTOR)], up[(u, 0)])
        self.assertEqual(tiles[(3, 3)][(t.SECTOR, t.SECTOR)][0::2], (750, 1250))

    def test_no_cliff_on_sector_lines(self):
        seam, anywhere = t.seam_stats(A)
        self.assertLess(seam, 1.2)          # < 31 deg over one 2 m step
        self.assertLessEqual(seam, anywhere)


class Water(unittest.TestCase):
    def test_rami_north_flows_east_and_is_continuous(self):
        west_only = t.river_mask(A, west_only=True)
        for i in range(t.N):
            x = t.X0 + t.STEP * i
            c = round((t.river(x) - t.Z0) / t.STEP)
            self.assertTrue(west_only[c * t.N + i], f"Rami broken at x={x}")
            self.assertGreater(t.river(x), 250)                  # north of the first area
            if i:
                self.assertLess(t.surface(x), t.surface(x - t.STEP))
                self.assertLessEqual(abs(c - prev), 1)
            prev = c

    def test_rami_does_not_leak(self):
        for k in range(t.N * t.N):
            if RIVER[k]:
                x, z = t.to_xz(k % t.N, k // t.N)
                self.assertLess(abs(z - t.river(x)), 95, f"leak at {x},{z}")

    def test_rami_follows_atlas(self):
        # Atlas anchors (px -> m): curve start, mid knot and Lumbung bank.
        self.assertAlmostEqual(t.river(-1300), 500, delta=1)
        self.assertAlmostEqual(t.river(-1250 + 2.5 * 458), 1250 - 2.5 * 335, delta=1)
        self.assertLess(t.river(335) - 71, 382 + 11)   # atlas pixel rounding at Lumbung's south-bank marker

    def test_mill_channel_reaches_core_on_both_sides(self):
        for lo, hi, seed in ((t.CHANNEL_X[0] + 60, -t.HOLE - 2, t.CHANNEL_X[0] + 60),
                             (t.HOLE + 2, t.CHANNEL_X[1] - 60, t.CHANNEL_X[1] - 60)):
            m = t.channel_mask(A, seed)
            for k in t.channel_axis_samples(lo, hi):
                self.assertTrue(m[k], f"channel gap at x={t.to_xz(k % t.N, k // t.N)[0]}")
            for k in range(t.N * t.N):
                if m[k]:
                    x, z = t.to_xz(k % t.N, k // t.N)
                    self.assertLess(abs(z - t.channel_axis(x)), 45)
                    self.assertFalse(RIVER[k])
        def disconnected(heights):
            return {k for k, h in enumerate(heights)
                    if not WATER[k] and not t.in_hole(*t.to_xz(k % t.N, k // t.N))
                    and h < t.surface(t.X0 + t.STEP * (k % t.N))}
        before, after = disconnected(BASELINE), disconnected(A)
        self.assertEqual((len(before), len(after)), (709, 628))
        self.assertTrue(after < before)
        self.assertTrue(all(A[k] == BASELINE[k] for k in after))
        self.assertLess(t.channel_bed(t.CHANNEL_X[1]), t.channel_bed(t.CHANNEL_X[0]))
        self.assertEqual(WATER, BASELINE_WATER)
        for k, wet in enumerate(WATER):
            if wet:
                self.assertEqual(A[k], BASELINE[k], k)
        self.assertAlmostEqual(t.channel_bed(0) + t.CHANNEL_DEPTH, -0.18, places=6)  # P1 RiverSurfaceY


class ProtectedCore(unittest.TestCase):
    def test_hole_covers_p1_floor_and_walls(self):
        src = GRAYBOX.read_text(encoding="utf-8")
        hx = float(re.search(r"PlayableHalfWidthX = ([\d.]+)f", src).group(1))
        hz = float(re.search(r"PlayableHalfLengthZ = ([\d.]+)f", src).group(1))
        wall = float(re.search(r"wallThickness = ([\d.]+)f", src).group(1))
        self.assertEqual((hx, hz), (14.0, 15.0))
        outer_x = max(hx + wall * 0.5 - 0.1 + wall / 2, hx + wall)
        outer_z = max(hz + wall * 0.5 - 0.1 + wall / 2, hz + wall)
        self.assertLess(outer_x, t.HOLE)
        self.assertLess(outer_z, t.HOLE)
        # Every preview cell outside the hole stays clear of the wall footprint.
        for x in range(-30, 30, t.STEP):
            for z in range(-30, 30, t.STEP):
                overlaps = x < outer_x and x + t.STEP > -outer_x and z < outer_z and z + t.STEP > -outer_z
                if overlaps:
                    self.assertTrue(t.hole_cell(x, z), (x, z))

    def test_preview_uses_same_hole(self):
        src = PREVIEW.read_text(encoding="utf-8")
        self.assertIn(f"Hole = {t.HOLE}", src)
        self.assertIn("x >= -Hole && x < Hole && z >= -Hole && z < Hole", src)

    def test_hole_ring_is_flush_and_dry(self):
        for k, (before, after) in enumerate(zip(BASELINE, A)):
            if before != after:
                self.assertFalse(t.protected_sample(*t.to_xz(k % t.N, k // t.N)))
        ring = {(x, z) for s in range(-t.HOLE, t.HOLE + 1, t.STEP) for e in (-t.HOLE, t.HOLE)
                for x, z in ((s, e), (e, s))}
        for x, z in ring:
            self.assertFalse(RIVER[((z - t.Z0) // t.STEP) * t.N + (x - t.X0) // t.STEP])
            mouth = abs(x) == t.HOLE and abs(z) < 8      # mill channel meets the old stream (Z -5..5)
            if mouth:
                self.assertLess(at(x, z), 0)
            else:
                self.assertEqual(at(x, z), 0.0, (x, z))   # flush with the P1 floor top (Y = 0)


class Routes(unittest.TestCase):
    STATS = {n: t.route_stats(t.route_profile(A, p, WATER)) for n, p in t.ROUTES.items()}

    def test_routes_are_walkable(self):
        slope = t.slopes(A)
        approach_slopes = (slope[(z - t.Z0) // t.STEP * t.N + (x - t.X0) // t.STEP]
                           for z in range(-250, 251, t.STEP) for x in range(-250, 251, t.STEP)
                           if not t.in_hole(x, z))
        self.assertLess(max(approach_slopes), 36)
        baseline_kapur = t.route_stats(t.route_profile(BASELINE, t.ROUTES["Kapur"]))
        self.assertLess(self.STATS["Kapur"]["max_grade_deg"], baseline_kapur["max_grade_deg"])
        for name, s in self.STATS.items():
            self.assertLess(s["max_grade_deg"], 5 if name == "Gerbang" else 25, (name, s))
            self.assertEqual(s["water_crossings"], 0, (name, s))

    def test_route_character_matches_atlas(self):
        s = self.STATS
        self.assertGreater(s["Batu"]["length_m"], s["Kapur"]["length_m"])          # Batu memutar
        self.assertGreater(s["Rendah"]["share_flooded_rise_1m"], 0.5)               # rawan genangan
        for safe in ("Batu", "Kapur"):
            self.assertLess(s[safe]["share_flooded_rise_1m"], 0.2, safe)
        self.assertGreaterEqual(s["Rendah"]["min_y"], 0)                            # jalan rendah 0-3 m
        self.assertLessEqual(s["Rendah"]["max_y"], 3)
        self.assertGreaterEqual(s["Kapur"]["share_in_5_9m"], 0.55)                   # more than half follows the 5-9 m ridge
        self.assertLessEqual(s["Kapur"]["max_y"], 9.5)

    def test_fields_are_low_and_dry(self):
        for hs in t.field_heights(A, WATER):
            self.assertGreater(len(hs), 1000)
            self.assertGreaterEqual(min(hs), -0.05)                                  # ladang 0-4 m
            self.assertLessEqual(max(hs), 4)


if __name__ == "__main__":
    unittest.main()
