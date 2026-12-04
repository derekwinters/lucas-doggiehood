"""Export every Blender model set and its review renders with one command (#775).

    python3 art-source/blender/export_all.py [--no-renders] [--review-dir DIR]

Runs, from the repo root, each set's own export (houses, colour schemes, trees, street props,
roads),
then each set's review renders into DIR (default art-source/blender/out/review, git-ignored;
copy the renders Derek approves into a set's review/ folder). Then copies, each model with the
LOD1/LOD2 its family has (#975), the approved house
models into Assets/Art/Houses/Doggiehood/Resources/ (export_rules.house_copy_list()) and the
road kit, with its textures beside it, into Assets/Art/World/roads/Resources/
(export_rules.road_copy_list(), #809), the 8 in-use textured trees with the textures they use
into Assets/Art/World/trees/Resources/ (export_rules.tree_copy_list(), #811), colour-schemes.json beside the house models so
Unity repaints each house from the same data (#906), and each approved dog breed's models,
motion clips and textures into Assets/Art/Dogs/<breed>/Resources/<breed>/
(export_rules.dog_copy_list(), #922; a breed is rebuilt with dogs/kit/build_breed.py), and
the approved bug into Assets/Art/Pests/bug/Resources/ (export_rules.pest_copy_list(), #927; it
is rebuilt with pests/bug/export_bug.py), and the approved delivery truck and package into
Assets/Art/Vehicles/delivery-truck/Resources/ and Assets/Art/Items/package/Resources/
(export_rules.truck_copy_list() / package_copy_list(), #930; rebuilt with
vehicles/delivery-truck/export_truck.py and items/package/export_package.py), and the approved
bed, cushion and blanket into Assets/Art/Items/<item>/Resources/ (export_rules.item_copy_list(),
#932; rebuilt with items/<item>/export_<item>.py), and the approved toy designs and ball colours the
same way (#928; rebuilt with items/toy/export_toy.py and items/ball/export_ball.py), and the
approved round and oval pools with their LOD1/LOD2 into Assets/Art/Items/pool/Resources/
(export_rules.pool_copy_list(), #926; rebuilt with items/pool/export_pool.py), and the four
approved fence styles' in-use pieces, the board panels' LOD1/LOD2 and their textures into
Assets/Art/World/fences/Resources/ (export_rules.fence_copy_list(), #813; the gate stays in
art-source), and the approved P1 paving exports and concrete textures into
Assets/Art/World/paving/Resources/ (export_rules.paving_copy_list(), #810; P2/P3 stay in
art-source), and the approved lawn's sample tile export, lawn atlas and macro tint into
Assets/Art/World/ground/Resources/ (export_rules.ground_copy_list(), #808), and the six in-use
street props, the lamp's and hydrant's levels and their textures into
Assets/Art/World/street-props/Resources/ (export_rules.street_prop_copy_list(), #812; the other
20 props stay in art-source).

Every step runs even if an earlier one fails, so one pass reports everything; the command then
exits non-zero naming each failed step and copies nothing. The house export checks each part
(unapplied transforms, missing ATTACH_* empties, naming) and records triangle counts without
enforcing them (the budget check belongs to #799), except that every LOD1/LOD2 must be within
its level's ceiling (#972, lod_checks.py).

Needs headless Blender as a Python module (`pip install bpy==5.3.0`), Pillow and numpy.
Renders need EEVEE to start headless (Mesa software EGL on a machine without a GPU).
"""

import argparse
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import export_rules as R  # noqa: E402

REPO_ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
DEFAULT_REVIEW_DIR = os.path.join(HERE, "out", "review")


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--no-renders", action="store_true", help="export only; skip the review renders")
    ap.add_argument("--review-dir", default=DEFAULT_REVIEW_DIR)
    args = ap.parse_args(argv)
    review_dir = os.path.abspath(args.review_dir)
    steps = R.plan(REPO_ROOT, review_dir, renders=not args.no_renders)
    if not args.no_renders:
        for sub in R.REVIEW_SUBDIRS:
            os.makedirs(os.path.join(review_dir, sub), exist_ok=True)
    try:
        R.run_steps(steps, lambda s: R.run_subprocess(s, REPO_ROOT))
        copied = R.copy_houses(os.path.join(REPO_ROOT, R.EXPORTS_DIR),
                               os.path.join(REPO_ROOT, R.HOUSE_DEST))
        R.copy_colour_schemes(os.path.join(REPO_ROOT, R.COLOUR_SCHEMES_PATH),
                              os.path.join(REPO_ROOT, R.COLOUR_SCHEMES_DEST))
        roads = R.copy_roads(os.path.join(REPO_ROOT, R.ROAD_SRC), os.path.join(REPO_ROOT, R.ROAD_DEST))
        trees = R.copy_trees(os.path.join(REPO_ROOT, R.TREE_SRC), os.path.join(REPO_ROOT, R.TREE_DEST))
        dogs = R.copy_dogs(REPO_ROOT)
        pests = R.copy_pests(os.path.join(REPO_ROOT, R.PEST_SRC), os.path.join(REPO_ROOT, R.PEST_DEST))
        delivery = (R.copy_listed(os.path.join(REPO_ROOT, R.TRUCK_SRC), os.path.join(REPO_ROOT, R.TRUCK_DEST),
                                  R.truck_copy_list(), "truck")
                    + R.copy_listed(os.path.join(REPO_ROOT, R.PACKAGE_SRC),
                                    os.path.join(REPO_ROOT, R.PACKAGE_DEST), R.package_copy_list(), "package"))
        items = R.copy_items(REPO_ROOT)
        pools = R.copy_listed(os.path.join(REPO_ROOT, R.POOL_SRC), os.path.join(REPO_ROOT, R.POOL_DEST),
                              R.pool_copy_list(), "pool")
        fences = R.copy_fences(os.path.join(REPO_ROOT, R.FENCE_SRC), os.path.join(REPO_ROOT, R.FENCE_DEST))
        paving = R.copy_paving(os.path.join(REPO_ROOT, R.PAVING_SRC), os.path.join(REPO_ROOT, R.PAVING_DEST))
        ground = R.copy_ground(os.path.join(REPO_ROOT, R.GROUND_SRC), os.path.join(REPO_ROOT, R.GROUND_DEST))
        props = R.copy_street_props(os.path.join(REPO_ROOT, R.STREET_PROP_SRC),
                                    os.path.join(REPO_ROOT, R.STREET_PROP_DEST))
    except R.CheckFailed as e:
        print("EXPORT FAILED: %s" % e, file=sys.stderr)
        return 1
    print("exported %d steps; copied %d house models into %s, %d road files into %s, %d tree files into %s"
          ", %d dog files into %s"
          ", %d pest files into %s, %d delivery models into %s and %s, %d item files into %s"
          ", %d pool models into %s, %d fence files into %s, %d paving files into %s"
          ", %d ground files into %s and %d street-prop files into %s"
          % (len(steps), len(copied), R.HOUSE_DEST, len(roads), R.ROAD_DEST, len(trees), R.TREE_DEST,
             dogs, R.DOG_DEST_ROOT,
             len(pests), R.PEST_DEST, len(delivery), R.TRUCK_DEST, R.PACKAGE_DEST, items, R.ITEM_DEST_ROOT,
             len(pools), R.POOL_DEST, len(fences), R.FENCE_DEST, len(paving), R.PAVING_DEST,
             len(ground), R.GROUND_DEST, len(props), R.STREET_PROP_DEST))
    return 0


if __name__ == "__main__":
    sys.exit(main())
