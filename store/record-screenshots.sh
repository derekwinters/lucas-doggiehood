#!/usr/bin/env bash
# Records the store images locally (#987, docs/specs/store-listing.md
# STORE-SHOT-025), for anyone with a Unity licence and Docker.
#
#     UNITY_LICENSE_FILE=~/.local/share/unity3d/Unity/Unity_lic.ulf store/record-screenshots.sh
#
# It renders in the same container image as CI's verify and record jobs
# (.github/store-screenshots/Dockerfile: game-ci's editor image for the
# project's Unity version, xvfb with a 2560x1440 screen, software OpenGL Core),
# so what it records passes verification. A render on your own GPU would not.
# Then it recomposes the finished screenshots and the feature graphic. Commit
# the changed files under store/screenshots/raw/ and
# fastlane/metadata/android/en-US/images/ in a pull request.
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
LICENSE_FILE="${UNITY_LICENSE_FILE:-$HOME/.local/share/unity3d/Unity/Unity_lic.ulf}"
# Must match EDITOR_IMAGE_SUFFIX and STORE_IMAGE in store-screenshots.yml.
EDITOR_IMAGE_SUFFIX="android-3"
STORE_IMAGE="doggiehood-store-screenshots:local"

if [ ! -f "$LICENSE_FILE" ]; then
  echo "error: no Unity licence file at $LICENSE_FILE (set UNITY_LICENSE_FILE)." >&2
  exit 1
fi

cd "$REPO_ROOT"
UNITY_VERSION="$(awk '/^m_EditorVersion:/ {print $2}' ProjectSettings/ProjectVersion.txt)"
docker build \
  --build-arg "EDITOR_IMAGE=unityci/editor:ubuntu-${UNITY_VERSION}-${EDITOR_IMAGE_SUFFIX}" \
  -t "$STORE_IMAGE" .github/store-screenshots

docker run --rm \
  -v "$REPO_ROOT:/project" \
  -v "$LICENSE_FILE:/root/.local/share/unity3d/Unity/Unity_lic.ulf:ro" \
  "$STORE_IMAGE" \
  unity-editor -projectPath /project -buildTarget Android \
    -executeMethod Doggiehood.Unity.Editor.StoreScreenshotCapture.Record \
    -force-glcore -logFile -

python3 -m pip install -r art-source/store/requirements.txt
python3 art-source/store/compose_screenshots.py
python3 art-source/store/compose_feature_graphic.py
