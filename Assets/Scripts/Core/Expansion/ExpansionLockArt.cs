using Doggiehood.Core.Ui;

namespace Doggiehood.Core.Expansion
{
    /// <summary>
    /// #959: which drawing an expansion lock shows. Invariant — the lock's
    /// look is always a drawn sprite chosen by affordability: gold when the
    /// wallet covers the unlock, the separately drawn grey lock when not. The
    /// game never recolours, tints or dims a lock sprite, so no colour is part
    /// of this choice. The same affordability gates the lock's tap (#178/#343),
    /// so what the lock promises is what the tap does.
    /// </summary>
    public static class ExpansionLockArt
    {
        public static UiMarker MarkerFor(ExpansionIndicatorState state)
        {
            return MarkerFor(state.IsAffordable);
        }

        public static UiMarker MarkerFor(bool isAffordable)
        {
            return isAffordable ? UiMarker.LockGold : UiMarker.LockGrey;
        }
    }
}
