namespace Doggiehood.Core.Art
{
    /// <summary>
    /// #930: where the approved Blender delivery truck (#924) lives in the
    /// game, and the names and figures the Unity <c>DeliveryTruckView</c> needs
    /// to tint it and move its parts. Each one is checked against the committed
    /// export by a Core test, so a re-export that renames a part fails CI.
    /// See art-source/blender/vehicles/delivery-truck/README.md.
    /// </summary>
    public static class DeliveryTruckModel
    {
        /// <summary>The truck's <c>Resources.Load</c> path.</summary>
        public const string ResourcePath = "delivery_truck";

        /// <summary>The truck's asset path, under its model root.</summary>
        public const string AssetPath = "Assets/Art/Vehicles/delivery-truck/Resources/" + ResourcePath + ".glb";

        /// <summary>The model is exported at the size of
        /// <c>DeliveryTruckFootprint</c>'s nominal body, so it is placed at
        /// unit scale (the Kenney model needed <c>DeliveryTruckFootprint.ModelScale</c>).</summary>
        public const float ModelScale = 1f;

        /// <summary>The one material that takes the truck's car colour (#601):
        /// a white base, so the colour multiplies to exactly the car colour.
        /// The body and rear door use it; nothing else does.</summary>
        public const string BodyMaterialName = "DH_Truck_body";

        /// <summary>The four wheel nodes. Each pivots on its own axle and rolls
        /// the truck forward when turned positively about its local X axis.</summary>
        public static readonly string[] WheelNodeNames =
        {
            "wheel_front_left", "wheel_front_right", "wheel_rear_left", "wheel_rear_right",
        };

        /// <summary>The wheels' radius, in metres.</summary>
        public const float WheelRadius = 0.42f;

        /// <summary>The rear door node: one swing door, pivoting on its hinge
        /// at the truck's left rear corner.</summary>
        public const string DoorNodeName = "door_rear";

        /// <summary>The door's fully open angle about its vertical axis, in
        /// Unity degrees. Blender's −90° becomes +90° because glTFast mirrors
        /// X: the door swings out and lies straight back along the truck's
        /// left side, leaving the kerb side clear for the package.</summary>
        public const float DoorOpenYawDegrees = 90f;

        /// <summary>The cargo hold's floor at the rear door, as a height above
        /// the ground (the bottom of the door's hinge line), in metres.</summary>
        public const float CargoSillHeight = 0.55f;

        /// <summary>The cargo hold's floor at the rear door, as a distance
        /// along the truck's forward axis from its centre (negative: behind).</summary>
        public const float CargoSillDepth = -2.32f;

        /// <summary>True for a material that takes the car colour.</summary>
        public static bool TakesCarColour(string materialName) =>
            materialName == BodyMaterialName;
    }
}
