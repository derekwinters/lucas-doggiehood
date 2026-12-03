using System.Collections.Generic;

namespace Doggiehood.Core.Ui
{
    /// <summary>#966: the paint of the two UI themes (docs/specs/world/art-style.md,
    /// approved by Derek 2026-11-28). Colours are exact hex from that design.
    /// All values here are paint; layout lives on each screen and is identical
    /// under both themes.</summary>
    public static class UiThemes
    {
        /// <summary>Colour of the collar band across a Collar &amp; Tag panel.</summary>
        public const string CollarBandHex = "#D64545";

        /// <summary>Colour of the steel studs on that band.</summary>
        public const string CollarStudHex = "#F4F7F9";

        /// <summary>Colour of the paw embossed on a brass tag.</summary>
        public const string PawHex = "#8A6410";

        // --- Collar & Tag ---
        private const string Navy = "#22313F";
        private const string CollarRed = "#D64545";
        private const string LeafGreen = "#78AE34";
        private const string BoneCream = "#EFE0C2";
        private const string DisabledGrey = "#DCD6CB";
        private const string DisabledText = "#8E949B";
        private const string PanelCream = "#FFF6E5";
        private const string PaneCream = "#F6EAD0";
        private const string RowCream = "#FFFBF1";
        private const string SteelLight = "#F4F7F9";
        private const string SteelDark = "#AEB9C4";
        private const string SteelRim = "#8896A3";
        private const string BrassLight = "#F8DE90";
        private const string BrassDark = "#C69628";
        private const string BrassText = "#6B4C0A";
        private const string TennisBall = "#CFE23E";
        private const string TennisBallDark = "#A9BF22";
        private const string White = "#FFFFFF";

        // The portrait's own fill is placeholder content (a graybox silhouette,
        // not chrome), so it is the same in both themes; the ring is the paint.
        private const string PortraitFill = "#C9C1B2";
        private const string ShadowNavy = "#22313F";

        private const float CollarShadowAlpha = 0.28f;
        private const float CollarShadowOffsetPx = 8f;
        private const float CollarSmallShadowOffsetPx = 5f;
        private const float CollarPortraitRimPx = 6f;
        private const float SelectedCardRimPx = 8f;

        // --- Jelly Toybox ---
        private const string JellyBlueDark = "#1A5DB5";
        private const string JellyShadow = "#12306B";
        private const string JellyRim = "#FFFFFF";
        private const string SkyTop = "#6CCBFF";
        private const string SkyBottom = "#2F87E6";
        private const string LimeTop = "#A2EE62";
        private const string LimeBottom = "#3FAD27";
        private const string OrangeTop = "#FFC861";
        private const string OrangeBottom = "#FF7A1A";
        private const string CandyNeutralTop = "#F6F8FC";
        private const string CandyNeutralBottom = "#BCC8DB";
        private const string PinkTop = "#FF8CD9";
        private const string PinkBottom = "#D63AA8";
        private const string GoldTop = "#FFE27A";
        private const string GoldBottom = "#F2A81A";
        private const string DiscBlueTop = "#63C2FF";
        private const string DiscBlueBottom = "#1E6FD6";
        private const string JellyDisabledTop = "#E4E8EE";
        private const string JellyDisabledBottom = "#BFC6D1";
        private const string JellyDisabledText = "#8A93A1";
        private const string JellyCardWhite = "#FFFFFF";
        private const string JellyCardTint = "#EAF5FF";

        private const float JellyRimPx = 6f;
        private const float JellyShadowAlpha = 0.45f;
        private const float JellyShadowOffsetPx = 8f;
        private const float JellySmallShadowOffsetPx = 5f;

        private static UiThemeDefinition collarAndTag;
        private static UiThemeDefinition jellyToybox;

        public static UiThemeDefinition For(UiThemeId id)
        {
            switch (id)
            {
                case UiThemeId.JellyToybox:
                    return jellyToybox ?? (jellyToybox = BuildJellyToybox());
                default:
                    return collarAndTag ?? (collarAndTag = BuildCollarAndTag());
            }
        }

        private static UiElementStyle Flat(
            UiShape shape, string fill, string text, float shadowOffset = CollarShadowOffsetPx,
            UiDecoration decoration = UiDecoration.None)
        {
            return new UiElementStyle(shape, fill, fill, text,
                shadowColor: ShadowNavy, shadowAlpha: CollarShadowAlpha, shadowOffsetPx: shadowOffset,
                decoration: decoration);
        }

        private static UiElementStyle Brass(UiShape shape, float shadowOffset, bool paw = true)
        {
            return new UiElementStyle(shape, BrassLight, BrassDark, BrassText,
                shadowColor: ShadowNavy, shadowAlpha: CollarShadowAlpha, shadowOffsetPx: shadowOffset,
                hasPaw: paw);
        }

        private static UiElementStyle Steel(UiShape shape, float shadowOffset)
        {
            return new UiElementStyle(shape, SteelLight, SteelDark, Navy,
                shadowColor: ShadowNavy, shadowAlpha: CollarShadowAlpha, shadowOffsetPx: shadowOffset);
        }

        private static UiThemeDefinition BuildCollarAndTag()
        {
            var e = new Dictionary<UiElement, UiElementStyle>
            {
                [UiElement.Panel] = Flat(UiShape.RoundedRect, PanelCream, Navy, CollarShadowOffsetPx, UiDecoration.CollarBandWithStuds),
                [UiElement.Pane] = new UiElementStyle(UiShape.RoundedRect, PaneCream, PaneCream, Navy),
                [UiElement.Row] = new UiElementStyle(UiShape.RoundedRect, RowCream, RowCream, Navy),
                [UiElement.StatTile] = new UiElementStyle(UiShape.RoundedRect, PaneCream, PaneCream, Navy),
                [UiElement.ButtonPositive] = Flat(UiShape.Bone, LeafGreen, White, CollarSmallShadowOffsetPx),
                [UiElement.ButtonPrimary] = Flat(UiShape.Bone, CollarRed, White, CollarSmallShadowOffsetPx),
                [UiElement.ButtonNeutral] = Flat(UiShape.Bone, BoneCream, Navy, CollarSmallShadowOffsetPx),
                [UiElement.ButtonDisabled] = new UiElementStyle(UiShape.Bone, DisabledGrey, DisabledGrey, DisabledText),
                [UiElement.TabActive] = Flat(UiShape.Bone, CollarRed, White, CollarSmallShadowOffsetPx),
                [UiElement.TabInactive] = Steel(UiShape.Bone, CollarSmallShadowOffsetPx),
                [UiElement.CloseButton] = Steel(UiShape.Disc, CollarSmallShadowOffsetPx),
                [UiElement.NameTag] = Steel(UiShape.Bone, CollarSmallShadowOffsetPx),
                [UiElement.Chip] = Steel(UiShape.Pill, 0f),
                [UiElement.HudChip] = Steel(UiShape.Pill, CollarSmallShadowOffsetPx),
                // #1025: the toast is dialog-like, so it takes the panel's colours
                // (one dialog palette) but keeps its own pill shape, small shadow
                // and no collar band.
                [UiElement.Toast] = Flat(UiShape.Pill, PanelCream, Navy, CollarSmallShadowOffsetPx),
                [UiElement.Coin] = Brass(UiShape.Disc, 0f),
                [UiElement.Emblem] = Brass(UiShape.Disc, CollarSmallShadowOffsetPx),
                [UiElement.GearButton] = new UiElementStyle(UiShape.Disc, TennisBall, TennisBallDark, Navy,
                    shadowColor: ShadowNavy, shadowAlpha: CollarShadowAlpha, shadowOffsetPx: CollarSmallShadowOffsetPx),
                [UiElement.SpeechBubble] = Steel(UiShape.Disc, CollarSmallShadowOffsetPx),
                [UiElement.CoachCard] = Flat(UiShape.RoundedRect, PanelCream, Navy, CollarShadowOffsetPx, UiDecoration.CollarBandWithStuds),
                [UiElement.ToggleTrackOn] = Flat(UiShape.Pill, LeafGreen, White, 0f),
                [UiElement.ToggleTrackOff] = Flat(UiShape.Pill, DisabledGrey, Navy, 0f),
                [UiElement.ToggleKnob] = new UiElementStyle(UiShape.Disc, TennisBall, TennisBallDark, Navy),
                [UiElement.PortraitRing] = new UiElementStyle(UiShape.Disc, PortraitFill, PortraitFill, Navy,
                    rimColor: SteelRim, rimWidthPx: CollarPortraitRimPx, decoration: UiDecoration.TwoStepRing),
                [UiElement.PipFilled] = Brass(UiShape.Disc, 0f, false),
                [UiElement.PipEmpty] = new UiElementStyle(UiShape.Disc, DisabledGrey, DisabledGrey, Navy),
                [UiElement.ThemeCard] = new UiElementStyle(UiShape.RoundedRect, RowCream, RowCream, Navy),
                [UiElement.ThemeCardSelected] = new UiElementStyle(UiShape.RoundedRect, RowCream, RowCream, Navy,
                    rimColor: CollarRed, rimWidthPx: SelectedCardRimPx),
            };

            var t = new Dictionary<UiTextRole, UiTextStyle>
            {
                [UiTextRole.Display] = new UiTextStyle(UiFontResources.LilitaOne, CollarRed),
                [UiTextRole.Heading] = new UiTextStyle(UiFontResources.LilitaOne, CollarRed),
                [UiTextRole.CardHeading] = new UiTextStyle(UiFontResources.LilitaOne, CollarRed),
                [UiTextRole.Button] = new UiTextStyle(UiFontResources.LilitaOne, Navy),
                [UiTextRole.NameTag] = new UiTextStyle(UiFontResources.LilitaOne, Navy),
                [UiTextRole.Body] = new UiTextStyle(UiFontResources.NunitoRegular, Navy),
                [UiTextRole.PanelBody] = new UiTextStyle(UiFontResources.NunitoRegular, Navy),
            };
            return new UiThemeDefinition(UiThemeId.CollarAndTag, e, t);
        }

        private static UiElementStyle Jelly(
            UiShape shape, string top, string bottom, string text, float shadowOffset = JellyShadowOffsetPx,
            bool highlight = true, float rim = JellyRimPx)
        {
            return new UiElementStyle(shape, top, bottom, text,
                rimColor: JellyRim, rimWidthPx: rim,
                shadowColor: JellyShadow, shadowAlpha: JellyShadowAlpha, shadowOffsetPx: shadowOffset,
                hasHighlight: highlight);
        }

        private static UiThemeDefinition BuildJellyToybox()
        {
            var e = new Dictionary<UiElement, UiElementStyle>
            {
                [UiElement.Panel] = Jelly(UiShape.RoundedRect, SkyTop, SkyBottom, White, JellyShadowOffsetPx, false),
                [UiElement.Pane] = new UiElementStyle(UiShape.RoundedRect, JellyCardWhite, JellyCardWhite, JellyBlueDark),
                [UiElement.Row] = new UiElementStyle(UiShape.RoundedRect, JellyCardWhite, JellyCardWhite, JellyBlueDark),
                [UiElement.StatTile] = new UiElementStyle(UiShape.RoundedRect, JellyCardTint, JellyCardTint, JellyBlueDark),
                [UiElement.ButtonPositive] = Jelly(UiShape.Pill, LimeTop, LimeBottom, White),
                [UiElement.ButtonPrimary] = Jelly(UiShape.Pill, OrangeTop, OrangeBottom, White),
                [UiElement.ButtonNeutral] = Jelly(UiShape.Pill, CandyNeutralTop, CandyNeutralBottom, JellyBlueDark),
                [UiElement.ButtonDisabled] = Jelly(UiShape.Pill, JellyDisabledTop, JellyDisabledBottom, JellyDisabledText, JellySmallShadowOffsetPx, false),
                [UiElement.TabActive] = Jelly(UiShape.Pill, OrangeTop, OrangeBottom, White),
                [UiElement.TabInactive] = Jelly(UiShape.Pill, CandyNeutralTop, CandyNeutralBottom, JellyBlueDark),
                [UiElement.CloseButton] = Jelly(UiShape.Disc, CandyNeutralTop, CandyNeutralBottom, JellyBlueDark, JellySmallShadowOffsetPx),
                [UiElement.NameTag] = Jelly(UiShape.Pill, PinkTop, PinkBottom, White, JellySmallShadowOffsetPx),
                [UiElement.Chip] = Jelly(UiShape.Pill, CandyNeutralTop, CandyNeutralBottom, JellyBlueDark, 0f),
                [UiElement.HudChip] = Jelly(UiShape.Pill, CandyNeutralTop, CandyNeutralBottom, JellyBlueDark, JellySmallShadowOffsetPx),
                // #1025: one dialog palette — the panel's sky gradient, white rim
                // and white text, no gloss; still a small-shadow pill.
                [UiElement.Toast] = Jelly(UiShape.Pill, SkyTop, SkyBottom, White, JellySmallShadowOffsetPx, false),
                [UiElement.Coin] = Jelly(UiShape.Disc, GoldTop, GoldBottom, JellyBlueDark, 0f),
                [UiElement.Emblem] = Jelly(UiShape.Disc, GoldTop, GoldBottom, JellyBlueDark, JellySmallShadowOffsetPx),
                [UiElement.GearButton] = Jelly(UiShape.Disc, DiscBlueTop, DiscBlueBottom, White, JellySmallShadowOffsetPx),
                [UiElement.SpeechBubble] = Jelly(UiShape.Disc, CandyNeutralTop, CandyNeutralBottom, JellyBlueDark, JellySmallShadowOffsetPx),
                [UiElement.CoachCard] = Jelly(UiShape.RoundedRect, SkyTop, SkyBottom, White, JellyShadowOffsetPx, false),
                [UiElement.ToggleTrackOn] = Jelly(UiShape.Pill, LimeTop, LimeBottom, White, 0f, false),
                [UiElement.ToggleTrackOff] = Jelly(UiShape.Pill, JellyDisabledTop, JellyDisabledBottom, JellyDisabledText, 0f, false),
                [UiElement.ToggleKnob] = Jelly(UiShape.Disc, CandyNeutralTop, CandyNeutralBottom, JellyBlueDark, 0f, true, 0f),
                [UiElement.PortraitRing] = new UiElementStyle(UiShape.Disc, PortraitFill, PortraitFill, JellyBlueDark,
                    rimColor: JellyRim, rimWidthPx: JellyRimPx),
                [UiElement.PipFilled] = Jelly(UiShape.Disc, GoldTop, GoldBottom, JellyBlueDark, 0f, true, 0f),
                [UiElement.PipEmpty] = Jelly(UiShape.Disc, JellyDisabledTop, JellyDisabledBottom, JellyBlueDark, 0f, false, 0f),
                [UiElement.ThemeCard] = new UiElementStyle(UiShape.RoundedRect, JellyCardWhite, JellyCardWhite, JellyBlueDark),
                [UiElement.ThemeCardSelected] = new UiElementStyle(UiShape.RoundedRect, JellyCardWhite, JellyCardWhite, JellyBlueDark,
                    rimColor: OrangeBottom, rimWidthPx: SelectedCardRimPx),
            };

            var t = new Dictionary<UiTextRole, UiTextStyle>
            {
                [UiTextRole.Display] = new UiTextStyle(UiFontResources.Baloo2ExtraBold, White),
                [UiTextRole.Heading] = new UiTextStyle(UiFontResources.Baloo2ExtraBold, White),
                [UiTextRole.CardHeading] = new UiTextStyle(UiFontResources.Baloo2ExtraBold, JellyBlueDark),
                [UiTextRole.Button] = new UiTextStyle(UiFontResources.Baloo2ExtraBold, White),
                [UiTextRole.NameTag] = new UiTextStyle(UiFontResources.Baloo2ExtraBold, White),
                [UiTextRole.Body] = new UiTextStyle(UiFontResources.Baloo2ExtraBold, JellyBlueDark),
                [UiTextRole.PanelBody] = new UiTextStyle(UiFontResources.Baloo2ExtraBold, White),
            };
            return new UiThemeDefinition(UiThemeId.JellyToybox, e, t);
        }
    }
}
