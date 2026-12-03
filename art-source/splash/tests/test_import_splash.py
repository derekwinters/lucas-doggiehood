#!/usr/bin/env python3
"""Tests for shipping the layered splash (#841) as the game's launch splash (#965).

    python3 -m unittest discover -s art-source/splash/tests

The game's static splash, Assets/Art/Splash/cover-art.png, is the flattened composite that
build_scene.py writes. The legacy flattened raster the layers were traced and measured from
is kept under art-source/splash/original/, so a rebuild never measures or traces its own
output. AndroidStaticSplashTests (EditMode) pins the same byte-identity in CI.
"""
from __future__ import annotations

import hashlib
import sys
import unittest
from pathlib import Path

TESTS = Path(__file__).resolve().parent
SPLASH = TESTS.parent
sys.path.insert(0, str(SPLASH))

import build_title as bt  # noqa: E402

REPO = SPLASH.parent.parent
ORIGINAL = SPLASH / "original" / "cover-art.png"
SHIPPED = REPO / "Assets" / "Art" / "Splash" / "cover-art.png"
SHIPPED_META = SHIPPED.with_name(SHIPPED.name + ".meta")
COMPOSITE = SPLASH / "scene" / "composite.png"
SPLASH_GUID = "de77c4a46f2441dfa4bdebeccd7eaa25"
# SHA-256 of the legacy #120 cover art: the image every layer was traced and measured from.
LEGACY_SHA256 = "96392afa22ae625c4983dd4093c3e641c5cd733831da7e9a4adee715546e648b"


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


class TraceSource(unittest.TestCase):
    """The game ships the composite, so the source raster lives under art-source."""

    def test_trace_source_is_the_kept_legacy_cover_art_not_the_shipped_one(self):
        self.assertEqual(bt.ORIGINAL, ORIGINAL)
        self.assertNotEqual(bt.ORIGINAL.parent, SHIPPED.parent)

    def test_kept_legacy_cover_art_is_the_original_raster(self):
        self.assertTrue(ORIGINAL.is_file(), "legacy cover art not kept under original/")
        self.assertEqual(sha256(ORIGINAL), LEGACY_SHA256)


class ShippedSplash(unittest.TestCase):
    def test_game_ships_the_committed_composite(self):
        self.assertEqual(SHIPPED.read_bytes(), COMPOSITE.read_bytes(),
                         "Assets/Art/Splash/cover-art.png is not the splash composite")

    def test_shipped_splash_keeps_its_pinned_guid(self):
        self.assertIn(f"guid: {SPLASH_GUID}", SHIPPED_META.read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()
