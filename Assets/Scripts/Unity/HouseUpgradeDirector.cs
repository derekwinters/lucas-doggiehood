using System.Linq;
using Doggiehood.Core.World;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// Scene-side glue for house upgrades (#407). Core raises a house's level
    /// (<see cref="GameState.TryUpgradeHouse"/>), but the mesh is chosen by
    /// level <b>once</b>, at <see cref="WorldBuilder.BuildHouse(Transform, House, HouseLot, GameState)"/>
    /// time — so the already-built <see cref="HouseView"/> keeps its old mesh
    /// and the home never visibly grows. This director re-renders the world
    /// house after a successful upgrade, the mirror of how
    /// <see cref="ExpansionDirector"/> swaps an empty-lot marker for the real
    /// house on build: it finds the stale <see cref="HouseView"/> for the
    /// upgraded id, destroys it, and rebuilds through <c>BuildHouse</c> at the
    /// house's current level, then hands the fresh view to a re-wire callback
    /// so tap-to-open-profile (#208) and quest spray routing (#53) reach the
    /// rebuilt object (a fresh <see cref="HouseView"/> neither bootstrap loop
    /// has seen).
    ///
    /// Every decision stays in Core: the level and the model a house draws
    /// (<see cref="Doggiehood.Core.Art.HouseModelResolver"/>) are Core's;
    /// this layer only re-renders and re-wires. Because <c>BuildHouse</c>
    /// re-derives everything from the same Core <see cref="House"/> +
    /// <see cref="HouseLot"/>, a house's stored base and colour scheme (#1111)
    /// and a vacant house's framing (#609) survive the rebuild unchanged.
    /// </summary>
    public sealed class HouseUpgradeDirector : MonoBehaviour
    {
        public GameState State { get; private set; }

        private Transform worldRoot;
        private System.Action<HouseView> onHouseRebuilt;

        public void Init(GameState state, Transform worldRoot, System.Action<HouseView> onHouseRebuilt)
        {
            State = state;
            this.worldRoot = worldRoot;
            this.onHouseRebuilt = onHouseRebuilt;
        }

        /// <summary>Re-renders the world house for an already-upgraded id:
        /// destroys the stale <see cref="HouseView"/> and rebuilds it at the
        /// house's current level via <c>BuildHouse</c>, then re-wires the fresh
        /// view's tap handlers through the injected callback. Called only after
        /// a successful <see cref="GameState.TryUpgradeHouse"/>, so the house
        /// and its lot always resolve. Returns the rebuilt view.</summary>
        public HouseView RefreshHouse(int houseId)
        {
            var stale = FindHouseView(houseId);
            if (stale != null)
            {
                DestroyView(stale.gameObject);
            }

            var house = State.Houses.Single(h => h.Id == houseId);
            var lot = State.GetHouseLot(houseId);

            // #454: re-align the lot's front walkway to the upgraded level's door
            // BEFORE rebuilding the mesh, so the mesh pivot, the visible door, and
            // the walkway all agree at the new level. The walk network is cached
            // across upgrades (TryUpgradeHouse does not invalidate it), so this
            // patches the live graph in place; then re-render the walkway visual.
            State.WalkNetwork.RefreshFrontWalkway(lot, house.Level);
            RefreshWalkwayView(lot);

            // Rebuild the house against the live state. #1111: an upgrade moves
            // nothing, so it stands exactly where it stood.
            var rebuilt = WorldBuilder.BuildHouse(worldRoot, house, lot, State)
                .GetComponent<HouseView>();

            // #460: the backyard fence connectors are sized to the house's
            // current level's footprint (LotFence.GeometryFor(lot, state)), so
            // rebuild the fence containers now — the corrected termination points
            // must move immediately with the upgraded mesh, not only at the next
            // full world build.
            WorldBuilder.RebuildFences(worldRoot, State);

            onHouseRebuilt?.Invoke(rebuilt);
            return rebuilt;
        }

        /// <summary>#609: swaps an already-built house's model for the one Core
        /// now resolves — on a move-in, its framing for its finished house — in
        /// place on the same <see cref="HouseView"/>, with no world rebuild.
        /// Nothing else is touched: the level is unchanged, so the walkway and
        /// fences stay, and the view keeps its tap wiring. Returns the view, or
        /// null when the house has none in the scene.</summary>
        public HouseView RefreshHouseModel(int houseId)
        {
            var view = FindHouseView(houseId);
            if (view == null)
            {
                return null;
            }

            var house = State.Houses.Single(h => h.Id == houseId);
            var site = HouseSite.ForHouse(house, State.GetHouseLot(houseId), State);
            WorldBuilder.RedrawHouseModel(view, house, site);
            return view;
        }

        /// <summary>Re-renders the lot's "Walkway - N" container from the
        /// refreshed walk network (#454): destroys the stale walkway visual and
        /// rebuilds it so the pavers run to the upgraded level's door. A lot with
        /// no front-walkway edge renders nothing, same as the world-build loop.</summary>
        private void RefreshWalkwayView(HouseLot lot)
        {
            var existing = worldRoot.Find(WorldBuilder.WalkwayNamePrefix + lot.HouseId);
            if (existing != null)
            {
                DestroyView(existing.gameObject);
            }

            WorldBuilder.BuildWalkway(worldRoot, lot, State);

            // #810: a garage installed by this upgrade draws its driveway, and the
            // sidewalk it crosses moves its joints to the driveway's edges.
            WorldBuilder.RebuildDriveway(worldRoot, State, lot.HouseId);
            WorldBuilder.RefreshTilePaving(worldRoot, State);
        }

        private static HouseView FindHouseView(int houseId)
        {
            foreach (var view in Object.FindObjectsByType<HouseView>(FindObjectsSortMode.None))
            {
                if (view.HouseId == houseId)
                {
                    return view;
                }
            }

            return null;
        }

        private static void DestroyView(GameObject view)
        {
            if (Application.isPlaying)
            {
                Destroy(view);
            }
            else
            {
                DestroyImmediate(view);
            }
        }
    }
}
