using System.Linq;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.World;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// Spawns a DogView for every dog in game state (#8, #106): street dogs
    /// start on the sidewalk nearest their house — the same attach point
    /// their front walkway (#128, replacing the driveway stub) connects to
    /// on the walk network — staggered along that sidewalk so housemates
    /// don't overlap; window dogs render at their house's window anchor.
    /// </summary>
    public static class DogSpawner
    {
        public const string DogNamePrefix = "Dog - ";
        private const float StaggerDistance = 2.5f;

        public static void SpawnDogs(GameState state, Transform parent)
        {
            var perHouseIndex = state.Houses.ToDictionary(h => h.Id, h => 0);

            foreach (var dog in state.Dogs)
            {
                var index = perHouseIndex[dog.HouseId]++;
                SpawnDog(state, parent, dog, index);
            }
        }

        /// <summary>#436: spawns a single dog's <see cref="DogView"/> with the
        /// exact house-lookup/stagger/network wiring the bulk build-time
        /// <see cref="SpawnDogs"/> loop uses per dog — extracted so a live
        /// move-in (QuestDirector, on <see cref="Doggiehood.Core.Quests.QuestManager.MoveInOccurred"/>)
        /// spawns the new resident identically to a build-time dog rather than
        /// duplicating the wiring. <paramref name="indexAtHouse"/> staggers the
        /// dog along its house's sidewalk arm so housemates don't overlap.</summary>
        public static void SpawnDog(GameState state, Transform parent, Dog dog, int indexAtHouse)
        {
            var go = new GameObject(DogNamePrefix + dog.Name);
            go.transform.SetParent(parent);

            go.transform.position = SidewalkSpawnPoint(state, dog.HouseId, indexAtHouse);

            var house = Object.FindObjectsByType<HouseView>(FindObjectsSortMode.None)
                .FirstOrDefault(h => h.HouseId == dog.HouseId);
            // #398: bind the dog to the LIVE map-derived walk network so
            // it wanders the whole unlocked map — and picks up tiles
            // unlocked after it spawned — rather than the starting
            // intersection's static singleton.
            var view = go.AddComponent<DogView>();
            view.Init(dog, house != null ? house.WindowAnchor : null, () => state.WalkNetwork);
            // #937: lets the dog's debug hook plan a trip into its back yard.
            view.BindState(state);
        }

        /// <summary>The house's walkway attach point on the walk network
        /// (#128 — the sidewalk end of its front walkway), staggered along
        /// whichever sidewalk arm it sits on so multiple housemates don't
        /// spawn on top of each other. #436: the lot and walk network are
        /// resolved from the LIVE <paramref name="state"/> (not the
        /// starting-only <see cref="NeighborhoodLayout"/>), so a dog living in a
        /// built ZONE house (id >= 5 — a move-in resident, or a persisted
        /// occupied zone house on load) resolves its lot and front walkway
        /// instead of throwing. Behavior is unchanged for the four starting
        /// houses: <see cref="GameState.GetHouseLot"/> resolves their layout
        /// lots and <see cref="GameState.WalkNetwork"/> spans the starting
        /// intersection in a not-yet-expanded game.</summary>
        private static Vector3 SidewalkSpawnPoint(GameState state, int houseId, int indexAtHouse)
        {
            var lot = state.GetHouseLot(houseId);
            var network = state.WalkNetwork;

            if (!network.TryGetFrontWalkway(houseId, out var walkway))
            {
                // A lot with no walkway (no sidewalk to attach to) keeps
                // the old lot-center spawn, off the walk network entirely,
                // so it stays at road/ground level.
                return new Vector3(lot.Position.X, WorldDimensions.RoadSurfaceHeight, lot.Position.Z);
            }

            var attach = walkway.B;

            var direction = new Vector3(1f, 0f, 0f);
            // #151: the attach point is always on a sidewalk, so its
            // ground height is the raised sidewalk surface, not the road's.
            var groundY = WorldDimensions.SidewalkSurfaceHeight;
            var sidewalkEdge = network.EdgesFrom(attach)
                .Where(e => e.Kind == WalkEdgeKind.Sidewalk)
                .Select(e => (WalkEdge?)e)
                .FirstOrDefault();

            if (sidewalkEdge.HasValue)
            {
                var other = sidewalkEdge.Value.Other(attach);
                var toOther = new Vector3(other.X - attach.X, 0f, other.Z - attach.Z);
                if (toOther.sqrMagnitude > 0.0001f)
                {
                    direction = toOther.normalized;
                }

                groundY = network.GroundHeight(attach, other);
            }

            var stagger = indexAtHouse * StaggerDistance;
            return new Vector3(attach.X, groundY, attach.Z) + direction * stagger;
        }
    }
}
