using System;
using System.Collections.Generic;

namespace Doggiehood.Core.World
{
    /// <summary>The part catalog of the 10 house bases (#777). Numbers come
    /// from the "10 bases" table in docs/specs/world/house-design.md and
    /// the attach points in art-source/blender/bases_stats.json.</summary>
    public static class HouseBases
    {
        public const int FirstBaseId = 1;
        public const int Count = 10;

        /// <summary>The first colour scheme id (Colonial White): the default an
        /// unknown scheme id falls back to. Which scheme each house gets is
        /// <see cref="HouseDesignAssignment"/> (#1110).</summary>
        public const int FirstSchemeId = 1;

        /// <summary>The 12 colour schemes (docs/specs/world/house-design.md, #814).</summary>
        public const int SchemeCount = 12;

        private const string FramingNameFormat = "base-{0:00}-framing";
        private const string FinishedNameFormat = "base-{0:00}-level1";

        private static HouseBasePart Make(int id, float width, float depth, float frontY,
            float sideX, float sideY, float backX, float backY) =>
            new HouseBasePart(id,
                string.Format(FramingNameFormat, id), string.Format(FinishedNameFormat, id),
                width, depth, frontY,
                new HouseAttachPoint(sideX, sideY), new HouseAttachPoint(backX, backY));

        private static readonly HouseBasePart[] Parts =
        {
            Make(1, 7.5f, 7.0f, -3.5f, 3.75f, -0.25f, 0.00f, 3.5f),
            Make(2, 11.4f, 7.2f, -3.6f, 5.70f, -0.15f, 1.95f, 3.6f),
            Make(3, 8.4f, 7.0f, -5.3f, 4.20f, -0.25f, 0.45f, 3.5f),
            Make(4, 8.6f, 10.0f, -5.0f, 4.30f, 1.25f, 0.55f, 5.0f),
            Make(5, 8.4f, 8.0f, -4.0f, 4.20f, 0.25f, 0.45f, 4.0f),
            Make(6, 11.0f, 7.8f, -3.9f, 5.50f, 0.15f, 1.75f, 3.9f),
            Make(7, 7.2f, 9.0f, -6.5f, 3.60f, 0.75f, -0.15f, 4.5f),
            Make(8, 9.6f, 7.6f, -5.2f, 4.80f, 0.05f, 1.05f, 3.8f),
            Make(9, 10.4f, 7.4f, -5.7f, 5.20f, -0.05f, 1.45f, 3.7f),
            Make(10, 8.0f, 8.6f, -6.3f, 4.00f, 0.55f, 0.25f, 4.3f),
        };

        public static IReadOnlyList<HouseBasePart> All => Parts;

        public static HouseBasePart Get(int baseId)
        {
            if (baseId < FirstBaseId || baseId > Count)
                throw new ArgumentOutOfRangeException(nameof(baseId), baseId, "Unknown house base id.");
            return Parts[baseId - FirstBaseId];
        }
    }
}
