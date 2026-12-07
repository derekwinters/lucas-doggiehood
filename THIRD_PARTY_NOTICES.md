# Third-Party Notices

<!-- Generated from third-party.toml by .github/scripts/check_third_party.py
     (issue #991). Do not edit by hand: change the manifest, then run
     `python3 .github/scripts/check_third_party.py` to regenerate this file. -->

This file credits third-party assets bundled into the project. Doggiehood's
own work is not listed here; it is licensed as follows:

- **Code:** `Apache-2.0` — see [`LICENSE`](LICENSE)
- **Art and content:** All rights reserved — see [`LICENSE-ART`](LICENSE-ART)

Where a licence requires its text to travel with every copy, that text is also
bundled inside the game itself, in `Assets/StreamingAssets/ThirdPartyNotices/`
(shipped in the APK's `assets/` and the app bundle's `base/assets/`). Release
builds refuse to ship without them (issue #990), and CI refuses any
third-party file or dependency that `third-party.toml` does not account for
(issue #991); see `docs/engineering/tech-stack.md`.

## UI theme font: Lilita One (SIL OFL 1.1)

- **Files:** `Assets/UI/Fonts/Resources/LilitaOne-Regular.ttf`
- **Version:** 1.002
- **Author:** Juan Montoreano
- **Used by:** the Collar & Tag UI theme (issue #966), for names, headings and buttons. Bundled in the app (loaded from `Resources`), never fetched at runtime.
- **Source:** https://github.com/google/fonts (`ofl/lilitaone`)
- **License:** `OFL-1.1` — https://openfontlicense.org
- **Obligations:** credit the authors (this file)

> Copyright (c) 2011 Juan Montoreano (juan@remolacha.biz), with Reserved Font Name Lilita.

Bundled unmodified. The font is not sold on its own.

## UI theme font: Nunito (SIL OFL 1.1)

- **Files:** `Assets/UI/Fonts/Resources/Nunito-Regular.ttf`, `Assets/UI/Fonts/Resources/Nunito-Bold.ttf`
- **Version:** 3.602
- **Author:** The Nunito Project Authors
- **Used by:** the Collar & Tag UI theme (issue #966), for body text. Bundled in the app (loaded from `Resources`), never fetched at runtime.
- **Source:** https://github.com/google/fonts (`ofl/nunito`)
- **License:** `OFL-1.1` — https://openfontlicense.org
- **Obligations:** credit the authors (this file)

> Copyright 2014 The Nunito Project Authors (https://github.com/googlefonts/nunito).

`Nunito-Regular.ttf` and `Nunito-Bold.ttf` are static instances (weight 400 and 700) cut from the upstream variable font so Unity renders the intended weight. Nunito declares no Reserved Font Name. The font is not sold on its own.

## UI theme font: Baloo 2 (SIL OFL 1.1)

- **Files:** `Assets/UI/Fonts/Resources/Baloo2-ExtraBold.ttf`
- **Version:** 1.700
- **Author:** The Baloo 2 Project Authors (Ek Type)
- **Used by:** the Jelly Toybox UI theme (issue #966), throughout. Bundled in the app (loaded from `Resources`), never fetched at runtime.
- **Source:** https://github.com/google/fonts (`ofl/baloo2`)
- **License:** `OFL-1.1` — https://openfontlicense.org
- **Obligations:** credit the authors (this file)

> Copyright 2019 The Baloo 2 Project Authors (https://github.com/EkType/Baloo2).

`Baloo2-ExtraBold.ttf` is a static instance (weight 800) cut from the upstream variable font so Unity renders the intended weight. Baloo 2 declares no Reserved Font Name. The font is not sold on its own.

## UI font: DejaVu Sans (Bitstream Vera licence)

- **Files:** `Assets/UI/Fonts/Resources/DejaVuSans.ttf`
- **Version:** 2.37
- **Author:** the DejaVu fonts team (Stepan Roh and contributors), based on Bitstream Vera by Bitstream, Inc., with glyphs from the Arev fonts by Tavmjong Bah
- **Used by:** the runtime-built UGUI panels (Settings and the other in-game UI, issue #291). Bundled in the app (loaded from `Resources`), never fetched at runtime. Shipped unmodified, under its own names.
- **Source:** https://dejavu-fonts.github.io/ (via the Debian `fonts-dejavu-core` package)
- **License:** `Bitstream-Vera`
- **Obligations:** credit the authors (this file); ship the licence text with every copy
- **Bundled notice:** `Assets/StreamingAssets/ThirdPartyNotices/DejaVuSans-LICENSE.txt`

> Copyright (c) 2003 by Bitstream, Inc. All Rights Reserved. Bitstream Vera is
> a trademark of Bitstream, Inc.
> Copyright (c) 2006 by Tavmjong Bah. All Rights Reserved.
> DejaVu changes are in public domain.

Licensed under the Bitstream Vera Fonts licence and the Arev Fonts licence; the DejaVu changes are in the public domain. The copyright and trademark notices and the permission notice must be included in all copies of the font (the bundled notice is the licence text carried inside the font file itself). The font may not be sold on its own.

## Android library: androidx.core (Apache License 2.0)

- **Packages:** `androidx.core:core`
- **Version:** 1.13.1
- **Author:** The Android Open Source Project
- **Used by:** the Settings "Share bug report" row (issue #695), for its `FileProvider`.
- **Source:** https://developer.android.com/jetpack/androidx/releases/core
- **License:** `Apache-2.0` — https://www.apache.org/licenses/LICENSE-2.0
- **Obligations:** ship the licence text with every copy
- **Bundled notice:** `Assets/StreamingAssets/ThirdPartyNotices/androidx.core-LICENSE.txt`

Declared in `Assets/Plugins/Android/doggiehood-share.androidlib/build.gradle` and compiled into the APK and app bundle by Gradle, together with the AndroidX and kotlinx libraries it depends on (also Apache 2.0, covered by this entry and the same bundled licence text). A copy of the licence, and any NOTICE file the library carries, must go with every copy of the app. The library is used unmodified.

## Unity package: glTFast (Apache License 2.0)

- **Packages:** `com.unity.cloud.gltfast`
- **Version:** 6.7.1
- **Author:** Unity Technologies and the Unity glTFast authors
- **Used by:** importing the game's Blender models (`.glb`, `.gltf`).
- **Source:** https://github.com/Unity-Technologies/com.unity.cloud.gltfast
- **License:** `Apache-2.0` — https://www.apache.org/licenses/LICENSE-2.0
- **Obligations:** ship the licence text with every copy
- **Bundled notice:** `Assets/StreamingAssets/ThirdPartyNotices/androidx.core-LICENSE.txt`

> Unity glTFast copyright © 2023 Unity Technologies and the Unity glTFast authors.

A `com.unity.*` package, but under its own licence (the package's `LICENSE.md`, Apache 2.0) rather than Unity's terms, so it has its own entry. The bundled Apache 2.0 text shipped for androidx.core is the same licence and covers it. glTFast carries no NOTICE file; its own third-party notices cover only test models that are not part of the package. Used unmodified.

## Game engine: Unity (Unity Terms of Service)

- **Packages:** `com.unity.*`
- **Terms:** https://unity.com/legal/terms-of-service

The Unity engine and its `com.unity.*` packages and modules (listed in `Packages/manifest.json`) are used under Unity's own terms. A `com.unity.*` package under an open licence of its own (glTFast) also has its own entry above.
