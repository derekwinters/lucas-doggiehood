using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;

namespace Doggiehood.Core.World
{
    /// <summary>
    /// One house on its real lot, in the world (#1111): its Blender base drawn at
    /// its <see cref="HouseLotPlacement"/>, and everything fitted around it from its
    /// <see cref="LotLayout"/>: the front door the walkway meets, the outline fence
    /// connectors end at, the yard trees, the pool, the back-door spot and the
    /// level-4 outline nothing else may stand on
    /// (docs/specs/world/house-design.md#placement-on-the-lot).
    ///
    /// A pure function of the lot, its stored base, its lot kind, its roads and its
    /// facing; nothing is saved. <see cref="For(HouseLot, GameState)"/> reads those
    /// from the game; the other factories serve callers with less in hand.
    /// </summary>
    public sealed class HouseSite
    {
        private const int DeadEndRoadEdgeCount = 1;

        private HouseSite(HouseLot lot, LotFrame frame, LotLayout layout)
        {
            Lot = lot;
            Frame = frame;
            Layout = layout;

            var placement = layout.Placement;
            Position = frame.ToWorld(placement.PivotAcross, placement.PivotDepth);
            YawDegrees = HousePlacement.ModelYawDegrees(frame.Facing, BlenderModelAxes.YawOffsetDegrees);

            var baseLocal = HousePieces.BaseFootprint(layout.BaseId, layout.Mirrored);
            FrontDoor = frame.ToWorld(
                placement.PivotAcross + HousePieces.FrontDoorX(layout.BaseId, layout.Mirrored),
                placement.PivotDepth + baseLocal.MinY);

            Level4Parts = new[]
            {
                frame.ToWorld(placement.ToLot(baseLocal)),
                frame.ToWorld(placement.ToLot(HousePieces.Get(layout.BaseId, HousePieceType.Garage, layout.Mirrored).Footprint)),
                frame.ToWorld(placement.ToLot(HousePieces.Get(layout.BaseId, HousePieceType.Deck, layout.Mirrored).Footprint)),
                frame.ToWorld(placement.ToLot(HousePieces.Get(layout.BaseId, HousePieceType.Patio, layout.Mirrored).Footprint)),
            };
            DrawnOutline = Level4Parts[0];
            Level4Bounds = frame.ToWorld(placement.ToLot(HousePieces.Level4Footprint(layout.BaseId, layout.Mirrored)));

            var placed = layout.Trees
                .Select(t => new YardTreePlacement(frame.ToWorld(t.X, t.Y), t.Kind, t.Species, t.Scale))
                .ToList();
            FrontTrees = placed.Where((t, i) => layout.Trees[i].IsFront).ToList();
            BackTrees = placed.Where((t, i) => !layout.Trees[i].IsFront).ToList();
            Trees = FrontTrees.Concat(BackTrees).ToList();
            var slot = layout.PoolSlot;
            var steps = slot.StepsDirection;
            // Lot +X is the frame's Right and lot +Y runs away from the street (−Facing).
            var stepsWorld = new GridPoint(
                frame.Right.X * steps.X - frame.Facing.X * steps.Z,
                frame.Right.Z * steps.X - frame.Facing.Z * steps.Z);
            var pivot = frame.ToWorld(slot.Pivot.X, slot.Pivot.Z);
            // The model's steps are its front (Blender −Y, model-local +Z), so it is turned
            // to face them the way a house is turned to face its street.
            PoolPose = new PoolPose(slot.Shape, pivot, stepsWorld,
                HousePlacement.ModelYawDegrees(stepsWorld, BlenderModelAxes.YawOffsetDegrees),
                frame.ToWorld(slot.Footprint));
            PoolPosition = pivot;
            BackDoorSpot = frame.ToWorld(layout.BackDoorSpot.X, layout.BackDoorSpot.Z);
            ToySlots = layout.Reservations
                .Where(r => r.Kind == LotReservationKind.ToySlot)
                .Select(r => frame.ToWorld(r.Shape.CenterX, r.Shape.CenterY))
                .ToList();

            ComfortApproaches = layout.ComfortApproaches.Select(p => frame.ToWorld(p.X, p.Z)).ToList();
            BenchFootprint = layout.BenchSlot.HasValue ? frame.ToWorld(layout.BenchSlot.Value) : (LotRect?)null;

            var half = frame.Envelope.Width / 2f;
            BackYard = frame.ToWorld(new HouseRect(
                -half + LotLayout.FenceLineClearance, half - LotLayout.FenceLineClearance,
                layout.BackYardMinY, frame.Envelope.RearDepth - LotLayout.FenceLineClearance));
        }

        public HouseLot Lot { get; }
        public LotFrame Frame { get; }
        public LotLayout Layout { get; }
        public int BaseId => Layout.BaseId;

        /// <summary>Whether the base is drawn mirrored left to right (its pieces on lot −X).</summary>
        public bool Mirrored => Layout.Mirrored;

        /// <summary>Where the base's pivot stands in the world.</summary>
        public GridPoint Position { get; }

        /// <summary>The base model's world yaw: facing its street, with the Blender axis
        /// convention and no extra yaw offset.</summary>
        public float YawDegrees { get; }

        /// <summary>The front walkway's house end: on the door's line, at the base's front-most step.</summary>
        public GridPoint FrontDoor { get; }

        /// <summary>The base's finished outline (bounds_finished); the installed pieces draw
        /// beside it (#783), and the fence meets the house at <see cref="FenceConnectorEnds"/>.</summary>
        public LotRect DrawnOutline { get; }

        /// <summary>#783/#979: where the backyard fence's two connectors end on the house at
        /// <paramref name="level"/> (<see cref="HousePieces.FenceConnectorEnds"/>), in the
        /// world: the house-local −X end, then the +X end.</summary>
        public (GridPoint Low, GridPoint High) FenceConnectorEnds(int level)
        {
            var (low, high) = HousePieces.FenceConnectorEnds(BaseId, level, Mirrored);
            var placement = Layout.Placement;
            return (Frame.ToWorld(placement.PivotAcross + low.X, placement.PivotDepth + low.Y),
                Frame.ToWorld(placement.PivotAcross + high.X, placement.PivotDepth + high.Y));
        }

        /// <summary>The base, garage, deck and patio outlines, in that order, built or not.</summary>
        public IReadOnlyList<LotRect> Level4Parts { get; }

        /// <summary>The level-4 footprint's bounding rectangle.</summary>
        public LotRect Level4Bounds { get; }

        /// <summary>The lot's whole yard: its front trees followed by its back trees (#702).</summary>
        public IReadOnlyList<YardTreePlacement> Trees { get; }
        public IReadOnlyList<YardTreePlacement> FrontTrees { get; }
        public IReadOnlyList<YardTreePlacement> BackTrees { get; }

        /// <summary>#926: where the pool model stands: its pivot, the centre of its water. Off
        /// the slot's centre by the steps' overhang (<see cref="PoolPose"/>).</summary>
        public GridPoint PoolPosition { get; }

        /// <summary>#926: how the lot's pool model stands in its reserved slot, in the world.</summary>
        public PoolPose PoolPose { get; }

        public GridPoint BackDoorSpot { get; }

        /// <summary>#929: the centres of the lot's reserved toy slots, in the world, in the
        /// order the layout placed them. Each toy kind takes its own one
        /// (<see cref="ToyPlacement.SlotIndexFor"/>).</summary>
        public IReadOnlyList<GridPoint> ToySlots { get; }

        /// <summary>The back yard a dog may walk in: behind the front line, inside the fence line.</summary>
        public LotRect BackYard { get; }

        /// <summary>#812: the intersection bench's reserved footprint, in the world, when this lot holds it.</summary>
        public LotRect? BenchFootprint { get; }

        /// <summary>#967: where a dog stands, just off the patio, to reach the comfort item
        /// (<see cref="LotLayout.ComfortApproaches"/>), in the world.</summary>
        public IReadOnlyList<GridPoint> ComfortApproaches { get; }

        /// <summary>#967: the world yaw a comfort item is drawn at: its house's, so the
        /// item is turned with the house and its long side runs across the patio.</summary>
        public float ComfortYawDegrees => YawDegrees;

        /// <summary>#967: the world rectangle <paramref name="itemName"/> covers on the
        /// patio (<see cref="LotLayout.ComfortSpotFor"/>).</summary>
        public LotRect ComfortFootprintFor(string itemName) => Frame.ToWorld(Layout.ComfortSpotFor(itemName));

        /// <summary>#967: where <paramref name="itemName"/> stands on the patio, in the
        /// world: the centre of its footprint, which is its model's pivot.</summary>
        public GridPoint ComfortSpotFor(string itemName) => ComfortFootprintFor(itemName).Center;

        /// <summary>The site from a lot's frame and its layout.</summary>
        public static HouseSite Resolve(HouseLot lot, LotFrame frame, LotLayout layout)
        {
            if (lot == null) throw new ArgumentNullException(nameof(lot));
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            return new HouseSite(lot, frame, layout);
        }

        /// <summary>The site of a lot with base <paramref name="baseId"/>, mirrored or not
        /// (#980), traced against <paramref name="roads"/> and facing <paramref name="facing"/>.
        /// <paramref name="tileType"/> is the type of the lot's tile, when known: on an
        /// intersection, the lot at its bench corner reserves the bench (#812).</summary>
        public static HouseSite Resolve(HouseLot lot, int baseId, bool mirrored, LotKind kind, IReadOnlyList<Road> roads,
            GridPoint facing, TileType? tileType = null)
        {
            if (lot == null) throw new ArgumentNullException(nameof(lot));
            var frame = LotFrame.For(lot, roads, facing);
            var bench = tileType.HasValue
                && StreetPropLayout.BenchCorner(tileType.Value, LotBounds.NearestTileCoordinate(lot.Position)) == lot.Quadrant
                    ? frame.SideStreet
                    : LotSideStreet.None;
            var layout = LotLayout.Compute(kind, frame.Envelope, baseId, mirrored, LotLayout.SeedFor(lot.HouseId), bench);
            return new HouseSite(lot, frame, layout);
        }

        /// <summary>The site of a lot with <paramref name="design"/>'s base and mirror.</summary>
        public static HouseSite Resolve(HouseLot lot, HouseDesign design, LotKind kind, IReadOnlyList<Road> roads,
            GridPoint facing, TileType? tileType = null) =>
            Resolve(lot, design.BaseId, design.Mirrored, kind, roads, facing, tileType);

        /// <summary>A starting lot's site, from the starting layout alone: its fixed
        /// starter base, the origin roads and its walkway's facing.</summary>
        public static HouseSite For(HouseLot lot)
        {
            if (lot == null) throw new ArgumentNullException(nameof(lot));
            return Resolve(lot, HouseDesignAssignment.For(lot.HouseId), KindFor(lot, TileType.FourWay),
                NeighborhoodLayout.Roads, HousePlacement.FrontFacing(lot), TileType.FourWay);
        }

        /// <summary>A lot's site from its tile and a map-spanning walk network, with the
        /// base and mirror the lot rolled at unlock (an unbuilt lot's design).</summary>
        public static HouseSite For(HouseLot lot, TileType tileType, WalkNetwork network)
        {
            if (lot == null) throw new ArgumentNullException(nameof(lot));
            return Resolve(lot, HouseDesignAssignment.For(lot.HouseId), KindFor(lot, tileType),
                LotBounds.RoadsFor(lot, tileType), HousePlacement.PredeterminedFrontFacing(lot, network), tileType);
        }

        /// <summary>A lot's site in <paramref name="state"/>: its stored base, its lot kind,
        /// its own tile's roads and its street-ward facing in the live walk network.</summary>
        public static HouseSite For(HouseLot lot, GameState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            return For(lot, state, HousePlacement.PredeterminedFrontFacing(lot, state.WalkNetwork));
        }

        /// <summary><see cref="For(HouseLot, GameState)"/> with the facing given, for the walk
        /// network's own build, which must not read the network it is building.</summary>
        public static HouseSite For(HouseLot lot, GameState state, GridPoint facing)
        {
            if (lot == null) throw new ArgumentNullException(nameof(lot));
            if (state == null) throw new ArgumentNullException(nameof(state));
            var tileType = state.Map.GetTileAt(LotBounds.NearestTileCoordinate(lot.Position));
            return Resolve(lot, BaseIdFor(lot.HouseId, state), MirroredFor(lot.HouseId, state),
                state.LotKindForHouse(lot.HouseId), LotBounds.RoadsFor(lot, tileType), facing, tileType);
        }

        /// <summary>Where base <paramref name="baseId"/>'s front door step is in its
        /// imported model's local ground frame (X, Z), unmirrored: the door's line at
        /// the base's front-most step, through <see cref="BlenderModelAxes"/>. A drawn
        /// model's yaw and mirror carry it to <see cref="FrontDoor"/>.</summary>
        public static GridPoint FrontDoorModelLocal(int baseId)
        {
            return BlenderModelAxes.BlenderToModelLocal(
                new HouseAttachPoint(HousePieces.FrontDoorX(baseId), HousePieces.BaseFootprint(baseId).MinY));
        }

        /// <summary>The site of <paramref name="house"/>'s own base on a starting
        /// <paramref name="lot"/>, from the starting layout alone (no game state).</summary>
        public static HouseSite ForHouse(House house, HouseLot lot)
        {
            if (house == null) throw new ArgumentNullException(nameof(house));
            if (lot == null) throw new ArgumentNullException(nameof(lot));
            return Resolve(lot, house.BaseId, house.Mirrored, KindFor(lot, TileType.FourWay), NeighborhoodLayout.Roads,
                HousePlacement.FrontFacing(lot), TileType.FourWay);
        }

        /// <summary>The site of <paramref name="house"/>'s own base on <paramref name="lot"/>,
        /// framed as <paramref name="state"/> frames the lot — for a house the world draws
        /// that is not (yet) the state's, such as a debug-fill preview.</summary>
        public static HouseSite ForHouse(House house, HouseLot lot, GameState state)
        {
            if (house == null) throw new ArgumentNullException(nameof(house));
            if (lot == null) throw new ArgumentNullException(nameof(lot));
            if (state == null) throw new ArgumentNullException(nameof(state));
            var tileType = state.Map.GetTileAt(LotBounds.NearestTileCoordinate(lot.Position));
            return Resolve(lot, house.BaseId, house.Mirrored, state.LotKindForHouse(lot.HouseId),
                LotBounds.RoadsFor(lot, tileType), HousePlacement.PredeterminedFrontFacing(lot, state.WalkNetwork),
                tileType);
        }

        /// <summary>#980: a lot's mirror in <paramref name="state"/>: its built house's saved
        /// mirror, else the mirror its lot rolled at unlock. Never the side street's side.</summary>
        public static bool MirroredFor(int houseId, GameState state)
        {
            var house = state.Houses.FirstOrDefault(h => h.Id == houseId);
            if (house != null) return house.Mirrored;
            return state.AssignedLotDesigns.TryGetValue(houseId, out var design)
                ? design.Mirrored
                : HouseDesignAssignment.For(houseId).Mirrored;
        }

        /// <summary>A lot's base in <paramref name="state"/>: its built house's stored base,
        /// else the design its lot rolled at unlock.</summary>
        public static int BaseIdFor(int houseId, GameState state)
        {
            var house = state.Houses.FirstOrDefault(h => h.Id == houseId);
            if (house != null) return house.BaseId;
            return state.AssignedLotDesigns.TryGetValue(houseId, out var design)
                ? design.BaseId
                : HouseDesignAssignment.For(houseId).BaseId;
        }

        /// <summary>The lot kind of <paramref name="lot"/> on a tile of <paramref name="tileType"/>.</summary>
        public static LotKind KindFor(HouseLot lot, TileType tileType)
        {
            if (NeighborhoodLayout.HouseLots.Any(l => l.HouseId == lot.HouseId)) return LotKind.Starter;
            return TileCatalog.Get(tileType).RoadEdges.Count == DeadEndRoadEdgeCount ? LotKind.CulDeSac : LotKind.Zone;
        }
    }
}
