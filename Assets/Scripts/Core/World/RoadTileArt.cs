namespace Doggiehood.Core.World
{
    /// <summary>
    /// The road-kit model one road tile renders (#809): a
    /// <see cref="ResourceKey"/> loaded from <c>Resources/</c>, the
    /// <see cref="YawDegrees"/> that turns the imported model onto the tile, and
    /// whether the model bakes its own crosswalk paint (so the graybox fallback
    /// knows where to paint crosswalk patches to match).
    /// </summary>
    public readonly struct RoadTilePiece
    {
        public string ResourceKey { get; }
        public float YawDegrees { get; }
        public bool HasBakedCrosswalks { get; }

        public RoadTilePiece(string resourceKey, float yawDegrees, bool hasBakedCrosswalks)
        {
            ResourceKey = resourceKey;
            YawDegrees = yawDegrees;
            HasBakedCrosswalks = hasBakedCrosswalks;
        }
    }

    /// <summary>
    /// Resolves a road <see cref="TileType"/> to its whole-tile model from the
    /// approved Blender road kit (look A, "Fresh blacktop", #802), replacing the
    /// Kenney City Kit Roads pieces (#809). The kit has one model per road tile
    /// type, staged as <c>Assets/Art/World/roads/Resources/exports/road_a_&lt;Type&gt;.gltf</c>
    /// by the one-command export, so no piece is shared or composed.
    ///
    /// Each model is built in its own type's orientation in Core's ground frame
    /// (Blender x east, y north = Core X, Z; <c>dh_road_geom.py</c>). The glTF
    /// export and glTFast import put Blender (x, y) at Unity model-local
    /// (-x, -y) (<see cref="Doggiehood.Core.Art.BlenderModelAxes"/>), a
    /// half-turn, so every type takes the same <see cref="KitYawDegrees"/>.
    /// </summary>
    public static class RoadTileArt
    {
        /// <summary>Resources key prefix of a look-A kit tile; the tile type's
        /// name completes it.</summary>
        public const string KitResourcePrefix = "exports/road_a_";

        /// <summary>The half-turn that undoes the import's (x, y) → (-x, -y)
        /// ground mapping, for every kit tile.</summary>
        public const float KitYawDegrees = 180f;

        private const int TeeArmCount = 3;
        private const int FourWayArmCount = 4;

        /// <summary>The kit model for <paramref name="type"/>, or false for the
        /// roadless GreenSpace.</summary>
        public static bool TryGetPiece(TileType type, out RoadTilePiece piece)
        {
            var arms = TileCatalog.Get(type).RoadEdges.Count;
            if (arms == 0)
            {
                piece = default;
                return false;
            }

            var isIntersection = arms == TeeArmCount || arms == FourWayArmCount;
            piece = new RoadTilePiece(KitResourcePrefix + type, KitYawDegrees, isIntersection);
            return true;
        }
    }
}
