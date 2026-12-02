namespace Doggiehood.Core.Ui
{
    /// <summary>#959: the world markers drawn by the approved #844 art, one
    /// export per theme each. They float over the 3D world, so they are not
    /// <see cref="UiElement"/> chrome: the HUD keeps painting its own
    /// next-quest speech-bubble icon (#1022).</summary>
    public enum UiMarker
    {
        /// <summary>Over a dog with something to say.</summary>
        SpeechBubble,

        /// <summary>The expansion lock when the wallet covers the unlock.</summary>
        LockGold,

        /// <summary>The expansion lock when it does not: its own drawing,
        /// never a tinted gold lock.</summary>
        LockGrey,
    }
}
