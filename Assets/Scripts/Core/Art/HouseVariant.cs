namespace Doggiehood.Core.Art
{
    /// <summary>
    /// The rolled visual identity of a zone-built house (#299): which of the
    /// five Kenney level-mesh ladders it rendered through
    /// (<see cref="LadderId"/>, 1-5) and which of the 20 generated palette
    /// tints multiplied over its mesh (<see cref="TintIndex"/>, 0-19). Both
    /// are assigned once at build time by <see cref="HouseVariantAssignment"/>
    /// and persist across the house's L1->L4 upgrades. Starting houses
    /// (ids 1-4) have no variant.
    ///
    /// #789: the Kenney ladders and their meshes are retired — every house
    /// draws its Blender base (#1111). The variant stays as a migration-only
    /// save record (#779 maps ladder N to base N); its removal is #1113.
    /// </summary>
    public readonly struct HouseVariant
    {
        public int LadderId { get; }
        public int TintIndex { get; }

        public HouseVariant(int ladderId, int tintIndex)
        {
            LadderId = ladderId;
            TintIndex = tintIndex;
        }
    }
}
