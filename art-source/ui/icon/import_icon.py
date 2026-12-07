#!/usr/bin/env python3
"""Import the vector app icon (#849) into the game as the launcher icon (#964), and into the
Google Play listing as the store icon (#870). No Unity needed. Run from the repository root
after build_icon.py:

    python3 art-source/ui/icon/import_icon.py

Copies the three icon exports from art-source/ui/icon/png/ over the files of the same name
in Assets/Art/Icon/, and png/play-store-icon.png to
fastlane/metadata/android/en-US/images/icon.png (never hand-edit either copy). Only the PNGs are copied: each `.meta` (and its pinned GUID, which
ProjectSettings.asset references in m_BuildTargetIcons and m_BuildTargetPlatformIcons) is
left untouched. AppIconTests and tests/test_build_icon.py fail if a copy goes stale.
"""
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent.parent
EXPORTS = HERE / "png"
SHIPPED = REPO / "Assets" / "Art" / "Icon"
ICON_PNGS = ("app-icon.png", "app-icon-foreground.png", "app-icon-background.png")
STORE_ICON = EXPORTS / "play-store-icon.png"
LISTING_ICON = REPO / "fastlane" / "metadata" / "android" / "en-US" / "images" / "icon.png"


def main():
    for name in ICON_PNGS:
        shutil.copyfile(EXPORTS / name, SHIPPED / name)
        print(f"imported {name}")
    LISTING_ICON.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(STORE_ICON, LISTING_ICON)
    print(f"imported {STORE_ICON.name} as {LISTING_ICON.relative_to(REPO).as_posix()}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
