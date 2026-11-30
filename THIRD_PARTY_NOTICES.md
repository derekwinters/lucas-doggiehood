# Third-Party Notices

Doggiehood's own code is original work. This file credits third-party
assets bundled into the project.

## Cube Pets (Kenney)

- **Files:** `Assets/Art/Dogs/CubePets/Resources/animal-dog.fbx`,
  `Assets/Art/Dogs/CubePets/Resources/colormap.png`
- **Asset:** Cube Pets (2.0)
- **Author:** Kenney (www.kenney.nl)
- **Source:** https://kenney.nl/assets/cube-pets
- **License:** CC0 1.0 Universal (Public Domain Dedication) —
  https://creativecommons.org/publicdomain/zero/1.0/

> "Cube Pets (2.0), Created/distributed by Kenney (www.kenney.nl),
> License: CC0. You can use this content for personal, educational, and
> commercial purposes. Support by crediting 'Kenney' or 'www.kenney.nl'
> (this is not a requirement)."

No attribution is legally required under CC0, but Kenney is credited here
as a courtesy. This model is used as a shared placeholder visual for all
roster dogs (see issue #119) pending breed-distinct modeling (issue #35,
milestone `03 - Dogs & Personality`); Core's `Breed` data model is
unaffected.

## City Kit Roads (Kenney)

- **Files:** `Assets/Art/Roads/CityKitRoads/Resources/road-straight.fbx`,
  `Assets/Art/Roads/CityKitRoads/Resources/road-crossroad-path.fbx`,
  `Assets/Art/Roads/CityKitRoads/Resources/road-crossing.fbx`,
  `Assets/Art/Roads/CityKitRoads/Resources/colormap.png`
- **Asset:** City Kit Roads (2.0)
- **Author:** Kenney (www.kenney.nl)
- **Source:** https://kenney.nl/assets/city-kit-roads
- **License:** CC0 1.0 Universal (Public Domain Dedication) —
  https://creativecommons.org/publicdomain/zero/1.0/

> "City Kit Roads (2.0), Created/distributed by Kenney (www.kenney.nl),
> License: (Creative Commons Zero, CC0). You can use this content for
> personal, educational, and commercial purposes. Support by crediting
> 'Kenney' or 'www.kenney.nl' (this is not a requirement)."

No attribution is legally required under CC0, but Kenney is credited here
as a courtesy. These tiles replace the graybox primitive road surface in
the starting neighborhood (issue #121, toward the low-poly art style,
issue #6).

## City Kit Suburban (Kenney)

- **Files:** `Assets/Art/Houses/CityKitSuburban/Resources/building-type-b.fbx`,
  `Assets/Art/Houses/CityKitSuburban/Resources/building-type-g.fbx`,
  `Assets/Art/Houses/CityKitSuburban/Resources/building-type-k.fbx`,
  `Assets/Art/Houses/CityKitSuburban/Resources/building-type-m.fbx`,
  `Assets/Art/Houses/CityKitSuburban/Resources/colormap.png`
- **Asset:** City Kit Suburban (2.0)
- **Author:** Kenney (www.kenney.nl)
- **Source:** https://kenney.nl/assets/city-kit-suburban
- **License:** CC0 1.0 Universal (Public Domain Dedication) —
  https://creativecommons.org/publicdomain/zero/1.0/

> "City Kit Suburban (2.0), Created/distributed by Kenney (www.kenney.nl),
> License: (Creative Commons Zero, CC0). You can use this content for
> personal, educational, and commercial purposes. Support by crediting
> 'Kenney' or 'www.kenney.nl' (this is not a requirement)."

No attribution is legally required under CC0, but Kenney is credited here
as a courtesy. These models replace the graybox primitive house geometry
for the four starting houses (issue #122, toward the low-poly art style,
issue #6).

## Game Icons (Kenney)

- **Files:** `Assets/Art/UI/ExpansionIndicator/Resources/locked.png`,
  `Assets/Art/UI/Onboarding/GestureArrow/Resources/arrowRight.png`
- **Asset:** Game Icons
- **Author:** Kenney (www.kenney.nl)
- **Source:** https://kenney.nl/assets/game-icons
- **License:** CC0 1.0 Universal (Public Domain Dedication) —
  https://creativecommons.org/publicdomain/zero/1.0/

> "Game icon pack by Kenney Vleugels (www.kenney.nl), License: (CC0). You
> may use these graphics in personal and commercial projects. Credit
> (Kenney or www.kenney.nl) would be nice but is not mandatory."

No attribution is legally required under CC0, but Kenney is credited here
as a courtesy. The `locked` icon is the chosen map-expansion indicator —
the marker that signals an unexplored/expandable zone (issue #178). The
`arrowRight` icon is the onboarding gesture-arrow coach's directional arrow
— tinted gold and rotated to the four directions during the pan/zoom
onboarding steps (issue #615), replacing the former procedurally-drawn
chevron. Both are recolored at runtime via `TintedIcon.Recolor`.

## Car Kit (Kenney)

- **Files:** the Car Kit **standard road vehicle** models at
  `Assets/Art/Vehicles/CarKit/Resources/*.fbx` (delivery, delivery-flat,
  hatchback-sports, sedan, sedan-sports, suv, suv-luxury, taxi, truck,
  truck-flat, van) sharing
  `Assets/Art/Vehicles/CarKit/Resources/colormap.png`. Specialty vehicles
  (emergency/service, race cars, karts, tractors) and the kit's non-vehicle
  parts and props (wheels, debris, cones, box) are intentionally not staged.
- **Asset:** Car Kit (3.1)
- **Author:** Kenney (www.kenney.nl)
- **Source:** https://kenney.nl/assets/car-kit
- **License:** CC0 1.0 Universal (Public Domain Dedication) —
  https://creativecommons.org/publicdomain/zero/1.0/

> "Car Kit (3.1), Created/distributed by Kenney (www.kenney.nl),
> License: (Creative Commons Zero, CC0). You can use this content for
> personal, educational, and commercial purposes. Support by crediting
> 'Kenney' or 'www.kenney.nl' (this is not a requirement)."

No attribution is legally required under CC0, but Kenney is credited here
as a courtesy. The `delivery` truck is the intended model for the buy-gift
delivery vehicle (replacing the graybox primitive cube in `DeliveryTruckView`);
the rest are staged for future use (e.g. parked/moving cars on the roads).
These are staged only — nothing wires any of them yet; wiring is left to the
development issues.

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
