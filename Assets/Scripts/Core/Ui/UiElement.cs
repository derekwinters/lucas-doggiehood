namespace Doggiehood.Core.Ui
{
    /// <summary>#966: every themed element of the 2D UI. Each screen names the
    /// element it draws; the active theme says how that element is painted.
    /// Adding a value here without defining it in every theme fails
    /// <c>UiThemeRegistryTests</c> (the completeness invariant).</summary>
    public enum UiElement
    {
        Panel,
        Pane,
        Row,
        StatTile,
        ButtonPositive,
        ButtonPrimary,
        ButtonNeutral,
        ButtonDisabled,
        TabActive,
        TabInactive,
        CloseButton,
        NameTag,
        Chip,
        HudChip,
        Toast,
        Coin,
        Emblem,
        GearButton,
        SpeechBubble,
        CoachCard,
        ToggleTrackOn,
        ToggleTrackOff,
        ToggleKnob,
        PortraitRing,
        PipFilled,
        PipEmpty,
        ThemeCard,
        ThemeCardSelected,
    }

    /// <summary>#966: how an element's outline is drawn.</summary>
    public enum UiShape
    {
        Pill,
        RoundedRect,
        Disc,
        Bone,
    }

    /// <summary>#966: a themed extra drawn over an element (all paint).</summary>
    public enum UiDecoration
    {
        None,
        CollarBandWithStuds,
        TwoStepRing,
    }

    /// <summary>#966: roles a piece of text can play; the theme picks the font
    /// and colour for each. <see cref="Heading"/> sits on a panel,
    /// <see cref="CardHeading"/> on a content card inside one (a different
    /// background, so a different colour); likewise <see cref="PanelBody"/>
    /// is body text straight on a panel and <see cref="Body"/> is body text on
    /// a card.</summary>
    public enum UiTextRole
    {
        Display,
        Heading,
        CardHeading,
        Button,
        NameTag,
        Body,
        PanelBody,
    }
}
