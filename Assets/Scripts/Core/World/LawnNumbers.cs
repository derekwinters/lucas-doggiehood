namespace Doggiehood.Core.World
{
    /// <summary>#808: where the world finds the approved lawn's art. Each tile's lawn mesh is
    /// built at run time from Core (<see cref="LawnMeshData"/>), so the staged sample tile export
    /// is loaded only for its lawn textures; the lawn shader also samples the macro tint.</summary>
    public static class LawnArt
    {
        /// <summary>Resources key of the staged sample tile export the lawn atlas is read from
        /// (Assets/Art/World/ground/Resources/exports/).</summary>
        public const string MaterialModelResource = "exports/ground_c_tile_rec";

        /// <summary>The lawn material's name in the export.</summary>
        public const string MaterialName = "DH_Ground_lawn_c_cells8_macro";

        /// <summary>The 8-cell lawn atlas's colour and normal textures, by name.</summary>
        public const string ColorTextureName = "lawn_c_cells8_color";
        public const string NormalTextureName = "lawn_c_cells8_normal";

        /// <summary>Resources key of the macro tint map, which the export does not reference.</summary>
        public const string MacroTextureResource = "textures/ground_macro";

        /// <summary>Resources key and name of the lawn shader (built-in render pipeline).</summary>
        public const string ShaderResource = "DoggiehoodLawn";
        public const string ShaderName = "Doggiehood/Lawn";
    }

    /// <summary>
    /// The approved lawn's numbers (#801, look C with edge set 1; #808). Each value is the ground
    /// set's own (art-source/blender/environment/ground: dh_ground.py, dh_ground_tex.py,
    /// dh_mow_stripes.py), so Core builds the lawn the approved renders show
    /// (docs/specs/world/world-art.md#ground-lawns).
    /// </summary>
    public static class LawnNumbers
    {
        /// <summary>Metres per world cell; each cell shows one atlas variant (dh_ground_tex.CELL_M).</summary>
        public const double CellSize = 3.0;

        /// <summary>Shared-edge variants in the lawn atlas.</summary>
        public const int VariantCount = 8;

        /// <summary>Seed of the per-cell variant hash (dh_ground.HASH_SEED).</summary>
        public const int HashSeed = 801;

        /// <summary>The lawn atlas: <see cref="AtlasColumns"/> x <see cref="AtlasRows"/> slots of a
        /// <see cref="AtlasCell"/> px cell with <see cref="AtlasPad"/> px of wrap-around padding
        /// (dh_ground_tex.ATLASES["cells8"]: 1024 x 512).</summary>
        public const int AtlasColumns = 4;
        public const int AtlasRows = 2;
        public const int AtlasCell = 224;
        public const int AtlasPad = 16;

        /// <summary>Metres per period of the macro tint map (dh_ground_tex.MACRO_M).</summary>
        public const float MacroPeriod = 211f;

        /// <summary>The lawn's top: flat on the ground, so every concrete surface stands
        /// <see cref="PavingNumbers.SurfaceHeight"/> above it (edge set 1, "flush").</summary>
        public const float SurfaceHeight = WorldDimensions.RoadSurfaceHeight;

        /// <summary>Metres per mower pass: one stripe's width across the stripes (dh_mow_stripes.STRIPE_W).</summary>
        public const double StripeWidth = 0.75;

        /// <summary>How far a full-strength stripe moves each channel from the unmowed colour:
        /// the light stripe multiplies by 1 + this, the dark one by 1 - this (dh_mow_stripes.AMP_RGB).</summary>
        public const double StripeAmplitudeR = 0.1125;
        public const double StripeAmplitudeG = 0.0975;
        public const double StripeAmplitudeB = 0.165;

        /// <summary>The soft square wave's steepness (dh_mow_stripes.EDGE_SHARPNESS).</summary>
        public const double StripeEdgeSharpness = 6.0;

        /// <summary>Metres of soft edge on a lot's stripe mask (dh_mow_stripes.EDGE_FADE).</summary>
        public const double StripeEdgeFade = 0.05;
    }
}
