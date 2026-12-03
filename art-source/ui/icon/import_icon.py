#!/usr/bin/env python3
"""Import the vector app icon (#849) into the game as the launcher icon (#964). No Unity
needed. Run from the repository root after build_icon.py:

    python3 art-source/ui/icon/import_icon.py

Copies the three icon exports from art-source/ui/icon/png/ over the files of the same name
in Assets/Art/Icon/. Only the PNGs are copied: each `.meta` (and its pinned GUID, which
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


def main():
    for name in ICON_PNGS:
        shutil.copyfile(EXPORTS / name, SHIPPED / name)
        print(f"imported {name}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
