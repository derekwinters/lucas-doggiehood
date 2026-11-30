#!/usr/bin/env python3
"""Write the Unity import-settings .meta for every glb/gltf under the model
roots (#776). No Blender needed. Run from the repository root:

    python3 art-source/blender/write_unity_meta.py

The GUID is the MD5 of the asset path (Core: ModelImportMeta.GuidForAssetPath),
so it is stable and re-derivable. Keys are glTFast 6.7.1's GltfImporter
serialized fields: editorImportSettings, importSettings, instantiationSettings
(mask 2 = ComponentType.Mesh: no cameras, lights or animation).
"""
import hashlib
import os
import sys

MODEL_ROOTS = ("Assets/Art/Houses/Doggiehood", "Assets/Art/World")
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
    animationMethod: 0
    generateMipMaps: 1
    anisotropicFilterLevel: 1
  instantiationSettings:
    mask: 2
    layer: 0
    skinUpdateWhenOffscreen: 1
    lightIntensityFactor: 1
    sceneObjectCreation: 2
"""


def guid_for(asset_path):
    return hashlib.md5(asset_path.encode("utf-8")).hexdigest()


def main():
    written = 0
    for root in MODEL_ROOTS:
        for dirpath, _, files in os.walk(root):
            for name in sorted(files):
                if os.path.splitext(name)[1].lower() not in (".glb", ".gltf"):
                    continue
                path = os.path.join(dirpath, name).replace(os.sep, "/")
                with open(path + ".meta", "w", newline="\n") as f:
                    f.write(TEMPLATE.format(guid=guid_for(path), importer=IMPORTER_GUID))
                written += 1
    print("wrote %d .meta files" % written)
    return 0


if __name__ == "__main__":
    sys.exit(main())
