namespace Doggiehood.Core.World
{
    /// <summary>A house's build state (#777): Framing while vacant, Finished
    /// once a dog moves in. Derived from <see cref="House.IsVacant"/>; never
    /// saved (docs/specs/world/house-design.md#build-states).</summary>
    public enum HouseBuildState
    {
        Framing,
        Finished,
    }
}
