namespace Doggiehood.Core.World
{
    /// <summary>One of the 10 house bases in the part catalog (#777):
    /// model names, declared footprint (the wall rectangle, centred on the
    /// pivot), front line and the Side and Back attach points
    /// (docs/specs/world/house-design.md#the-10-bases).</summary>
    public sealed class HouseBasePart
    {
        public int Id { get; }
        public string FramingModelName { get; }
        public string FinishedModelName { get; }

        /// <summary>Wall rectangle size across the house (X), metres.</summary>
        public float FootprintWidth { get; }

        /// <summary>Wall rectangle size front to back (Y), metres.</summary>
        public float FootprintDepth { get; }

        /// <summary>The line that takes the front setback (FRONT_Y).</summary>
        public float FrontLineY { get; }

        public HouseAttachPoint Side { get; }
        public HouseAttachPoint Back { get; }

        public HouseBasePart(int id, string framingModelName, string finishedModelName,
            float footprintWidth, float footprintDepth, float frontLineY,
            HouseAttachPoint side, HouseAttachPoint back)
        {
            Id = id;
            FramingModelName = framingModelName;
            FinishedModelName = finishedModelName;
            FootprintWidth = footprintWidth;
            FootprintDepth = footprintDepth;
            FrontLineY = frontLineY;
            Side = side;
            Back = back;
        }
    }
}
