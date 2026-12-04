"""The one-command export's pure rules (#775), on plain data: no Blender needed.

  python3 -m unittest discover -s art-source/blender/tests          (under a second)

export_rules.py holds what export_all.py and export_houses.py apply to the real models:
  - the house checks: unapplied transforms, missing ATTACH_* empties, names that break
    the convention (all fail loudly, none looks at triangle counts),
  - the copy list into Assets/Art/Houses/Doggiehood/Resources/ (50 files),
  - the step plan: every set's export, then its review renders, failing if any step fails.
"""
import json
import os
import sys
import tempfile
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(TESTS))
import export_rules as R  # noqa: E402


def mesh(name, scale=(1.0, 1.0, 1.0), rotation=(0.0, 0.0, 0.0)):
    return {"name": name, "type": "MESH", "scale": scale, "rotation": rotation}


def empty(name):
    return {"name": name, "type": "EMPTY", "scale": (1.0, 1.0, 1.0), "rotation": (0.0, 0.0, 0.0)}


GOOD_BASE = [mesh("base_house_3_finished"), empty("ATTACH_ADDITION"), empty("ATTACH_DECK")]


class Transforms(unittest.TestCase):
    def test_applied_transforms_pass(self):
        self.assertEqual(R.transform_problems(GOOD_BASE), [])

    def test_an_unapplied_scale_fails(self):
        objs = [mesh("piece_deck", scale=(1.0, 2.0, 1.0))]
        problems = R.transform_problems(objs)
        self.assertEqual(len(problems), 1)
        self.assertIn("piece_deck", problems[0])
        self.assertIn("scale", problems[0])

    def test_an_unapplied_rotation_fails(self):
        objs = [mesh("piece_deck", rotation=(0.0, 0.0, 1.5708))]
        problems = R.transform_problems(objs)
        self.assertEqual(len(problems), 1)
        self.assertIn("rotation", problems[0])

    def test_float_noise_is_not_an_unapplied_transform(self):
        objs = [mesh("piece_deck", scale=(1.0 + 1e-9, 1.0, 1.0), rotation=(1e-9, 0.0, 0.0))]
        self.assertEqual(R.transform_problems(objs), [])


class AttachPoints(unittest.TestCase):
    def test_a_base_must_carry_addition_and_deck_attach_points(self):
        self.assertEqual(R.attach_problems(GOOD_BASE), [])

    def test_a_base_missing_the_deck_attach_fails(self):
        objs = [mesh("base_house_3_finished"), empty("ATTACH_ADDITION")]
        problems = R.attach_problems(objs)
        self.assertEqual(len(problems), 1)
        self.assertIn("ATTACH_DECK", problems[0])
        self.assertIn("base_house_3_finished", problems[0])

    def test_the_framing_base_needs_them_too(self):
        objs = [mesh("base_house_3_framing")]
        self.assertEqual(len(R.attach_problems(objs)), 2)

    def test_the_garage_must_carry_the_patio_attach(self):
        self.assertEqual(R.attach_problems([mesh("piece_garage"), empty("ATTACH_PATIO")]), [])
        self.assertEqual(len(R.attach_problems([mesh("piece_garage")])), 1)

    def test_deck_and_patio_need_no_attach_of_their_own(self):
        self.assertEqual(R.attach_problems([mesh("piece_deck"), mesh("piece_patio")]), [])

    def test_the_driveway_needs_none(self):
        self.assertEqual(R.attach_problems([mesh("driveway")]), [])


class Names(unittest.TestCase):
    def test_conventional_names_pass(self):
        self.assertEqual(R.name_problems(GOOD_BASE), [])
        self.assertEqual(R.name_problems([mesh("piece_garage"), empty("ATTACH_PATIO")]), [])
        self.assertEqual(R.name_problems([mesh("driveway")]), [])

    def test_a_base_name_that_breaks_the_convention_fails(self):
        for bad in ("Side-gable cottage", "base_house_1", "base_house_11_finished",
                    "base_house_0_finished", "base_house_1_Finished"):
            self.assertEqual(len(R.name_problems([mesh(bad)])), 1, bad)

    def test_an_unknown_piece_name_fails(self):
        self.assertEqual(len(R.name_problems([mesh("piece_gazebo")])), 1)

    def test_an_attach_empty_must_be_a_known_ATTACH_name(self):
        self.assertEqual(len(R.name_problems([empty("attach_deck")])), 1)
        self.assertEqual(len(R.name_problems([empty("ATTACH_POOL")])), 1)

    def test_file_names(self):
        for good in ("base-01-framing.glb", "base-10-level1.glb", "base-05-level4.glb",
                     "driveway-base-03.glb", "piece-garage.glb", "piece-addition.glb",
                     "piece-garage-base-01.glb", "piece-deck-base-10.glb", "piece-patio-base-07.glb"):
            self.assertTrue(R.valid_file_name(good), good)
        for bad in ("base-1-framing.glb", "base-11-level1.glb", "base-01-level5.glb",
                    "piece-garage-base-1.glb", "piece-gazebo-base-01.glb", "Base-01-level1.glb",
                    "base-01-level1.gltf", "piece-garage-base-00.glb"):
            self.assertFalse(R.valid_file_name(bad), bad)


class PartChecks(unittest.TestCase):
    def test_a_good_part_has_no_problems(self):
        self.assertEqual(R.part_problems(GOOD_BASE), [])

    def test_all_three_checks_report_together(self):
        objs = [mesh("base_house_3_finished", scale=(2.0, 1.0, 1.0)), empty("ATTACH_ADDITION"),
                empty("junk")]
        problems = R.part_problems(objs)
        self.assertEqual(len(problems), 3)

    def test_assert_part_ok_raises_with_every_problem(self):
        objs = [mesh("piece_garage", scale=(2.0, 1.0, 1.0))]
        with self.assertRaises(R.CheckFailed) as cm:
            R.assert_part_ok("piece-garage-base-01.glb", objs)
        self.assertIn("piece-garage-base-01.glb", str(cm.exception))
        self.assertIn("scale", str(cm.exception))
        self.assertIn("ATTACH_PATIO", str(cm.exception))

    def test_triangle_counts_are_never_a_check(self):
        objs = [dict(mesh("piece_deck"), triangles=10 ** 9)]
        self.assertEqual(R.part_problems(objs), [])


class CopyList(unittest.TestCase):
    REPO = os.path.normpath(os.path.join(TESTS, "..", "..", ".."))

    def test_the_list_is_the_fifty_models_and_their_levels(self):
        """#975: each of the 50 in-use models brings its LOD1 and LOD2 (#972) for its LODGroup."""
        self.assertEqual(len(R.house_copy_list()), 150)

    def test_every_listed_model_brings_its_lod1_and_lod2(self):
        files = set(R.house_copy_list())
        lod0 = [f for f in files if not R.LOD_FILE.match(f)]
        self.assertEqual(len(lod0), 50)
        for f in lod0:
            stem = f[:-len(".glb")]
            self.assertIn(stem + "-lod1.glb", files)
            self.assertIn(stem + "-lod2.glb", files)

    def test_every_listed_house_file_exists_in_the_committed_exports(self):
        for f in R.house_copy_list():
            self.assertTrue(os.path.isfile(os.path.join(self.REPO, R.EXPORTS_DIR, f)), f)

    def test_every_base_contributes_framing_level1_and_the_three_fitted_pieces(self):
        files = set(R.house_copy_list())
        for n in range(1, 11):
            for name in ("base-%02d-framing.glb", "base-%02d-level1.glb",
                         "piece-garage-base-%02d.glb", "piece-deck-base-%02d.glb",
                         "piece-patio-base-%02d.glb"):
                self.assertIn(name % n, files)

    def test_composites_default_pieces_driveways_and_addition_stay_in_art_source(self):
        files = R.house_copy_list()
        for f in files:
            self.assertNotRegex(f, r"level[234]")
            self.assertNotIn("driveway", f)
            self.assertNotIn("addition", f)
            self.assertNotRegex(f, r"^piece-(garage|deck|patio)\.glb$")

    def test_every_listed_file_follows_the_naming_convention_and_is_unique(self):
        files = R.house_copy_list()
        self.assertEqual(len(files), len(set(files)))
        for f in files:
            self.assertTrue(R.valid_file_name(f), f)

    def test_the_destination_is_the_doggiehood_resources_folder(self):
        self.assertEqual(R.HOUSE_DEST, "Assets/Art/Houses/Doggiehood/Resources")

    def test_copy_houses_copies_only_the_listed_files(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            for f in R.house_copy_list() + ["base-01-level2.glb", "piece-garage.glb",
                                           "driveway-base-01.glb", "piece-addition.glb"]:
                with open(os.path.join(src, f), "wb") as h:
                    h.write(f.encode())
            copied = R.copy_houses(src, dst)
            self.assertEqual(sorted(copied), sorted(R.house_copy_list()))
            self.assertEqual(sorted(os.listdir(dst)), sorted(R.house_copy_list()))
            with open(os.path.join(dst, "base-02-level1.glb"), "rb") as h:
                self.assertEqual(h.read(), b"base-02-level1.glb")

    def test_copy_houses_fails_loudly_when_an_export_is_missing(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            with self.assertRaises(R.CheckFailed):
                R.copy_houses(src, dst)

    def test_copy_houses_removes_stale_glb_files_not_on_the_list(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            for f in R.house_copy_list():
                open(os.path.join(src, f), "wb").close()
            open(os.path.join(dst, "base-01-level3.glb"), "wb").close()
            R.copy_houses(src, dst)
            self.assertNotIn("base-01-level3.glb", os.listdir(dst))


class StepPlan(unittest.TestCase):
    ROOT = "/repo"
    REVIEW = "/repo/art-source/blender/out/review"

    def names(self, steps):
        return [s.name for s in steps]

    def test_every_requested_set_exports_before_its_renders(self):
        steps = R.plan(self.ROOT, self.REVIEW)
        names = self.names(steps)
        for s in ("houses", "colour-schemes", "trees", "street-props"):
            self.assertIn("export:" + s, names)
        for s in ("houses", "trees", "street-props"):
            renders = [n for n in names if n.startswith("render:" + s)]
            self.assertTrue(renders, s)
            self.assertLess(names.index("export:" + s), names.index(renders[0]))

    def test_the_plan_uses_plain_python3(self):
        for step in R.plan(self.ROOT, self.REVIEW):
            self.assertEqual(step.argv[0], sys.executable)
    def test_every_script_in_the_plan_exists_in_the_repo(self):
        repo = os.path.normpath(os.path.join(TESTS, "..", "..", ".."))
        for step in R.plan(repo, os.path.join(repo, "out")):
            self.assertTrue(os.path.isfile(step.argv[1]), step.argv[1])

    def test_renders_can_be_skipped(self):
        steps = R.plan(self.ROOT, self.REVIEW, renders=False)
        self.assertTrue(steps)
        self.assertTrue(all(s.name.startswith("export:") for s in steps))

    def test_review_renders_go_under_the_review_dir(self):
        for step in R.plan(self.ROOT, self.REVIEW):
            if step.name.startswith("render:"):
                self.assertTrue(any(a.startswith(self.REVIEW) for a in step.argv[2:]), step.argv)

    def test_run_steps_runs_every_step_in_order(self):
        steps = R.plan(self.ROOT, self.REVIEW)
        seen = []
        R.run_steps(steps, lambda s: seen.append(s.name) or 0)
        self.assertEqual(seen, self.names(steps))

    def test_run_steps_fails_loudly_naming_every_failed_step_but_still_runs_the_rest(self):
        steps = R.plan(self.ROOT, self.REVIEW)
        seen = []
        bad = {steps[0].name, steps[3].name}

        def run(s):
            seen.append(s.name)
            return 1 if s.name in bad else 0

        with self.assertRaises(R.CheckFailed) as cm:
            R.run_steps(steps, run)
        self.assertEqual(seen, self.names(steps))
        for name in bad:
            self.assertIn(name, str(cm.exception))


class RoadCopyList(unittest.TestCase):
    """#809: the approved road kit (look A) goes into Assets with its textures side by side."""

    TYPES = ("FourWay", "StraightNS", "StraightEW", "TurnNE", "TurnNW", "TurnSE", "TurnSW",
             "TeeNorth", "TeeSouth", "TeeEast", "TeeWest",
             "CulDeSacNorth", "CulDeSacSouth", "CulDeSacEast", "CulDeSacWest")

    def test_the_destination_is_the_world_roads_resources_folder(self):
        self.assertEqual(R.ROAD_DEST, "Assets/Art/World/roads/Resources")

    def test_every_road_tile_type_contributes_its_gltf_and_bin_under_exports(self):
        files = R.road_copy_list()
        for t in self.TYPES:
            self.assertIn("exports/road_a_%s.gltf" % t, files)
            self.assertIn("exports/road_a_%s.bin" % t, files)

    def test_the_four_look_a_textures_go_under_textures(self):
        textures = sorted(f for f in R.road_copy_list() if f.startswith("textures/"))
        self.assertEqual(textures, ["textures/asphalt_fresh_color.png", "textures/asphalt_fresh_normal.png",
                                    "textures/road_markings_clean_color.png",
                                    "textures/road_markings_clean_normal.png"])

    def test_the_list_is_exactly_thirty_four_files_and_nothing_else(self):
        files = R.road_copy_list()
        self.assertEqual(len(files), len(set(files)))
        self.assertEqual(len(files), 2 * len(self.TYPES) + 4)

    def _source(self, src, extra=()):
        for f in list(R.road_copy_list()) + list(extra):
            os.makedirs(os.path.join(src, os.path.dirname(f)), exist_ok=True)
            with open(os.path.join(src, f), "wb") as h:
                h.write(f.encode())

    def test_copy_roads_copies_the_list_keeping_exports_and_textures_side_by_side(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            self._source(src, extra=("exports/roads_stats.json", "textures/asphalt_worn_color.png"))
            copied = R.copy_roads(src, dst)
            self.assertEqual(sorted(copied), sorted(R.road_copy_list()))
            got = sorted(os.path.join(d, f) for d in ("exports", "textures")
                         for f in os.listdir(os.path.join(dst, d)))
            self.assertEqual(got, sorted(R.road_copy_list()))
            with open(os.path.join(dst, "exports", "road_a_TeeNorth.gltf"), "rb") as h:
                self.assertEqual(h.read(), b"exports/road_a_TeeNorth.gltf")

    def test_copy_roads_fails_loudly_when_an_export_is_missing(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            with self.assertRaises(R.CheckFailed):
                R.copy_roads(src, dst)

    def test_copy_roads_removes_stale_files_but_keeps_unity_meta_files(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            self._source(src)
            os.makedirs(os.path.join(dst, "exports"))
            open(os.path.join(dst, "exports", "road_b_FourWay.gltf"), "wb").close()
            open(os.path.join(dst, "exports", "road_a_FourWay.gltf.meta"), "wb").close()
            R.copy_roads(src, dst)
            self.assertNotIn("road_b_FourWay.gltf", os.listdir(os.path.join(dst, "exports")))
            self.assertIn("road_a_FourWay.gltf.meta", os.listdir(os.path.join(dst, "exports")))

    def test_the_plan_exports_the_roads(self):
        names = [s.name for s in R.plan("/repo", "/repo/out", renders=False)]
        self.assertIn("export:roads", names)


class FenceCopyList(unittest.TestCase):
    """#813: the four approved fence styles' in-use pieces (panel, line, corner and end post; the
    privacy and picket panels with their LOD1/LOD2) and the textures they point at go into Assets,
    exports/ and textures/ side by side. The gate leaf is reference only and stays in art-source."""

    REPO = os.path.normpath(os.path.join(TESTS, "..", "..", ".."))
    STYLES = ("privacy", "picket", "splitrail", "chainlink")
    KINDS = ("panel", "line_post", "corner_post", "end_post")

    def test_the_fences_go_into_the_world_fences_resources_folder(self):
        self.assertEqual(R.FENCE_SRC, "art-source/blender/environment/fences")
        self.assertEqual(R.FENCE_DEST, "Assets/Art/World/fences/Resources")

    def test_every_style_contributes_its_four_in_use_pieces(self):
        files = R.fence_copy_list()
        for style in self.STYLES:
            for kind in self.KINDS:
                for ext in ("gltf", "bin"):
                    self.assertIn("exports/fence_%s_%s.%s" % (style, kind, ext), files)

    def test_the_board_panels_bring_their_levels(self):
        files = R.fence_copy_list()
        for style in ("privacy", "picket"):
            for lod in (1, 2):
                for ext in ("gltf", "bin"):
                    self.assertIn("exports/fence_%s_panel_lod%d.%s" % (style, lod, ext), files)

    def test_the_gate_is_reference_only_and_never_copied(self):
        self.assertFalse([f for f in R.fence_copy_list() if "gate" in f])

    def test_stats_and_review_renders_stay_in_art_source(self):
        for f in R.fence_copy_list():
            self.assertTrue(f.startswith(("exports/", "textures/")), f)
            self.assertFalse(f.endswith(".json"), f)

    def test_every_texture_a_copied_model_references_is_copied_and_nothing_else(self):
        import json
        files = set(R.fence_copy_list())
        src = os.path.join(self.REPO, R.FENCE_SRC)
        referenced = set()
        for f in files:
            if not f.endswith(".gltf"):
                continue
            with open(os.path.join(src, f)) as h:
                gltf = json.load(h)
            for image in gltf.get("images", []):
                referenced.add(os.path.normpath(os.path.join(os.path.dirname(f), image["uri"])).replace(os.sep, "/"))
        self.assertEqual(referenced, {f for f in files if f.startswith("textures/")})

    def test_every_listed_file_exists_in_the_set(self):
        for f in R.fence_copy_list():
            self.assertTrue(os.path.isfile(os.path.join(self.REPO, R.FENCE_SRC, f)), f)

    def test_copy_fences_copies_the_list_and_removes_stale_files_but_keeps_meta(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            for f in R.fence_copy_list() + ["exports/fence_privacy_gate.gltf", "exports/fences_stats.json"]:
                os.makedirs(os.path.join(src, os.path.dirname(f)), exist_ok=True)
                with open(os.path.join(src, f), "wb") as h:
                    h.write(f.encode())
            os.makedirs(os.path.join(dst, "exports"))
            open(os.path.join(dst, "exports", "fence_old.gltf"), "wb").close()
            open(os.path.join(dst, "exports", "fence_picket_panel.gltf.meta"), "wb").close()
            copied = R.copy_fences(src, dst)
            self.assertEqual(sorted(copied), sorted(R.fence_copy_list()))
            got = sorted("%s/%s" % (d, f) for d in ("exports", "textures")
                         for f in os.listdir(os.path.join(dst, d)))
            self.assertEqual(got, sorted(R.fence_copy_list() + ["exports/fence_picket_panel.gltf.meta"]))

    def test_copy_fences_fails_loudly_when_an_export_is_missing(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            with self.assertRaises(R.CheckFailed):
                R.copy_fences(src, dst)

    def test_the_plan_exports_the_fences(self):
        steps = R.plan("/repo", "/repo/out", renders=False)
        fences = [s for s in steps if s.name == "export:fences"]
        self.assertEqual(len(fences), 1)
        self.assertEqual(fences[0].argv[1], "/repo/art-source/blender/environment/fences/export_fences.py")


class StreetPropCopyList(unittest.TestCase):
    """#812: the six in-use street props (#797), the lamp's and hydrant's levels of detail (#1030)
    and the textures they point at go into Assets, exports/ and textures/ side by side. The other
    20 props of the approved set are reference only and stay in art-source."""

    REPO = os.path.normpath(os.path.join(TESTS, "..", "..", ".."))
    IN_USE = ("stop_sign", "lamp_post_lantern", "mailbox", "fire_hydrant", "bench_park", "newspaper_box")
    LEVELS = ("lamp_post_lantern_lod1", "lamp_post_lantern_lod2", "fire_hydrant_lod1")

    def test_the_props_go_into_the_world_street_props_resources_folder(self):
        self.assertEqual(R.STREET_PROP_SRC, "art-source/blender/environment/street-props")
        self.assertEqual(R.STREET_PROP_DEST, "Assets/Art/World/street-props/Resources")

    def test_exactly_the_in_use_props_and_their_levels_are_copied(self):
        models = sorted(f for f in R.street_prop_copy_list() if f.startswith("exports/"))
        self.assertEqual(models, sorted("exports/%s.%s" % (stem, ext)
                                        for stem in self.IN_USE + self.LEVELS for ext in ("gltf", "bin")))

    def test_every_texture_a_copied_model_references_is_copied_and_nothing_else(self):
        import json
        files = set(R.street_prop_copy_list())
        src = os.path.join(self.REPO, R.STREET_PROP_SRC)
        referenced = set()
        for f in files:
            if not f.endswith(".gltf"):
                continue
            with open(os.path.join(src, f)) as h:
                gltf = json.load(h)
            for image in gltf.get("images", []):
                referenced.add(os.path.normpath(os.path.join(os.path.dirname(f), image["uri"])).replace(os.sep, "/"))
        self.assertEqual(referenced, {f for f in files if f.startswith("textures/")})

    def test_every_listed_file_exists_in_the_set(self):
        for f in R.street_prop_copy_list():
            self.assertTrue(os.path.isfile(os.path.join(self.REPO, R.STREET_PROP_SRC, f)), f)

    def test_copy_street_props_copies_the_list_and_removes_stale_files_but_keeps_meta(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            for f in R.street_prop_copy_list() + ["exports/yield_sign.gltf", "exports/street_props_stats.json"]:
                os.makedirs(os.path.join(src, os.path.dirname(f)), exist_ok=True)
                with open(os.path.join(src, f), "wb") as h:
                    h.write(f.encode())
            os.makedirs(os.path.join(dst, "exports"))
            open(os.path.join(dst, "exports", "old.gltf"), "wb").close()
            open(os.path.join(dst, "exports", "mailbox.gltf.meta"), "wb").close()
            copied = R.copy_street_props(src, dst)
            self.assertEqual(sorted(copied), sorted(R.street_prop_copy_list()))
            got = sorted("%s/%s" % (d, f) for d in ("exports", "textures")
                         for f in os.listdir(os.path.join(dst, d)))
            self.assertEqual(got, sorted(R.street_prop_copy_list() + ["exports/mailbox.gltf.meta"]))

    def test_copy_street_props_fails_loudly_when_an_export_is_missing(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            with self.assertRaises(R.CheckFailed):
                R.copy_street_props(src, dst)


class PavingCopyList(unittest.TestCase):
    """#810: the approved paving (P1, #851): the game builds every slab from Core's layout, so
    only the starter lot's P1 export (which carries the one concrete material the world draws
    with) and the P1 concrete textures go into Assets, exports/ and textures/ side by side. The
    per-tile sidewalk exports, P2/P3 and their textures are reference only and stay in
    art-source, with the stats, the layout dump and the renders."""

    REPO = os.path.normpath(os.path.join(TESTS, "..", "..", ".."))

    def test_the_paving_goes_into_the_world_paving_resources_folder(self):
        self.assertEqual(R.PAVING_SRC, "art-source/blender/environment/paving")
        self.assertEqual(R.PAVING_DEST, "Assets/Art/World/paving/Resources")

    def test_only_the_lot_export_carrying_the_material_is_copied(self):
        exports = [f for f in R.paving_copy_list() if f.startswith("exports/")]
        self.assertEqual(sorted(exports), ["exports/paving_p1_lot.bin", "exports/paving_p1_lot.gltf"])

    def test_no_per_tile_sidewalk_export_is_copied(self):
        for name in R.ROAD_TYPES:
            for f in R.paving_copy_list():
                self.assertNotIn("paving_p1_%s." % name, f)

    def test_no_p2_or_p3_asset_is_copied(self):
        for f in R.paving_copy_list():
            self.assertNotRegex(f, r"_p[23]_|pavers|flagstone|sawn|warm", f)

    def test_stats_and_the_layout_dump_stay_in_art_source(self):
        for f in R.paving_copy_list():
            self.assertTrue(f.startswith(("exports/", "textures/")), f)
            self.assertFalse(f.endswith(".json"), f)

    def test_every_texture_a_copied_model_references_is_copied_and_nothing_else(self):
        import json
        files = set(R.paving_copy_list())
        src = os.path.join(self.REPO, R.PAVING_SRC)
        referenced = set()
        for f in files:
            if not f.endswith(".gltf"):
                continue
            with open(os.path.join(src, f)) as h:
                gltf = json.load(h)
            for image in gltf.get("images", []):
                referenced.add(os.path.normpath(os.path.join(os.path.dirname(f), image["uri"])).replace(os.sep, "/"))
        self.assertEqual(referenced, {f for f in files if f.startswith("textures/")})

    def test_every_listed_file_exists_in_the_set(self):
        for f in R.paving_copy_list():
            self.assertTrue(os.path.isfile(os.path.join(self.REPO, R.PAVING_SRC, f)), f)

    def test_copy_paving_copies_the_list_and_removes_stale_files_but_keeps_meta(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            for f in R.paving_copy_list() + ["exports/paving_p2_FourWay.gltf", "exports/paving_stats.json",
                                             "textures/paving_pavers_color.png"]:
                os.makedirs(os.path.join(src, os.path.dirname(f)), exist_ok=True)
                with open(os.path.join(src, f), "wb") as h:
                    h.write(f.encode())
            os.makedirs(os.path.join(dst, "exports"))
            open(os.path.join(dst, "exports", "paving_old.gltf"), "wb").close()
            open(os.path.join(dst, "exports", "paving_p1_lot.gltf.meta"), "wb").close()
            copied = R.copy_paving(src, dst)
            self.assertEqual(sorted(copied), sorted(R.paving_copy_list()))
            got = sorted("%s/%s" % (d, f) for d in ("exports", "textures")
                         for f in os.listdir(os.path.join(dst, d)))
            self.assertEqual(got, sorted(R.paving_copy_list() + ["exports/paving_p1_lot.gltf.meta"]))

    def test_copy_paving_fails_loudly_when_an_export_is_missing(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            with self.assertRaises(R.CheckFailed):
                R.copy_paving(src, dst)

    def test_the_plan_exports_the_paving(self):
        steps = R.plan("/repo", "/repo/out", renders=False)
        paving = [s for s in steps if s.name == "export:paving"]
        self.assertEqual(len(paving), 1)
        self.assertEqual(paving[0].argv[1], "/repo/art-source/blender/environment/paving/export_paving.py")


class GroundCopyList(unittest.TestCase):
    """#808: the approved lawn (#801, look C with edge set 1). The game builds each tile's lawn
    from Core at run time, so the one sample tile export goes in only for its lawn material
    (the 8-cell atlas, colour and normal), with the macro tint the lawn shader samples beside
    it; exports/ and textures/ side by side. The concrete used only in the renders, the stats
    and the renders stay in art-source."""

    REPO = os.path.normpath(os.path.join(TESTS, "..", "..", ".."))

    def test_the_ground_goes_into_the_world_ground_resources_folder(self):
        self.assertEqual(R.GROUND_SRC, "art-source/blender/environment/ground")
        self.assertEqual(R.GROUND_DEST, "Assets/Art/World/ground/Resources")

    def test_the_sample_tile_export_and_the_lawn_textures_are_copied(self):
        self.assertEqual(sorted(R.ground_copy_list()), [
            "exports/ground_c_tile_rec.bin", "exports/ground_c_tile_rec.gltf",
            "textures/ground_macro.png", "textures/lawn_c_cells8_color.png",
            "textures/lawn_c_cells8_normal.png"])

    def test_the_render_only_concrete_and_the_stats_stay_in_art_source(self):
        for f in R.ground_copy_list():
            self.assertNotIn("concrete", f)
            self.assertFalse(f.endswith(".json"), f)

    def test_every_texture_the_export_references_is_copied(self):
        import json
        files = set(R.ground_copy_list())
        src = os.path.join(self.REPO, R.GROUND_SRC)
        referenced = set()
        for f in files:
            if not f.endswith(".gltf"):
                continue
            with open(os.path.join(src, f)) as h:
                gltf = json.load(h)
            for image in gltf.get("images", []):
                referenced.add(os.path.normpath(os.path.join(os.path.dirname(f), image["uri"])).replace(os.sep, "/"))
        self.assertTrue(referenced, "the sample tile references its lawn atlas")
        self.assertTrue(referenced <= files, referenced - files)

    def test_every_listed_file_exists_in_the_set(self):
        for f in R.ground_copy_list():
            self.assertTrue(os.path.isfile(os.path.join(self.REPO, R.GROUND_SRC, f)), f)

    def test_copy_ground_copies_the_list_and_removes_stale_files_but_keeps_meta(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            for f in R.ground_copy_list() + ["exports/ground_stats.json", "textures/ground_concrete_color.png"]:
                os.makedirs(os.path.join(src, os.path.dirname(f)), exist_ok=True)
                with open(os.path.join(src, f), "wb") as h:
                    h.write(f.encode())
            os.makedirs(os.path.join(dst, "exports"))
            open(os.path.join(dst, "exports", "ground_old.gltf"), "wb").close()
            open(os.path.join(dst, "exports", "ground_c_tile_rec.gltf.meta"), "wb").close()
            copied = R.copy_ground(src, dst)
            self.assertEqual(sorted(copied), sorted(R.ground_copy_list()))
            got = sorted("%s/%s" % (d, f) for d in ("exports", "textures")
                         for f in os.listdir(os.path.join(dst, d)))
            self.assertEqual(got, sorted(R.ground_copy_list() + ["exports/ground_c_tile_rec.gltf.meta"]))

    def test_copy_ground_fails_loudly_when_an_export_is_missing(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            with self.assertRaises(R.CheckFailed):
                R.copy_ground(src, dst)

    def test_the_plan_exports_the_ground(self):
        steps = R.plan("/repo", "/repo/out", renders=False)
        ground = [s for s in steps if s.name == "export:ground"]
        self.assertEqual(len(ground), 1)
        self.assertEqual(ground[0].argv[1], "/repo/art-source/blender/environment/ground/export_ground.py")


class TreeCopyList(unittest.TestCase):
    """#811: the 8 in-use textured trees (maple, cherry, spruce, columnar; large and young) go into
    Assets with only the textures they reference, side by side, each with its LOD1 and LOD2 (#973,
    copied for #975's LODGroups). The street tree and the Japanese maple stay in art-source."""

    MODELS = ["tree-%s-%s" % (s, z) for s in ("maple", "cherry", "spruce", "columnar")
              for z in ("large", "small")]
    TEXTURES = ["textures/%s.png" % t for t in (
        "bark_color", "bark_normal", "bark_cherry_color", "bark_cherry_normal",
        "bark_spruce_color", "bark_spruce_normal", "maple_leaf_atlas", "cherry_blossom_atlas",
        "spruce_needle_atlas", "column_leaf_atlas")]

    def test_the_destination_is_the_world_trees_resources_folder(self):
        self.assertEqual(R.TREE_DEST, "Assets/Art/World/trees/Resources")

    def test_every_in_use_tree_contributes_its_gltf_and_bin_under_exports(self):
        files = R.tree_copy_list()
        for m in self.MODELS:
            self.assertIn("exports/%s.gltf" % m, files)
            self.assertIn("exports/%s.bin" % m, files)

    def test_only_the_textures_the_in_use_trees_reference_go_under_textures(self):
        textures = sorted(f for f in R.tree_copy_list() if f.startswith("textures/"))
        self.assertEqual(textures, sorted(self.TEXTURES))

    def test_no_reference_only_tree_is_listed(self):
        for f in R.tree_copy_list():
            self.assertNotIn("street", f)
            self.assertNotIn("japanese", f)
            self.assertNotIn("jmaple", f)

    def test_every_in_use_tree_brings_its_lod1_and_lod2(self):
        files = R.tree_copy_list()
        for m in self.MODELS:
            for level in ("_lod1", "_lod2"):
                for ext in (".gltf", ".bin"):
                    self.assertIn("exports/%s%s%s" % (m, level, ext), files)

    def test_the_list_is_exactly_the_models_their_levels_and_textures(self):
        files = R.tree_copy_list()
        self.assertEqual(len(files), len(set(files)))
        self.assertEqual(len(files), 3 * 2 * len(self.MODELS) + len(self.TEXTURES))

    def test_every_listed_tree_file_exists_in_the_set(self):
        src = os.path.join(os.path.dirname(__file__), "..", "environment", "trees")
        for f in R.tree_copy_list():
            self.assertTrue(os.path.isfile(os.path.join(src, f)), f)

    def test_the_listed_textures_are_exactly_what_the_committed_in_use_exports_reference(self):
        src = os.path.join(os.path.dirname(__file__), "..", "environment", "trees")
        used = set()
        for m in [m + level for m in self.MODELS for level in ("", "_lod1", "_lod2")]:
            with open(os.path.join(src, "exports", m + ".gltf")) as h:
                for image in json.load(h).get("images", []):
                    used.add(os.path.normpath(os.path.join("exports", image["uri"])).replace(os.sep, "/"))
        self.assertEqual(used, set(f for f in R.tree_copy_list() if f.startswith("textures/")))

    def _source(self, src, extra=()):
        for f in list(R.tree_copy_list()) + list(extra):
            os.makedirs(os.path.join(src, os.path.dirname(f)), exist_ok=True)
            with open(os.path.join(src, f), "wb") as h:
                h.write(f.encode())

    def test_copy_trees_copies_the_list_keeping_exports_and_textures_side_by_side(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            self._source(src, extra=("exports/tree-street.gltf", "exports/tree-street_lod1.gltf",
                                     "exports/trees_textured_stats.json", "textures/jmaple_leaf_atlas.png"))
            copied = R.copy_trees(src, dst)
            self.assertEqual(sorted(copied), sorted(R.tree_copy_list()))
            got = sorted(os.path.join(d, f) for d in ("exports", "textures")
                         for f in os.listdir(os.path.join(dst, d)))
            self.assertEqual(got, sorted(R.tree_copy_list()))

    def test_copy_trees_fails_loudly_when_an_export_is_missing(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            with self.assertRaises(R.CheckFailed):
                R.copy_trees(src, dst)

    def test_copy_trees_removes_stale_files_but_keeps_unity_meta_files(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            self._source(src)
            os.makedirs(os.path.join(dst, "exports"))
            open(os.path.join(dst, "exports", "tree-street.gltf"), "wb").close()
            open(os.path.join(dst, "exports", "tree-maple-large.gltf.meta"), "wb").close()
            R.copy_trees(src, dst)
            self.assertNotIn("tree-street.gltf", os.listdir(os.path.join(dst, "exports")))
            self.assertIn("tree-maple-large.gltf.meta", os.listdir(os.path.join(dst, "exports")))


class DogCopyList(unittest.TestCase):
    """#922: each breed's in-use models, motion clips and textures go into its own Resources
    subfolder (every breed's textures share file names), keeping the kit's relative layout so
    each .gltf's texture URIs still resolve."""

    BREEDS = {
        "golden-retriever": ("dog_golden", ("default", "light", "dark")),
        "labrador": ("dog_labrador", ("yellow", "black", "chocolate")),
        "german-shepherd": ("dog_shepherd", ("default", "black")),
        "beagle": ("dog_beagle", ("default", "light")),
        "french-bulldog": ("dog_frenchie", ("default",)),
        "puggle": ("dog_puggle", ("default", "black", "light")),
        "chihuahua": ("dog_chihuahua", ("default", "black")),
        "frenchton": ("dog_frenchton", ("default", "dark", "light")),
        "dalmatian": ("dog_dalmatian", ("default",)),  # #936: the ninth breed, one black-spotted coat
    }
    REPO = os.path.normpath(os.path.join(TESTS, "..", "..", ".."))

    def test_the_nine_approved_breeds_are_copied(self):
        self.assertEqual(sorted(R.DOG_BREEDS), sorted(self.BREEDS))

    def test_each_breed_goes_into_its_own_resources_subfolder(self):
        self.assertEqual(R.dog_dest("labrador"), "Assets/Art/Dogs/labrador/Resources/labrador")
        self.assertEqual(R.dog_src("labrador"), "art-source/blender/dogs/labrador")

    def test_every_coat_both_levels_and_the_motion_clips_are_copied(self):
        """#975: LOD2 (#971) comes in beside LOD1, with each coat's LOD2 fur colour."""
        for breed, (stem, coats) in self.BREEDS.items():
            files = R.dog_copy_list(breed)
            for coat in coats:
                self.assertIn("exports/%s_%s.gltf" % (stem, coat), files)
                self.assertIn("exports/%s_%s.bin" % (stem, coat), files)
                self.assertIn("textures/dog_fur_%s_color.png" % coat, files)
                self.assertIn("textures/dog_fur_lod1_%s_color.png" % coat, files)
                self.assertIn("textures/dog_fur_lod2_%s_color.png" % coat, files)
            for f in ("exports/%s_lod1.gltf" % stem, "exports/%s_lod1.bin" % stem,
                      "exports/%s_lod2.gltf" % stem, "exports/%s_lod2.bin" % stem,
                      "motion/exports/%s_anim.gltf" % stem, "motion/exports/%s_anim.bin" % stem,
                      "textures/dog_fur_normal.png", "textures/dog_fur_lod1_normal.png",
                      "textures/dog_fur_lod2_normal.png", "textures/dog_trim_color.png"):
                self.assertIn(f, files, breed)
            self.assertEqual(len(files), len(set(files)))
            self.assertEqual(len(files), 5 * len(coats) + 10, breed)

    def test_every_listed_dog_file_exists_in_the_kit(self):
        for breed in self.BREEDS:
            src = os.path.join(self.REPO, R.dog_src(breed))
            for f in R.dog_copy_list(breed):
                self.assertTrue(os.path.isfile(os.path.join(src, f)), "%s: %s" % (breed, f))

    def test_review_renders_stats_and_masks_stay_in_art_source(self):
        for breed in self.BREEDS:
            for f in R.dog_copy_list(breed):
                self.assertNotIn("review", f)
                self.assertFalse(f.endswith(".json") or f.endswith("_mask.png"), f)

    def test_every_texture_a_copied_model_references_is_copied_too(self):
        import json
        for breed in self.BREEDS:
            files = set(R.dog_copy_list(breed))
            src = os.path.join(self.REPO, R.dog_src(breed))
            for f in files:
                if not f.endswith(".gltf"):
                    continue
                with open(os.path.join(src, f)) as h:
                    gltf = json.load(h)
                for image in gltf.get("images", []):
                    ref = os.path.normpath(os.path.join(os.path.dirname(f), image["uri"])).replace(os.sep, "/")
                    self.assertIn(ref, files, "%s: %s" % (breed, f))

    def _source(self, src, breed):
        for f in R.dog_copy_list(breed):
            os.makedirs(os.path.join(src, os.path.dirname(f)), exist_ok=True)
            with open(os.path.join(src, f), "wb") as h:
                h.write(f.encode())

    def test_copy_dog_copies_the_list_and_removes_stale_files_but_keeps_meta(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            self._source(src, "beagle")
            os.makedirs(os.path.join(dst, "exports"))
            open(os.path.join(dst, "exports", "dog_beagle_old.gltf"), "wb").close()
            open(os.path.join(dst, "exports", "dog_beagle_default.gltf.meta"), "wb").close()
            copied = R.copy_dog(src, dst, "beagle")
            self.assertEqual(sorted(copied), sorted(R.dog_copy_list("beagle")))
            exports = os.listdir(os.path.join(dst, "exports"))
            self.assertNotIn("dog_beagle_old.gltf", exports)
            self.assertIn("dog_beagle_default.gltf.meta", exports)
            with open(os.path.join(dst, "motion", "exports", "dog_beagle_anim.gltf"), "rb") as h:
                self.assertEqual(h.read(), b"motion/exports/dog_beagle_anim.gltf")

    def test_copy_dog_fails_loudly_when_an_export_is_missing(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            with self.assertRaises(R.CheckFailed):
                R.copy_dog(src, dst, "beagle")


class PestCopyList(unittest.TestCase):
    """#927: the approved bug (#334), its mesh and WingFlap clip in one .gltf + .bin, goes into
    Assets/Art/Pests/bug/Resources/; its review renders and stats stay in art-source."""

    def test_the_bug_goes_into_the_pests_resources_folder(self):
        self.assertEqual(R.PEST_SRC, "art-source/blender/pests/bug/exports")
        self.assertEqual(R.PEST_DEST, "Assets/Art/Pests/bug/Resources")

    REPO = os.path.normpath(os.path.join(TESTS, "..", "..", ".."))

    def test_only_the_model_its_levels_and_their_buffers_are_copied(self):
        """#975: the bug's LOD1 and LOD2 (#1032) come in for its LODGroup."""
        self.assertEqual(sorted(R.pest_copy_list()), [
            "pest_bug.bin", "pest_bug.gltf", "pest_bug_lod1.bin", "pest_bug_lod1.gltf",
            "pest_bug_lod2.bin", "pest_bug_lod2.gltf"])
        for f in R.pest_copy_list():
            self.assertTrue(os.path.isfile(os.path.join(self.REPO, R.PEST_SRC, f)), f)

    def test_copy_pests_copies_the_list_and_removes_stale_files_but_keeps_meta(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            for f in R.pest_copy_list() + ["bug_stats.json"]:
                with open(os.path.join(src, f), "wb") as h:
                    h.write(f.encode())
            open(os.path.join(dst, "pest_old.gltf"), "wb").close()
            open(os.path.join(dst, "pest_bug.gltf.meta"), "wb").close()
            copied = R.copy_pests(src, dst)
            self.assertEqual(sorted(copied), sorted(R.pest_copy_list()))
            self.assertEqual(sorted(os.listdir(dst)), sorted(R.pest_copy_list() + ["pest_bug.gltf.meta"]))

    def test_copy_pests_fails_loudly_when_an_export_is_missing(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            with self.assertRaises(R.CheckFailed):
                R.copy_pests(src, dst)


class DeliveryCopyList(unittest.TestCase):
    """#930: the approved delivery truck (#924) and package (#410), each one self-contained .glb, go
    into their own Resources folders; their review renders and stats stay in art-source."""

    def test_the_truck_and_package_go_into_their_resources_folders(self):
        self.assertEqual(R.TRUCK_SRC, "art-source/blender/vehicles/delivery-truck/exports")
        self.assertEqual(R.TRUCK_DEST, "Assets/Art/Vehicles/delivery-truck/Resources")
        self.assertEqual(R.PACKAGE_SRC, "art-source/blender/items/package/exports")
        self.assertEqual(R.PACKAGE_DEST, "Assets/Art/Items/package/Resources")

    REPO = os.path.normpath(os.path.join(TESTS, "..", "..", ".."))

    def test_only_the_models_and_the_trucks_levels_are_copied(self):
        """#975: the truck's LOD1 and LOD2 (#1031) come in; the package is exempt (#1032)."""
        self.assertEqual(R.truck_copy_list(),
                         ["delivery_truck.glb", "delivery_truck_lod1.glb", "delivery_truck_lod2.glb"])
        self.assertEqual(R.package_copy_list(), ["package.glb"])
        for f in R.truck_copy_list():
            self.assertTrue(os.path.isfile(os.path.join(self.REPO, R.TRUCK_SRC, f)), f)

    def test_copy_delivery_copies_the_list_and_removes_stale_files_but_keeps_meta(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            for f in R.truck_copy_list() + ["delivery_truck_stats.json"]:
                with open(os.path.join(src, f), "wb") as h:
                    h.write(f.encode())
            open(os.path.join(dst, "old_truck.glb"), "wb").close()
            open(os.path.join(dst, "delivery_truck.glb.meta"), "wb").close()
            copied = R.copy_listed(src, dst, R.truck_copy_list(), "truck")
            self.assertEqual(copied, R.truck_copy_list())
            self.assertEqual(sorted(os.listdir(dst)), sorted(R.truck_copy_list() + ["delivery_truck.glb.meta"]))

    def test_copy_delivery_fails_loudly_when_an_export_is_missing(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            with self.assertRaises(R.CheckFailed):
                R.copy_listed(src, dst, R.package_copy_list(), "package")


class PoolCopyList(unittest.TestCase):
    """#926: the approved round and oval pools (#741), each a self-contained .glb with its LOD1 and
    LOD2 files beside it (#1032), go into Assets/Art/Items/pool/Resources/; stats and review
    renders stay in art-source."""

    REPO = os.path.normpath(os.path.join(TESTS, "..", "..", ".."))

    def test_the_pools_go_into_the_items_pool_resources_folder(self):
        self.assertEqual(R.POOL_SRC, "art-source/blender/items/pool/exports")
        self.assertEqual(R.POOL_DEST, "Assets/Art/Items/pool/Resources")

    def test_both_shapes_and_their_levels_are_copied_and_nothing_else(self):
        self.assertEqual(R.pool_copy_list(), [
            "pool_circle.glb", "pool_circle_lod1.glb", "pool_circle_lod2.glb",
            "pool_oval.glb", "pool_oval_lod1.glb", "pool_oval_lod2.glb"])
        for f in R.pool_copy_list():
            self.assertTrue(os.path.isfile(os.path.join(self.REPO, R.POOL_SRC, f)), f)

    def test_copy_pools_copies_the_list_and_removes_stale_files_but_keeps_meta(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            for f in R.pool_copy_list() + ["pool_circle_stats.json"]:
                with open(os.path.join(src, f), "wb") as h:
                    h.write(f.encode())
            open(os.path.join(dst, "old_pool.glb"), "wb").close()
            open(os.path.join(dst, "pool_oval.glb.meta"), "wb").close()
            copied = R.copy_listed(src, dst, R.pool_copy_list(), "pool")
            self.assertEqual(copied, R.pool_copy_list())
            self.assertEqual(sorted(os.listdir(dst)), sorted(R.pool_copy_list() + ["pool_oval.glb.meta"]))


class ComfortItemCopyList(unittest.TestCase):
    """#932: the approved bed (#411), cushion (#412) and blanket (#413) go into
    Assets/Art/Items/<item>/Resources/, keeping the kit's exports/ + textures/ layout so the bed's
    ../textures/ URIs still resolve; review renders, stats and colour lists stay in art-source."""

    REPO = os.path.normpath(os.path.join(TESTS, "..", "..", ".."))

    def test_the_three_comfort_items_are_copied_into_their_own_resources_folders(self):
        self.assertEqual(sorted(R.COMFORT_ITEMS), ["bed", "blanket", "cushion"])
        self.assertEqual(R.item_src("bed"), "art-source/blender/items/bed")
        self.assertEqual(R.item_dest("bed"), "Assets/Art/Items/bed/Resources")

    def test_each_item_copies_its_models_and_lod1_and_nothing_from_review_or_stats(self):
        """#975: each comfort item's LOD1 (#1032; they may be hidden, so no LOD2) comes in."""
        self.assertEqual(sorted(R.item_copy_list("bed")), [
            "exports/dog_bed.bin", "exports/dog_bed.gltf",
            "exports/dog_bed_lod1.bin", "exports/dog_bed_lod1.gltf",
            "textures/bed_cover_color.png", "textures/bed_cover_normal.png",
            "textures/bed_fleece_color.png", "textures/bed_fleece_normal.png"])
        self.assertEqual(sorted(R.item_copy_list("cushion")),
                         ["exports/item_cushion.bin", "exports/item_cushion.gltf",
                          "exports/item_cushion_lod1.bin", "exports/item_cushion_lod1.gltf"])
        self.assertEqual(sorted(R.item_copy_list("blanket")), sorted(
            ["exports/blanket_%s%s.glb" % (c, level) for c in ("green", "navy", "purple", "red")
             for level in ("", "_lod1")]))

    def test_every_texture_a_copied_model_references_is_copied_too(self):
        import json
        for item in R.COMFORT_ITEMS:
            files = set(R.item_copy_list(item))
            src = os.path.join(self.REPO, R.item_src(item))
            for f in files:
                self.assertTrue(os.path.isfile(os.path.join(src, f)), "%s: %s" % (item, f))
                if not f.endswith(".gltf"):
                    continue
                with open(os.path.join(src, f)) as h:
                    gltf = json.load(h)
                for image in gltf.get("images", []):
                    ref = os.path.normpath(os.path.join(os.path.dirname(f), image["uri"])).replace(os.sep, "/")
                    self.assertIn(ref, files, "%s: %s" % (item, f))

    def test_copy_item_keeps_the_layout_and_removes_stale_files_but_keeps_meta(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            for f in R.item_copy_list("bed"):
                os.makedirs(os.path.join(src, os.path.dirname(f)), exist_ok=True)
                with open(os.path.join(src, f), "wb") as h:
                    h.write(f.encode())
            os.makedirs(os.path.join(dst, "exports"))
            open(os.path.join(dst, "exports", "old_bed.gltf"), "wb").close()
            open(os.path.join(dst, "exports", "dog_bed.gltf.meta"), "wb").close()
            copied = R.copy_item(src, dst, "bed")
            self.assertEqual(sorted(copied), sorted(R.item_copy_list("bed")))
            exports = sorted(os.listdir(os.path.join(dst, "exports")))
            self.assertEqual(exports, ["dog_bed.bin", "dog_bed.gltf", "dog_bed.gltf.meta",
                                       "dog_bed_lod1.bin", "dog_bed_lod1.gltf"])
            with open(os.path.join(dst, "textures", "bed_cover_color.png"), "rb") as h:
                self.assertEqual(h.read(), b"textures/bed_cover_color.png")

    def test_copy_item_fails_loudly_when_an_export_is_missing(self):
        with tempfile.TemporaryDirectory() as src, tempfile.TemporaryDirectory() as dst:
            with self.assertRaises(R.CheckFailed):
                R.copy_item(src, dst, "cushion")


class PlayItemCopyList(unittest.TestCase):
    """#928: the approved toy (#332, five designs) and ball (#333, six colours) go into
    Assets/Art/Items/<item>/Resources/ like the comfort items, LOD0 only (the LOD1 files and their
    LODGroup are #975's), with the textures their ../textures/ URIs point at."""

    REPO = os.path.normpath(os.path.join(TESTS, "..", "..", ".."))
    TOYS = ("disc", "chew_cone", "hotdog", "rubber_chicken", "rope_knot")
    BALLS = ("blue", "orange", "red", "magenta", "purple", "navy")

    def test_the_toy_ball_and_chew_bone_are_copied_into_their_own_resources_folders(self):
        self.assertEqual(sorted(R.PLAY_ITEMS), ["ball", "chew-bone", "toy"])
        self.assertEqual(R.item_dest("chew-bone"), "Assets/Art/Items/chew-bone/Resources")
        self.assertEqual(R.item_src("toy"), "art-source/blender/items/toy")
        self.assertEqual(R.item_dest("ball"), "Assets/Art/Items/ball/Resources")

    def test_each_copies_every_design_or_colour_with_its_lod1_and_textures(self):
        """#975: each toy design's and ball colour's LOD1 (#1032; they may be hidden, so no LOD2)."""
        toys = []
        for d in self.TOYS:
            toys += ["exports/toy_%s.gltf" % d, "exports/toy_%s.bin" % d,
                     "exports/toy_%s_lod1.gltf" % d, "exports/toy_%s_lod1.bin" % d]
        toys += ["textures/toy_fleece_color.png", "textures/toy_fleece_normal.png"]
        self.assertEqual(sorted(R.item_copy_list("toy")), sorted(toys))
        balls = ["textures/ball_felt_normal.png"]
        for c in self.BALLS:
            balls += ["exports/ball_%s.gltf" % c, "exports/ball_%s.bin" % c,
                      "exports/ball_%s_lod1.gltf" % c, "exports/ball_%s_lod1.bin" % c,
                      "textures/ball_felt_%s_color.png" % c]
        self.assertEqual(sorted(R.item_copy_list("ball")), sorted(balls))

    def test_the_chew_bone_copies_its_one_model_with_its_textures(self):
        """#929: the approved chew bone (#923) is shown in the back yard."""
        self.assertEqual(sorted(R.item_copy_list("chew-bone")),
                         sorted(["exports/chew_bone.gltf", "exports/chew_bone.bin",
                                 "textures/chew_bone_color.png", "textures/chew_bone_normal.png"]))

    def test_every_texture_a_copied_model_references_is_copied_too(self):
        import json
        for item in R.PLAY_ITEMS:
            files = set(R.item_copy_list(item))
            src = os.path.join(self.REPO, R.item_src(item))
            for f in files:
                self.assertTrue(os.path.isfile(os.path.join(src, f)), "%s: %s" % (item, f))
                if not f.endswith(".gltf"):
                    continue
                with open(os.path.join(src, f)) as h:
                    gltf = json.load(h)
                for image in gltf.get("images", []):
                    ref = os.path.normpath(os.path.join(os.path.dirname(f), image["uri"])).replace(os.sep, "/")
                    self.assertIn(ref, files, "%s: %s" % (item, f))

    def test_copy_items_copies_the_play_items_too(self):
        with tempfile.TemporaryDirectory() as root:
            for item in list(R.COMFORT_ITEMS) + list(R.PLAY_ITEMS):
                for f in R.item_copy_list(item):
                    path = os.path.join(root, R.item_src(item), f)
                    os.makedirs(os.path.dirname(path), exist_ok=True)
                    with open(path, "wb") as h:
                        h.write(f.encode())
            R.copy_items(root)
            for item in R.PLAY_ITEMS:
                for f in R.item_copy_list(item):
                    self.assertTrue(os.path.isfile(os.path.join(root, R.item_dest(item), f)), f)


if __name__ == "__main__":
    unittest.main()
