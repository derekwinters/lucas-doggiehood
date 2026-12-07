# #868, STORE-SHOT-015: the one container image the store screenshots are
# rendered in, for verifying (store-screenshots.yml) and for recording (#987).
#
# It is game-ci's own editor image for the project's Unity version and the
# Android target, with one change: game-ci's `unity-editor` wrapper starts
# Unity under `xvfb-run` with xvfb's default 1280x1024 screen, and the capture's
# IMGUI pass needs a window as large as the 2560x1440 frame, so the wrapper is
# replaced with one that asks xvfb for a 2560x1440 screen. Unity then draws on
# Mesa's llvmpipe software renderer (OpenGL Core), never with -nographics.
ARG EDITOR_IMAGE
FROM ${EDITOR_IMAGE}
RUN echo "game-ci's wrapper was:" && cat /usr/bin/unity-editor \
 && printf '#!/bin/bash\nxvfb-run -ae /dev/stdout -s "-screen 0 2560x1440x24" "$UNITY_PATH/Editor/Unity" -batchmode "$@"\n' > /usr/bin/unity-editor \
 && chmod +x /usr/bin/unity-editor \
 && echo "store-screenshots wrapper:" && cat /usr/bin/unity-editor
