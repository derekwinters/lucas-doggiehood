"""Triangle budget tiers by real size and camera distance (#943): no Blender needed.

  python3 art-source/blender/tier_checks.py STATS_JSON [STATS_JSON ...]

Each tier is a (target low end, ceiling) pair in triangles; only the ceiling is checked. A model
declares its tier with a "tier" key next to its "tris" in its set's stats JSON, either at the top
of a one-model stats file or in each model's entry. Over the ceiling is a hard failure: the model
is simplified, not re-tiered. A model with no "tier" is not checked, so models approved before
#943 are never failed retroactively.

A new set's export writes its stats JSON and then calls enforce(path), which exits non-zero
naming each model over its tier. The per-mesh backstop (#799) and per-scene budget (#912) still
apply on top in Unity; a tier is a target, not an exemption.
"""
import json
import sys

# Provisional per-mesh backstop (#799), ArtBudget.ProvisionalMaxTrianglesPerMesh in Unity.
ART_BUDGET_TRIS = 6000

TIER_KEY = "tier"
TRIS_KEY = "tris"

# tier name -> (target low end, ceiling). Agreed on #943; heroes have no stated low end.
TIERS = {
    "tiny": (100, 300),            # under ~0.5 m: ball, toy, chew bone, package, bug
    "small": (150, 800),           # ~0.5-1.5 m: hydrant, mailbox, bench, dog bed, cushion, blanket
    "medium": (800, 3000),         # ~1.5-5 m: car, delivery truck, pool, garage, deck, tree
    "hero-dog": (None, 4000),      # each breed, full model (dogs/kit BUDGET["full"])
    "hero-dog-lod1": (None, 1500),  # each breed, LOD1 (dogs/kit BUDGET["lod1"])
    "hero-house": (None, 3000),    # each base house, finished
}


def ceiling(tier):
    """The tier's triangle ceiling; ValueError for a tier that is not in the table."""
    if tier not in TIERS:
        raise ValueError("unknown triangle tier %r (known: %s)" % (tier, ", ".join(TIERS)))
    return TIERS[tier][1]


def _models(stats):
    """(name, entry) for each model in a stats JSON: the file itself when it carries "tris",
    otherwise each top-level entry that does."""
    if TRIS_KEY in stats:
        return [(stats.get("name", "model"), stats)]
    return [(k, v) for k, v in stats.items() if isinstance(v, dict) and TRIS_KEY in v]


def tier_problems(stats):
    """One message per model that declares a tier and is over its ceiling (or names an unknown
    tier). Models with no tier are skipped."""
    problems = []
    for name, entry in _models(stats):
        tier = entry.get(TIER_KEY)
        if tier is None:
            continue
        try:
            top = ceiling(tier)
        except ValueError as e:
            problems.append("%s: %s" % (name, e))
            continue
        if entry[TRIS_KEY] > top:
            problems.append("%s: %d triangles is over the %s tier ceiling of %d; simplify it"
                            % (name, entry[TRIS_KEY], tier, top))
    return problems


def file_problems(path):
    with open(path) as fh:
        return tier_problems(json.load(fh))


def enforce(path):
    """For a set's export: exit non-zero naming every model in `path` over its tier ceiling."""
    problems = file_problems(path)
    if problems:
        for p in problems:
            print("TIER CHECK FAILED: %s" % p, file=sys.stderr)
        raise SystemExit(1)


def main(argv=None):
    paths = sys.argv[1:] if argv is None else argv
    problems = [p for path in paths for p in file_problems(path)]
    for p in problems:
        print("TIER CHECK FAILED: %s" % p, file=sys.stderr)
    if not problems:
        print("%d stats file(s): every model with a tier is within its ceiling" % len(paths))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
