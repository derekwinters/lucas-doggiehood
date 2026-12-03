#!/usr/bin/env python3
"""Import the layered splash (#841) into the game as the launch splash (#965). No Unity
needed. Run from the repository root after build_scene.py:

    python3 art-source/splash/import_splash.py

Copies the flattened composite, art-source/splash/scene/composite.png, over
Assets/Art/Splash/cover-art.png. Only the PNG is copied: its `.meta` (and its pinned GUID,
which ProjectSettings.asset references in androidSplashScreen) is left untouched.
AndroidStaticSplashTests and tests/test_import_splash.py fail if the copy goes stale.
"""
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent
COMPOSITE = HERE / "scene" / "composite.png"
SHIPPED = REPO / "Assets" / "Art" / "Splash" / "cover-art.png"


def main():
    shutil.copyfile(COMPOSITE, SHIPPED)
    print(f"imported {COMPOSITE.name} as {SHIPPED.relative_to(REPO)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
