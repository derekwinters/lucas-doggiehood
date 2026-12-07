using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Cameras;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Showcase
{
    /// <summary>
    /// #868: the staging table for every STORE-SHOT ID in
    /// docs/specs/store-listing.md, derived from the showcase save
    /// (<see cref="ShowcaseSave"/>) so every pose stands on a real house,
    /// sidewalk or patio of that save.
    /// </summary>
    public static class ShowcaseShots
    {
        /// <summary>STORE-SHOT-010/015: every raw capture is 2560×1440.</summary>
        public const int WidthPx = 2560;
        public const int HeightPx = 1440;

        /// <summary>STORE-SHOT-015: the committed raw captures' folder.</summary>
        public const string RawFolder = "store/screenshots/raw";

        public const string Neighborhood = "STORE-SHOT-001";
        public const string Conversation = "STORE-SHOT-002";
        public const string Delivery = "STORE-SHOT-003";
        public const string Patio = "STORE-SHOT-004";
        public const string Welcome = "STORE-SHOT-005";
        public const string Unlock = "STORE-SHOT-006";

        // Camera zooms (the controller's zoom, as the game's pinch sets it).
        public const float NeighborhoodZoom = 34f;
        public const float ConversationZoom = 16f;
        public const float DeliveryZoom = 16f;
        public const float PatioZoom = 9f;
        public const float WelcomeZoom = 20f;
        public const float UnlockZoom = 40f;

        /// <summary>The walking dogs of STORE-SHOT-001, beside the asking dog.</summary>
        public static readonly IReadOnlyList<string> WalkingDogNames = new[] { "Zeus", "Bailey", "Scout" };

        /// <summary>Each walking dog is this far along its sidewalk from its
        /// house's walkway, so it is clearly out on the street.</summary>
        public const float WalkOutMeters = 3f;

        /// <summary>Clip times: a mid-stride walk, and settled idles.</summary>
        public const float WalkClipSeconds = 0.35f;
        public const float SettledClipSeconds = 0.5f;

        /// <summary>A welcome-household dog stands this far from its housemate.</summary>
        public const float HouseholdSpacingMeters = 1.2f;

        /// <summary>Degrees in a half turn, for atan2 → degrees.</summary>
        private const float DegreesPerRadian = 180f / (float)Math.PI;

        /// <summary>The starting intersection's tile (the game's origin).</summary>
        public static readonly TileCoordinate StartingIntersection = new TileCoordinate(0, 0);

        public static string RawPath(string shotId) => RawFolder + "/" + shotId + ".png";

        public static IReadOnlyList<ShowcaseShotDefinition> For(GameState showcase)
        {
            if (showcase == null) throw new ArgumentNullException(nameof(showcase));

            var yaw = CameraController.DefaultYaw;
            var network = showcase.WalkNetwork;

            var walkers = WalkingDogNames.Select(name => Walking(showcase, network, name)).ToList();
            var asking = Standing(showcase, network, ShowcaseSave.AskingDogName, DogClip.Idle, 0f);
            var neighborhoodFocus = Midpoint(
                TileGeometry.CenterOf(StartingIntersection),
                TileGeometry.CenterOf(showcase.UnlockedTiles[0]));

            var delivery = Standing(showcase, network, ShowcaseSave.DeliveryDogName, DogClip.SitIdle, 0f);

            var bed = showcase.Decorations.Single(d =>
                d.HouseId == ShowcaseSave.PatioHouseId && d.ItemName == ComfortItemModels.BedItemName);
            var bedPose = Decorations.ComfortItemPose.For(showcase, bed);
            var resting = new ShowcaseDogPose(ShowcaseSave.RestingDogName, bedPose.Position,
                bedPose.Height + ComfortItemModels.RestHeightFor(bed.ItemName), bedPose.YawDegrees,
                DogClip.LieIdle, SettledClipSeconds);

            var household = ShowcaseSave.NewestHousehold(showcase);
            var welcome = household.Select((dog, i) => Standing(showcase, network, dog.Name, DogClip.TailWag, i * HouseholdSpacingMeters)).ToList();
            var welcomeHouse = showcase.GetHouseLot(household[0].HouseId).Position;

            var unlockFocus = TileGeometry.CenterOf(ShowcaseSave.UnlockOffer(showcase));

            return new[]
            {
                new ShowcaseShotDefinition(Neighborhood, new ShowcaseCameraPose(neighborhoodFocus, NeighborhoodZoom, yaw),
                    ShowcaseShotOverlay.None, walkers.Concat(new[] { asking }).ToList()),
                new ShowcaseShotDefinition(Conversation, new ShowcaseCameraPose(asking.Position, ConversationZoom, yaw),
                    ShowcaseShotOverlay.Conversation, new[] { asking }),
                new ShowcaseShotDefinition(Delivery, new ShowcaseCameraPose(delivery.Position, DeliveryZoom, yaw),
                    ShowcaseShotOverlay.QuestCompleteToast, new[] { delivery }),
                new ShowcaseShotDefinition(Patio, new ShowcaseCameraPose(resting.Position, PatioZoom, yaw),
                    ShowcaseShotOverlay.None, new[] { resting }),
                new ShowcaseShotDefinition(Welcome, new ShowcaseCameraPose(welcomeHouse, WelcomeZoom, yaw),
                    ShowcaseShotOverlay.WelcomePopup, welcome),
                new ShowcaseShotDefinition(Unlock, new ShowcaseCameraPose(unlockFocus, UnlockZoom, yaw),
                    ShowcaseShotOverlay.UnlockDialog, walkers),
            };
        }

        /// <summary>A dog out on the sidewalk past its house's walkway, mid-stride, facing along it.</summary>
        private static ShowcaseDogPose Walking(GameState state, WalkNetwork network, string name)
        {
            var dog = state.Dogs.Single(d => d.Name == name);
            var (attach, direction) = Sidewalk(network, dog.HouseId);
            var position = new GridPoint(attach.X + direction.X * WalkOutMeters, attach.Z + direction.Z * WalkOutMeters);
            return new ShowcaseDogPose(name, position, WorldDimensions.SidewalkSurfaceHeight, Facing(direction),
                DogClip.Walk, WalkClipSeconds);
        }

        /// <summary>A dog standing at the sidewalk end of its own front walkway,
        /// <paramref name="alongMeters"/> along the sidewalk, facing the street.</summary>
        private static ShowcaseDogPose Standing(GameState state, WalkNetwork network, string name, DogClip clip, float alongMeters)
        {
            var dog = state.Dogs.Single(d => d.Name == name);
            var (attach, direction) = Sidewalk(network, dog.HouseId);
            network.TryGetFrontWalkway(dog.HouseId, out var walkway);
            var toStreet = new GridPoint(attach.X - walkway.A.X, attach.Z - walkway.A.Z);
            var position = new GridPoint(attach.X + direction.X * alongMeters, attach.Z + direction.Z * alongMeters);
            return new ShowcaseDogPose(name, position, WorldDimensions.SidewalkSurfaceHeight, Facing(toStreet),
                clip, SettledClipSeconds);
        }

        /// <summary>The house's walkway attach point and the unit direction of
        /// the first sidewalk leaving it.</summary>
        private static (GridPoint Attach, GridPoint Direction) Sidewalk(WalkNetwork network, int houseId)
        {
            if (!network.TryGetFrontWalkway(houseId, out var walkway))
            {
                throw new InvalidOperationException($"ShowcaseShots: house {houseId} has no front walkway.");
            }

            var attach = walkway.B;
            var edge = network.EdgesFrom(attach).First(e => e.Kind == WalkEdgeKind.Sidewalk);
            var other = edge.Other(attach);
            var dx = other.X - attach.X;
            var dz = other.Z - attach.Z;
            var length = (float)Math.Sqrt(dx * dx + dz * dz);
            return (attach, new GridPoint(dx / length, dz / length));
        }

        private static float Facing(GridPoint direction) =>
            (float)Math.Atan2(direction.X, direction.Z) * DegreesPerRadian;

        private static GridPoint Midpoint(GridPoint a, GridPoint b) =>
            new GridPoint((a.X + b.X) / 2f, (a.Z + b.Z) / 2f);
    }
}
