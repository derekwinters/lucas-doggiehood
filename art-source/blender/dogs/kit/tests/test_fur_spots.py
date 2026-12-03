"""The optional FUR_SPOTS breed field paints a fixed list of small round spots (a Dalmatian's) into
the coat's dark channel; without it a breed gets exactly the masks it got before.

  python3 art-source/blender/dogs/kit/tests/test_fur_spots.py               (a few seconds)

Plain Python (unittest, numpy, Pillow); no Blender. Each case imports kit/dh_dog_tex.py in its own
process (one breed per process) with the Golden's breed.py copied into a temporary folder, with or
without a FUR_SPOTS line appended, and runs fur_masks() on a fixed set of texels: a random cloud
plus a dense cluster around the probe spot's centre.

A spot is (x, y, z, r) in authored coordinates (the same frame as FUR_PATCHES): every texel of the
spot's regions within r of the centre (a ball, so a centre on the surface paints a disc of radius
r) has its dark channel raised to the spot's strength, with an edge `soft` m wide that the coat's
low-frequency noise may move by up to `wobble` m. The feathering channel is never touched.
"""
import json
import os
import shutil
import subprocess
import sys
import tempfile
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
KIT = os.path.dirname(TESTS)
GOLDEN = os.path.join(os.path.dirname(KIT), "golden-retriever")

C = (0.10, 0.20, 1.00)          # the probe spot's centre
R = 0.05                        # its radius
SOFT = 0.006                    # its edge (half width)

PROBE = r'''
import hashlib, json, sys
sys.path.insert(0, %(kit)r)
import numpy as np
import dh_dog_tex as T
rng = np.random.default_rng(5)
n = 4000
c = np.array(%(c)r)
P = np.vstack([np.column_stack([rng.uniform(-0.3, 0.3, n), rng.uniform(-0.9, 0.9, n), rng.uniform(0.0, 1.8, n)]),
               c + rng.uniform(-0.1, 0.1, (n, 3))])
m = len(P)
N = rng.normal(size=(m, 3)); N /= np.linalg.norm(N, axis=1, keepdims=True)
A = rng.random((m, len(T.ATTRS)))
A[n + n // 2:, T.ATTRS.index("tail")] = 0.0          # half the cluster has no tail weight at all
low = rng.normal(size=m)
f, e = T.fur_masks(P, N, A, low)
d = np.linalg.norm(P - c, axis=1)
r, s = %(r)r, %(soft)r
inner, outer = d < r - s, d > r + s
notail = np.zeros(m, bool); notail[n + n // 2:] = True
dig = lambda *a: hashlib.sha1(b"".join(np.ascontiguousarray(x).tobytes() for x in a)).hexdigest()
print("PROBE " + json.dumps({
    "spots": len(getattr(T, "SPOTS", [])), "f": dig(f), "e": dig(e),
    "e_outer": dig(e[outer]), "e_inner": dig(e[inner]),
    "e_inner_min": float(e[inner].min()), "e_inner_max": float(e[inner].max()),
    "e_inner_notail": dig(e[inner & notail]), "e_inner_tail_min": float(e[inner & ~notail].min()),
    "n_inner": int(inner.sum()), "n_outer": int(outer.sum()),
}))
'''


class FurSpots(unittest.TestCase):

    def probe(self, spots):
        with tempfile.TemporaryDirectory(prefix="dh_fur_spots_") as tmp:
            shutil.copy(os.path.join(GOLDEN, "breed.py"), tmp)
            if spots is not None:
                with open(os.path.join(tmp, "breed.py"), "a") as fh:
                    fh.write("\nFUR_SPOTS = %r\n" % (spots,))
            code = PROBE % {"kit": KIT, "c": C, "r": R, "soft": SOFT}
            r = subprocess.run([sys.executable, "-c", code], capture_output=True, text=True,
                               timeout=300, env=dict(os.environ, DH_BREED=tmp))
        out = r.stdout + r.stderr
        self.assertEqual(r.returncode, 0, out[-3000:])
        line = [ln for ln in r.stdout.splitlines() if ln.startswith("PROBE ")]
        self.assertEqual(len(line), 1, out[-3000:])
        return json.loads(line[0][len("PROBE "):])

    def spot(self, **kw):
        s = {"spots": [C + (R,)], "soft": SOFT}
        s.update(kw)
        return s

    def test_breed_without_fur_spots_gets_the_old_masks(self):
        base = self.probe(None)
        self.assertEqual(base["spots"], 0)
        empty = self.probe({"spots": []})
        self.assertEqual(empty["spots"], 0)
        self.assertEqual((empty["f"], empty["e"]), (base["f"], base["e"]), "an empty spot list changed the masks")

    def test_a_spot_paints_the_dark_channel_inside_it_only(self):
        base = self.probe(None)
        got = self.probe(self.spot())
        self.assertEqual(got["spots"], 1)
        self.assertGreater(got["n_inner"], 50, "the probe has too few texels inside the spot")
        self.assertGreater(got["e_inner_min"], 0.99, "a full-strength spot left texels inside it light")
        self.assertEqual(got["e_outer"], base["e_outer"], "a spot changed texels outside its radius")
        self.assertEqual(got["f"], base["f"], "a spot changed the feathering channel")

    def test_a_spot_respects_its_strength(self):
        got = self.probe(self.spot(strength=0.5))
        self.assertGreaterEqual(got["e_inner_min"], 0.5 - 1e-9)
        self.assertLess(got["e_inner_min"], 0.99, "a half-strength spot painted at full strength")

    def test_a_spot_keeps_to_its_regions(self):
        base = self.probe(None)
        got = self.probe(self.spot(regions=["tail"]))
        self.assertEqual(got["e_inner_notail"], base["e_inner_notail"], "a tail-only spot painted texels with no tail weight")
        self.assertGreater(got["e_inner_tail_min"], base["e_inner_tail_min"], "a tail-only spot did not paint the tail")

    def test_wobble_moves_the_edge_but_not_the_middle(self):
        base = self.probe(None)
        plain = self.probe(self.spot())
        wob = self.probe(self.spot(spots=[C + (R * 2,)], wobble=0.02))
        self.assertGreater(wob["e_inner_min"], 0.99, "wobble lightened the middle of a big spot")
        self.assertNotEqual(wob["e_outer"], plain["e_outer"])
        self.assertNotEqual(wob["e_outer"], base["e_outer"])

    def test_the_same_spots_paint_the_same_masks_in_fresh_processes(self):
        a = self.probe(self.spot(wobble=0.01))
        b = self.probe(self.spot(wobble=0.01))
        self.assertEqual((a["f"], a["e"]), (b["f"], b["e"]))

    def test_fur_spots_is_not_a_required_field(self):
        sys.path.insert(0, KIT)
        import dh_breed
        self.assertNotIn("FUR_SPOTS", dh_breed.REQUIRED)


if __name__ == "__main__":
    unittest.main(verbosity=2)
