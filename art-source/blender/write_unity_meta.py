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
"""
import hashlib
import os
import sys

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


def main():
    written = 0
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
    print("wrote %d .meta files" % written)
    return 0


if __name__ == "__main__":
    sys.exit(main())
