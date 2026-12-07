# Third-Party Notices

Doggiehood's own code is original work. This file credits third-party
assets bundled into the project.

Where a licence requires its text to travel with every copy, that text is also
bundled inside the game itself, in `Assets/StreamingAssets/ThirdPartyNotices/`
(shipped in the APK's `assets/` and the app bundle's `base/assets/`). Release
builds refuse to ship without them (issue #990, see
`docs/engineering/tech-stack.md`).

## UI theme fonts: Lilita One, Nunito, Baloo 2 (SIL OFL 1.1)

- **Files:** `Assets/UI/Fonts/Resources/LilitaOne-Regular.ttf`,
  `Assets/UI/Fonts/Resources/Nunito-Regular.ttf`,
  `Assets/UI/Fonts/Resources/Nunito-Bold.ttf`,
  `Assets/UI/Fonts/Resources/Baloo2-ExtraBold.ttf`
- **Used by:** the two switchable UI themes (issue #966): Collar & Tag uses
  Lilita One for names, headings and buttons and Nunito for body text; Jelly
  Toybox uses Baloo 2 ExtraBold throughout. Bundled in the app (loaded from
  `Resources`), never fetched at runtime.
- **Sources:** https://github.com/google/fonts (`ofl/lilitaone`, `ofl/nunito`,
  `ofl/baloo2`)
- **License:** SIL Open Font License, Version 1.1 —
  https://openfontlicense.org

> Lilita One: Copyright (c) 2011 Juan Montoreano (juan@remolacha.biz), with
> Reserved Font Name Lilita.
> Nunito: Copyright 2014 The Nunito Project Authors
> (https://github.com/googlefonts/nunito).
> Baloo 2: Copyright 2019 The Baloo 2 Project Authors
> (https://github.com/EkType/Baloo2).

Lilita One is bundled unmodified. `Nunito-Regular.ttf`, `Nunito-Bold.ttf` and
`Baloo2-ExtraBold.ttf` are static instances (weight 400, 700 and 800) cut from
the upstream variable fonts so Unity renders the intended weight; Nunito and
Baloo 2 declare no Reserved Font Name. The fonts are not sold on their own.

## UI font: DejaVu Sans (Bitstream Vera licence)

- **Files:** `Assets/UI/Fonts/Resources/DejaVuSans.ttf`
- **Version:** 2.37
- **Author:** the DejaVu fonts team (Stepan Roh and contributors), based on
  Bitstream Vera by Bitstream, Inc., with glyphs from the Arev fonts by
  Tavmjong Bah.
- **Used by:** the runtime-built UGUI panels (Settings and the other
  in-game UI, issue #291). Bundled in the app (loaded from `Resources`),
  never fetched at runtime. Shipped unmodified, under its own names.
- **Source:** https://dejavu-fonts.github.io/ (via the Debian
  `fonts-dejavu-core` package)
- **License:** Bitstream Vera Fonts licence and Arev Fonts licence; the DejaVu
  changes are in the public domain.
- **Obligation:** the copyright and trademark notices and the permission
  notice must be included in all copies of the font. The font may not be sold
  on its own.
- **Bundled notice:** `Assets/StreamingAssets/ThirdPartyNotices/DejaVuSans-LICENSE.txt`
  (the licence text carried inside the font file itself)

> Copyright (c) 2003 by Bitstream, Inc. All Rights Reserved. Bitstream Vera is
> a trademark of Bitstream, Inc.
> Copyright (c) 2006 by Tavmjong Bah. All Rights Reserved.
> DejaVu changes are in public domain.

## Android library: androidx.core (Apache License 2.0)

- **Files:** the `androidx.core:core` dependency declared in
  `Assets/Plugins/Android/doggiehood-share.androidlib/build.gradle`, compiled
  into the APK and app bundle by Gradle, together with the AndroidX and
  kotlinx libraries it depends on (also Apache 2.0)
- **Version:** 1.13.1
- **Author:** The Android Open Source Project
- **Used by:** the Settings "Share bug report" row (issue #695), for its
  `FileProvider`.
- **Source:** https://developer.android.com/jetpack/androidx/releases/core
- **License:** Apache License, Version 2.0 —
  https://www.apache.org/licenses/LICENSE-2.0
- **Obligation:** a copy of the licence (and any NOTICE file the library
  carries) must go with every copy of the app. The library is used
  unmodified.
- **Bundled notice:** `Assets/StreamingAssets/ThirdPartyNotices/androidx.core-LICENSE.txt`
  (the full Apache 2.0 text)
