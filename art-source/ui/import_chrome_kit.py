#!/usr/bin/env python3
"""Import the approved UI chrome kit (#842) into the game (#957). No Unity
needed. Run from the repository root:

    python3 art-source/ui/import_chrome_kit.py

Copies each piece's 2x PNG export from art-source/ui/kit/<theme>/png/ to
Assets/Art/UI/Chrome/Resources/UiChrome/<theme>/<piece>.png and writes its
.meta: a single Sprite (textureType 8, spriteMode 1, full-rect mesh), no
mipmaps, clamped, 200 pixels per unit (the 2x export draws at 1x on the
1920x1200 reference canvas), and the 9-slice border from README.md's
"9-slice borders" table, doubled, in Unity's spriteBorder order
(x = left, y = bottom, z = right, w = top). The GUID is the MD5 of the asset
path (Core: ModelImportMeta.GuidForAssetPath) and the Sprite internal ID is
pinned to 21300000 (docs/engineering/unity-serialization.md).

#958 adds the HUD art (#843): hud-chip, toast, gear-button and coin-60 from
art-source/ui/hud/<theme>/png/ to .../UiChrome/hud/<theme>/. The gear button
and the coin are not stretched, so they have no border.

#959 adds the world markers (#844): speech-bubble, lock-gold and lock-grey
from art-source/ui/markers/<theme>/png/ to .../UiChrome/markers/<theme>/. They
are drawn whole on world-space quads, so they have no border; at 200 pixels
per unit the 2x lock is one world unit across, the size the Kenney lock it
replaces had.

#960 adds the onboarding coach (#845): coach-bar (9-sliced) and paw-badge
from art-source/ui/onboarding/<theme>/png/ to .../UiChrome/onboarding/<theme>/,
and the one gesture-arrow from art-source/ui/onboarding/shared/png/ to
.../UiChrome/onboarding/shared/. The badge and the arrow are drawn whole, so
they have no border. The conversation panel needs no new piece: it is the
kit's panel, name tag and buttons.

#961 adds the popups' own pieces (#846): close-button, portrait-ring-176 (the
welcome medal) and portrait-ring-72 (the member chips) from
art-source/ui/shared/<theme>/png/ to .../UiChrome/shared/<theme>/. #847 drew
them and the profile and Settings screens reuse them. They are drawn whole, so
they have no border. Everything else in the two popups is already a kit, HUD
or shared piece.

#962 adds the profile cards' own pieces (#847): portrait-frame (the square,
hollow frame around the profile portrait, the house thumbnail and the resident
avatars, 9-sliced) from art-source/ui/shared/<theme>/png/ to
.../UiChrome/shared/<theme>/, and pip-filled and pip-empty (drawn whole, so no
border) from art-source/ui/profiles/<theme>/png/ to
.../UiChrome/profiles/<theme>/. The rest of each card is kit art.

#963 adds the Settings menu's own pieces (#848): the sidebar tabs and Debug
sub-tabs (tab-active-96, tab-inactive-96, tab-active-72, tab-inactive-72),
the toggle track (toggle-track-on, toggle-track-off), the toggle knob (drawn
whole, so no border) and the theme cards (theme-card, theme-card-selected)
from art-source/ui/settings/<theme>/png/ to .../UiChrome/settings/<theme>/.
The panel, pane, rows, action pills and close button are kit and #961 art.

The list of pieces mirrors Core's UiChromeKit catalog; the Core test
UiChromeKitImportTests fails if the two drift or a copy goes stale. Pressed
buttons are not imported: no screen shows a pressed state yet.
"""
import hashlib
import os
import re
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
README = os.path.join(HERE, "README.md")
DEST_ROOT = "Assets/Art/UI/Chrome/Resources/UiChrome"
FOLDER_ROOTS = ("Assets/Art/UI/Chrome", "Assets/Art/UI/Chrome/Resources", DEST_ROOT)
EXPORT_SCALE = 2
PIXELS_PER_UNIT = 100 * EXPORT_SCALE
SPRITE_FILE_ID = 21300000
SPRITE_ID = "5e97eb03825dee720800000000000000"  # Unity's ID for a single-mode sprite (cover-art.png.meta)

THEMES = ("collar-and-tag", "jelly-toybox")
ROLES = ("positive", "primary", "neutral", "disabled")
BUTTON_HEIGHTS = (96, 72, 56)
THEMED_PIECES = ("chip-56", "name-tag-56", "panel", "pane", "row", "stat-tile")
EXTRA_PIECES = (("collar-and-tag", "collar-stud"), ("shared", "scrim"))
HUD_SET = "hud"
HUD_PIECES = ("hud-chip", "toast", "gear-button", "coin-60")
MARKER_SET = "markers"
MARKER_PIECES = ("speech-bubble", "lock-gold", "lock-grey")
ONBOARDING_SET = "onboarding"
ONBOARDING_PIECES = ("coach-bar", "paw-badge")
ONBOARDING_SHARED_PIECES = ("gesture-arrow",)
SHARED_SET = "shared"
SHARED_PIECES = ("close-button", "portrait-ring-176", "portrait-ring-72", "portrait-frame")
PROFILES_SET = "profiles"
PROFILES_PIECES = ("pip-filled", "pip-empty")
SETTINGS_SET = "settings"
SETTINGS_PIECES = (
    "tab-active-96", "tab-inactive-96", "tab-active-72", "tab-inactive-72",
    "toggle-track-on", "toggle-track-off", "toggle-knob", "theme-card", "theme-card-selected",
)

ROW = re.compile(r"^\| `(?P<name>[a-z0-9/-]+)` \| (?P<l>\d+) \| (?P<t>\d+) \| (?P<r>\d+) \| (?P<b>\d+) \|", re.M)

TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable:
  - first:
      213: {file_id}
    second: {name}
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: {ppu}
  spriteBorder: {{x: {left}, y: {bottom}, z: {right}, w: {top}}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    physicsShape: []
    bones: []
    spriteID: {sprite_id}
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""

FOLDER_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def guid_for(asset_path):
    return hashlib.md5(asset_path.encode("utf-8")).hexdigest()


def pieces():
    """(art-source set, folder under that set and under UiChrome, piece)."""
    for theme in THEMES:
        for role in ROLES:
            for height in BUTTON_HEIGHTS:
                yield "kit", theme, "button-%s-%d" % (role, height)
        for piece in THEMED_PIECES:
            yield "kit", theme, piece
    for folder, piece in EXTRA_PIECES:
        yield "kit", folder, piece
    for theme in THEMES:
        for piece in HUD_PIECES:
            yield HUD_SET, "%s/%s" % (HUD_SET, theme), piece
    for theme in THEMES:
        for piece in MARKER_PIECES:
            yield MARKER_SET, "%s/%s" % (MARKER_SET, theme), piece
    for theme in THEMES:
        for piece in ONBOARDING_PIECES:
            yield ONBOARDING_SET, "%s/%s" % (ONBOARDING_SET, theme), piece
    for piece in ONBOARDING_SHARED_PIECES:
        yield ONBOARDING_SET, "%s/shared" % ONBOARDING_SET, piece
    for theme in THEMES:
        for piece in SHARED_PIECES:
            yield SHARED_SET, "%s/%s" % (SHARED_SET, theme), piece
    for theme in THEMES:
        for piece in PROFILES_PIECES:
            yield PROFILES_SET, "%s/%s" % (PROFILES_SET, theme), piece
    for theme in THEMES:
        for piece in SETTINGS_PIECES:
            yield SETTINGS_SET, "%s/%s" % (SETTINGS_SET, theme), piece


def borders():
    with open(README, encoding="utf-8") as f:
        text = f.read()
    return {m.group("name"): tuple(int(m.group(k)) for k in "ltrb") for m in ROW.finditer(text)}


def write(path, text):
    with open(os.path.join(REPO, path), "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def main():
    table = borders()
    folders = set(FOLDER_ROOTS)
    for art_set, folder, piece in pieces():
        # The kit's README names drop the "kit/" set; the HUD's and markers' keep theirs.
        source_folder = folder if art_set == "kit" else folder[len(art_set) + 1:]
        source = os.path.join(HERE, art_set, source_folder, "png", "%s@%dx.png" % (piece, EXPORT_SCALE))
        asset = "%s/%s/%s.png" % (DEST_ROOT, folder, piece)
        parts = folder.split("/")
        for depth in range(1, len(parts) + 1):
            folders.add("%s/%s" % (DEST_ROOT, "/".join(parts[:depth])))
        # Not stretched (the collar stud, gear button, coin) means no border.
        left, top, right, bottom = table.get("%s/%s" % (folder, piece), (0, 0, 0, 0))
        os.makedirs(os.path.dirname(os.path.join(REPO, asset)), exist_ok=True)
        shutil.copyfile(source, os.path.join(REPO, asset))
        write(asset + ".meta", TEMPLATE.format(
            guid=guid_for(asset), file_id=SPRITE_FILE_ID, name=piece, ppu=PIXELS_PER_UNIT,
            left=left * EXPORT_SCALE, bottom=bottom * EXPORT_SCALE, right=right * EXPORT_SCALE,
            top=top * EXPORT_SCALE, sprite_id=SPRITE_ID))
    for folder in sorted(folders):
        write(folder + ".meta", FOLDER_TEMPLATE.format(guid=guid_for(folder)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
