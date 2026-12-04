# Third-Party Notices

Doggiehood's own code is original work. This file credits third-party
assets bundled into the project.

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
