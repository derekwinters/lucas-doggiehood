#!/usr/bin/env python3
"""Write the Unity import-settings .meta for every glb/gltf under the model
roots (#776). No Blender needed. Run from the repository root:

    python3 art-source/blender/write_unity_meta.py

The GUID is the MD5 of the asset path (Core: ModelImportMeta.GuidForAssetPath),
so it is stable and re-derivable. Keys are glTFast 6.7.1's GltfImporter
serialized fields: editorImportSettings, importSettings, instantiationSettings
(mask 2 = ComponentType.Mesh: no cameras, lights or animation). A dog breed's motion clips
file (*_anim.gltf, #922; Core: ModelImportMeta.IsAnimated) instead imports its clips:
mask 6 = Mesh | Animation, animationMethod 2 = Mecanim (generic AnimationClip sub-assets).
So does every model under the pests root (#927): the bug holds its mesh and WingFlap clip in one file.
The delivery truck and package (#930) are static meshes: the game turns the truck's wheels and door.

Cut-out textures (#1134): every image a .gltf's alphaMode MASK material samples as base colour
(Core: ModelImportMeta.CutoutTextures) gets a TextureImporter .meta with coverage-preserving
mipmaps at that material's alphaCutoff (glTF default 0.5), so wire and leaves stay solid at
distance. The template is Unity 6's own TextureImporter .meta (serializedVersion 13), copied from
the Unity-generated Assets/Art/Icon/app-icon-background.png.meta; only the GUID and the two
mipmap coverage keys differ.
"""
import hashlib
import json
import os
import posixpath
import sys
from urllib.parse import unquote

MODEL_ROOTS = ("Assets/Art/Houses/Doggiehood", "Assets/Art/World", "Assets/Art/Dogs", "Assets/Art/Pests",
               "Assets/Art/Vehicles/delivery-truck", "Assets/Art/Items")
ANIMATED_ROOT = "Assets/Art/Pests/"
ANIMATED_SUFFIX = "_anim.gltf"
MASK_MESH = 2
MASK_MESH_AND_ANIMATION = 6
ANIMATION_NONE = 0
ANIMATION_MECANIM = 2
IMPORTER_GUID = "715df9372183c47e389bb6e19fbc3b52"  # glTFast GltfImporter.cs.meta

TEMPLATE = """fileFormatVersion: 2
guid: {guid}
ScriptedImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 2
  userData: 
  assetBundleName: 
  assetBundleVariant: 
  script: {{fileID: 11500000, guid: {importer}, type: 3}}
  editorImportSettings:
    generateSecondaryUVSet: 0
  importSettings:
    nodeNameMethod: 1
    animationMethod: {animation}
    generateMipMaps: 1
    anisotropicFilterLevel: 1
  instantiationSettings:
    mask: {mask}
    layer: 0
    skinUpdateWhenOffscreen: 1
    lightIntensityFactor: 1
    sceneObjectCreation: 2
"""

DEFAULT_ALPHA_CUTOFF = 0.5  # glTF 2.0 default (Core: ModelImportMeta.DefaultAlphaCutoff)
PRESERVE_COVERAGE = 1

CUTOUT_TEXTURE_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: {preserve_coverage}
    alphaTestReferenceValue: {cutoff}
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
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 0
  spriteTessellationDetail: -1
  textureType: 0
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
    spriteID:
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


def cutout_textures(gltf_path):
    """{texture asset path: alpha cutoff} for every image a MASK material of
    this .gltf samples as base colour (Core: ModelImportMeta.CutoutTextures)."""
    with open(gltf_path, encoding="utf-8") as f:
        gltf = json.load(f)
    folder = posixpath.dirname(gltf_path)
    found = {}
    for material in gltf.get("materials", []):
        info = material.get("pbrMetallicRoughness", {}).get("baseColorTexture")
        if material.get("alphaMode") != "MASK" or info is None:
            continue
        image = gltf["images"][gltf["textures"][info["index"]]["source"]]
        if "uri" not in image:
            continue
        path = posixpath.normpath(posixpath.join(folder, unquote(image["uri"])))
        found[path] = material.get("alphaCutoff", DEFAULT_ALPHA_CUTOFF)
    return found


def write_cutout_texture_metas(gltf_paths):
    cutoffs = {}
    for gltf_path in gltf_paths:
        for path, cutoff in cutout_textures(gltf_path).items():
            if cutoffs.get(path, cutoff) != cutoff:
                raise SystemExit("%s is cut out at both %s and %s (%s)" % (path, cutoffs[path], cutoff, gltf_path))
            cutoffs[path] = cutoff
    for path, cutoff in sorted(cutoffs.items()):
        with open(path + ".meta", "w", newline="\n") as f:
            f.write(CUTOUT_TEXTURE_TEMPLATE.format(
                guid=guid_for(path), preserve_coverage=PRESERVE_COVERAGE, cutoff=repr(float(cutoff))))
    return len(cutoffs)


def main():
    written = 0
    gltf_paths = []
    for root in MODEL_ROOTS:
        for dirpath, _, files in os.walk(root):
            folder = dirpath.replace(os.sep, "/")
            if not os.path.exists(folder + ".meta"):
                # A folder a copy step created (#922): same deterministic GUID rule.
                with open(folder + ".meta", "w", newline="\n") as f:
                    f.write(FOLDER_TEMPLATE.format(guid=guid_for(folder)))
            for name in sorted(files):
                if os.path.splitext(name)[1].lower() not in (".glb", ".gltf"):
                    continue
                path = os.path.join(dirpath, name).replace(os.sep, "/")
                animated = path.endswith(ANIMATED_SUFFIX) or path.startswith(ANIMATED_ROOT)
                with open(path + ".meta", "w", newline="\n") as f:
                    f.write(TEMPLATE.format(
                        guid=guid_for(path), importer=IMPORTER_GUID,
                        mask=MASK_MESH_AND_ANIMATION if animated else MASK_MESH,
                        animation=ANIMATION_MECANIM if animated else ANIMATION_NONE))
                written += 1
                if path.endswith(".gltf"):
                    gltf_paths.append(path)
    cutouts = write_cutout_texture_metas(gltf_paths)
    print("wrote %d .meta files and %d cut-out texture .meta files" % (written, cutouts))
    return 0


if __name__ == "__main__":
    sys.exit(main())
