"""House and piece exports name their materials only from the colour-scheme slots (#906).

  python3 -m unittest discover -s art-source/blender/tests

Every material in a house or piece export is DH_<name>, where <name> is a slot in
colour-schemes.json, a derived shade listed there (Unity repaints both from the house's
scheme), or one of the few scheme-independent materials (glass, concrete, ...) that Unity
leaves alone. A textured roof embeds the neutral greyscale mask, tinted by its base colour.
"""
import json
import os
import struct
import sys
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(TESTS))
import export_rules as R  # noqa: E402

REPO_ROOT = os.path.abspath(os.path.join(TESTS, "..", "..", ".."))
SCHEMES = R.load_colour_schemes(os.path.join(REPO_ROOT, R.COLOUR_SCHEMES_PATH))


def house_and_piece_exports():
    exports = os.path.join(REPO_ROOT, R.EXPORTS_DIR)
    return sorted(f for f in os.listdir(exports)
                  if f.endswith(".glb") and not R.DRIVEWAY_FILE.match(f))


class MaterialNameRule(unittest.TestCase):
    def test_slot_derived_and_fixed_names_pass(self):
        names = ["DH_siding", "DH_roof", "DH_chimney", "DH_patio_a", "DH_roof_cap", "DH_glass"]
        self.assertEqual(R.material_problems(names, SCHEMES), [])

    def test_a_scheme_specific_name_fails(self):
        problems = R.material_problems(["DH_SageCottage_siding"], SCHEMES)
        self.assertEqual(len(problems), 1)
        self.assertIn("DH_SageCottage_siding", problems[0])

    def test_a_palette_key_that_is_not_a_slot_fails(self):
        self.assertEqual(len(R.material_problems(["DH_brick", "DH_stone_a"], SCHEMES)), 2)

    def test_roof_style_is_not_a_material(self):
        self.assertEqual(len(R.material_problems(["DH_roof_style"], SCHEMES)), 1)

    def test_every_derived_shade_names_a_colour_slot(self):
        for name, rule in SCHEMES["derived"]["materials"].items():
            self.assertIn(rule["slot"], R.colour_slots(SCHEMES), name)


def glb_json(path):
    with open(path, "rb") as f:
        data = f.read()
    length = struct.unpack("<I", data[12:16])[0]
    return json.loads(data[20:20 + length]), data[20 + length + 8:]


def png_colour_type(gltf, binary, image_index):
    view = gltf["bufferViews"][gltf["images"][image_index]["bufferView"]]
    png = binary[view.get("byteOffset", 0):view.get("byteOffset", 0) + view["byteLength"]]
    return png[25]


PNG_GREYSCALE = 0


class CommittedExports(unittest.TestCase):
    def test_there_are_exports_to_check(self):
        self.assertGreater(len(house_and_piece_exports()), 0)

    def test_every_house_and_piece_export_names_materials_only_from_the_slots(self):
        for f in house_and_piece_exports():
            gltf, _ = glb_json(os.path.join(REPO_ROOT, R.EXPORTS_DIR, f))
            names = [m["name"] for m in gltf.get("materials", [])]
            self.assertEqual(R.material_problems(names, SCHEMES), [], f)

    def test_a_textured_roof_embeds_the_neutral_mask_tinted_by_its_base_colour(self):
        """LOD0 only: a LOD1/LOD2 file textures every material with its detail map instead
        (#972, tests/test_lod_checks.py)."""
        textured = 0
        for f in (f for f in house_and_piece_exports() if not R.LOD_FILE.match(f)):
            gltf, binary = glb_json(os.path.join(REPO_ROOT, R.EXPORTS_DIR, f))
            for m in gltf.get("materials", []):
                pbr = m.get("pbrMetallicRoughness", {})
                if "baseColorTexture" not in pbr:
                    continue
                textured += 1
                self.assertEqual(m["name"], "DH_roof", f)
                self.assertIn("baseColorFactor", pbr, f + ": the roof tint is the base colour")
                tex = gltf["textures"][pbr["baseColorTexture"]["index"]]
                self.assertEqual(png_colour_type(gltf, binary, tex["source"]), PNG_GREYSCALE,
                                 f + ": the roof texture is the neutral greyscale mask")
        self.assertGreater(textured, 0)


class ResourcesCopy(unittest.TestCase):
    def test_copy_colour_schemes_writes_the_source_into_the_destination(self):
        import tempfile
        with tempfile.TemporaryDirectory() as tmp:
            src = os.path.join(tmp, "colour-schemes.json")
            dest = os.path.join(tmp, "Resources", "colour-schemes.json")
            with open(src, "w") as f:
                f.write('{"slots": []}')
            R.copy_colour_schemes(src, dest)
            with open(dest) as f:
                self.assertEqual(f.read(), '{"slots": []}')

    def test_the_committed_resources_copy_matches_the_source(self):
        with open(os.path.join(REPO_ROOT, R.COLOUR_SCHEMES_PATH), "rb") as a, \
                open(os.path.join(REPO_ROOT, R.COLOUR_SCHEMES_DEST), "rb") as b:
            self.assertEqual(a.read(), b.read())


if __name__ == "__main__":
    unittest.main()
