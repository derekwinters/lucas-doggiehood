using Doggiehood.Core.Debugging;
using Doggiehood.Core.World;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #910: the scene half of the debug "fill lots with level-4 houses" action
    /// (docs/specs/ui/debug-performance-readout.md), so a full neighborhood can be
    /// measured on a phone without playing to it.
    ///
    /// <para>Core decides what goes where (<see cref="DebugFillPlan"/>) from the
    /// live <see cref="GameState"/> without writing to it; this only renders each
    /// planned house over the world, replacing the empty-lot marker or the lower
    /// level house on that lot. The houses are detached previews — nothing is
    /// built, charged or levelled in the real state — so the save is untouched and
    /// the next launch is exactly the neighborhood the player earned. The preview
    /// houses are display-only: they carry no tap wiring.</para>
    /// </summary>
    public sealed class DebugFillDirector : MonoBehaviour
    {
        public GameState State { get; private set; }

        private Transform worldRoot;

        public void Init(GameState state, Transform worldRoot)
        {
            State = state;
            this.worldRoot = worldRoot;
        }

        /// <summary>Renders a level-4 house on every unlocked lot that does not
        /// already show one, and returns how many lots it filled. Safe to press
        /// again: each press re-renders from the same plan.</summary>
        public int Fill()
        {
            if (State == null || worldRoot == null)
            {
                return 0;
            }

            var plan = DebugFillPlan.Compute(State);
            foreach (var entry in plan)
            {
                Replace(entry);
            }

            return plan.Count;
        }

        private void Replace(DebugFillEntry entry)
        {
            var houseId = entry.Lot.HouseId;

            var marker = worldRoot.Find(WorldBuilder.EmptyLotNamePrefix + houseId);
            if (marker != null)
            {
                DestroyNow(marker.gameObject);
            }

            var existing = worldRoot.Find(WorldBuilder.HouseNamePrefix + houseId);
            if (existing != null)
            {
                DestroyNow(existing.gameObject);
            }

            WorldBuilder.BuildHouse(worldRoot, entry.House, entry.Lot, State.WalkNetwork);
        }

        private static void DestroyNow(GameObject target)
        {
            // Rename first so a deferred Destroy never leaves a stale match for the
            // lookups above while the rebuilt house takes the same name.
            target.name = target.name + DestroyedSuffix;
            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }

        private const string DestroyedSuffix = " (replaced)";
    }
}
