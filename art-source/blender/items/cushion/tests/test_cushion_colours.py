"""The cushion's colours (#412): the bed's ten cover colours, tinted on the fabric only.

  python3 art-source/blender/items/cushion/tests/test_cushion_colours.py     (under a second)
  python3 -m unittest discover -s art-source/blender/items/cushion/tests

Derek chose "10 random colors matching the bed" in the #412 review. The cushion has one mesh and
one export; a colour is the fabric material's base colour (glTF baseColorFactor), the same
mechanism as the bed. The piping and buttons stay cream. export_cushion.py writes
cushion_colours.json from the bed's committed bed_colours.json (which the bed's own export writes
from dh_bed.PALETTE), so the two palettes cannot drift apart. No Blender needed: the committed
JSON and glTF are read as plain files.

  - Invariant - the cushion's colours are the bed's: the same names, cover hexes and order, and
    the same default.
  - only the fabric is tinted: cushion_colours.json names DH_Item_cushion_fabric as the tinted
    material, and the piping and buttons as fixed cream.
  - the committed export is in the default colour: its fabric baseColorFactor is the default
    cover hex (as linear values) and its piping and buttons are cream.
"""
import json
import os
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
CUSHION = os.path.dirname(TESTS)
BED_JSON = os.path.join(CUSHION, "..", "bed", "bed_colours.json")
COLOURS_JSON = os.path.join(CUSHION, "cushion_colours.json")
GLTF = os.path.join(CUSHION, "exports", "item_cushion.gltf")

TINTED = "DH_Item_cushion_fabric"
FIXED = ("DH_Item_cushion_piping", "DH_Item_cushion_button")
CREAM = "#F3E4CB"
TOL = 1e-6


def load(path):
    with open(path) as fh:
        return json.load(fh)


def linear(h):
    h = h.lstrip("#")
    out = []
    for i in (0, 2, 4):
        c = int(h[i:i + 2], 16) / 255.0
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return out + [1.0]


class CushionColours(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.bed = load(BED_JSON)
        cls.doc = load(COLOURS_JSON)

    def test_colours_are_the_beds(self):
        self.assertEqual([(c["name"], c["fabric"]) for c in self.doc["colours"]],
                         [(c["name"], c["cover"]) for c in self.bed["colours"]])
        self.assertEqual(len(self.doc["colours"]), 10)

    def test_default_is_the_beds(self):
        self.assertEqual(self.doc["default"], self.bed["default"])

    def test_only_the_fabric_is_tinted(self):
        self.assertEqual(self.doc["tint_material"], TINTED)
        self.assertEqual(sorted(self.doc["fixed_materials"]), sorted(FIXED))
        self.assertEqual(self.doc["fixed_colour"], CREAM)

    def test_export_is_in_the_default_colour(self):
        mats = {m["name"]: m["pbrMetallicRoughness"]["baseColorFactor"] for m in load(GLTF)["materials"]}
        default = next(c["fabric"] for c in self.doc["colours"] if c["name"] == self.doc["default"])
        for a, b in zip(mats[TINTED], linear(default)):
            self.assertLessEqual(abs(a - b), TOL, "fabric %s is not %s" % (mats[TINTED], default))
        for m in FIXED:
            for a, b in zip(mats[m], linear(CREAM)):
                self.assertLessEqual(abs(a - b), TOL, "%s is not cream" % m)


if __name__ == "__main__":
    unittest.main(verbosity=2)
