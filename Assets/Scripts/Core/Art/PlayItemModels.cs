using System.Collections.Generic;
using Doggiehood.Core.Economy;

namespace Doggiehood.Core.Art
{
    /// <summary>
    /// #928: one approved model of a play item: a toy design (#332) or a ball
    /// colour (#333). Its pivot is on the ground at the centre of its
    /// footprint and it is placed at scale 1.
    /// </summary>
    public sealed class PlayItemVariant
    {
        public PlayItemVariant(string itemName, string id, string nodeName, string materialName,
            string resourcePath, string assetPath)
        {
            ItemName = itemName;
            Id = id;
            NodeName = nodeName;
            MaterialName = materialName;
            ResourcePath = resourcePath;
            AssetPath = assetPath;
        }

        /// <summary>The <see cref="ItemCatalog"/> name: toy or ball.</summary>
        public string ItemName { get; }

        /// <summary>The design or colour, as the art kit names its export
        /// (for example "rubber_chicken" or "navy").</summary>
        public string Id { get; }

        /// <summary>The export's one node.</summary>
        public string NodeName { get; }

        /// <summary>A material only this variant's export carries.</summary>
        public string MaterialName { get; }

        /// <summary>The model's <c>Resources.Load</c> path.</summary>
        public string ResourcePath { get; }

        /// <summary>The model's asset path, under the items model root.</summary>
        public string AssetPath { get; }
    }

    /// <summary>
    /// #928: the play item to model lookup, keyed by <see cref="ItemCatalog"/>
    /// name: the toy's five designs (#332) and the ball's six colours (#333).
    /// Every other subject has no model here (the lost puppy is its breed's
    /// model, #922). Each dog has one toy design and one ball colour, kept
    /// for good (Derek, 2026-12-03): both are derived from the dog's name
    /// alone (<see cref="ToyDesignOf"/>, <see cref="BallColourOf"/>), so they
    /// are the same on every load and need nothing in the save. The same
    /// pick is for every place that shows the dog's toy or ball (a lost item
    /// #928, a delivered toy #929/#977).
    /// </summary>
    public static class PlayItemModels
    {
        private const string ItemsRoot = "Assets/Art/Items/";
        private const string ResourcesFolder = "/Resources/";
        private const string GltfFile = ".gltf";

        private const string ToyResourcePrefix = "exports/toy_";
        private const string ToyNodePrefix = "toy_";
        private const string BallResourcePrefix = "exports/ball_";
        private const string BallNodeName = "ball";
        private const string BallMaterialPrefix = "DH_Item_Ball_";

        private const string ChewBoneFolder = "chew-bone";
        private const string ChewBoneKey = "chew_bone";
        private const string ChewBoneResource = "exports/chew_bone";
        private const string ChewBoneMaterial = "DH_Item_ChewBone";

        // The toy designs (#332): export key, one of its materials. The art
        // kit's order; the pick indexes into it, so never reorder it.
        private static readonly string[,] ToyKit =
        {
            { "disc", "DH_Toy_disc_plastic" },
            { "chew_cone", "DH_Toy_cone_rubber" },
            { "hotdog", "DH_Toy_hotdog_sausage" },
            { "rubber_chicken", "DH_Toy_chicken_yellow" },
            { "rope_knot", "DH_Toy_rope_orange" },
        };

        // The ball colours (#333): export key, material colour name. The art
        // kit's order; the pick indexes into it, so never reorder it.
        private static readonly string[,] BallKit =
        {
            { "blue", "Blue" },
            { "orange", "Orange" },
            { "red", "Red" },
            { "magenta", "Magenta" },
            { "purple", "Purple" },
            { "navy", "Navy" },
        };

        private const int KitKey = 0;
        private const int KitMaterial = 1;

        // The 32-bit FNV-1a offset basis and prime.
        private const uint HashBasis = 2166136261u;
        private const uint HashPrime = 16777619u;

        /// <summary>The toy's designs, in the art kit's order.</summary>
        public static IReadOnlyList<PlayItemVariant> ToyDesigns { get; } = BuildToys();

        /// <summary>The ball's colours, in the art kit's order.</summary>
        public static IReadOnlyList<PlayItemVariant> BallColours { get; } = BuildBalls();

        /// <summary>#929: the chew bone's one approved model (#923). Its folder
        /// is the art kit's "chew-bone", since the catalog name has a space.</summary>
        public static PlayItemVariant ChewBone { get; } = new PlayItemVariant(
            ItemCatalog.ChewBoneItemName, ChewBoneKey, ChewBoneKey, ChewBoneMaterial,
            ChewBoneResource, ItemsRoot + ChewBoneFolder + ResourcesFolder + ChewBoneResource + GltfFile);

        /// <summary>#929: the model a delivered <paramref name="itemName"/>
        /// shows: the toy design or ball colour of the dog that asked for it
        /// (<paramref name="ownerDogName"/>), or the chew bone; null for
        /// anything that is not a toy.</summary>
        public static PlayItemVariant DeliveredModelFor(string itemName, string ownerDogName) =>
            itemName == ItemCatalog.ChewBoneItemName ? ChewBone : ModelFor(itemName, ownerDogName);

        /// <summary>True for the toy and the ball.</summary>
        public static bool HasModel(string itemName) =>
            itemName == ItemCatalog.ToyItemName || itemName == ItemCatalog.BallItemName;

        /// <summary>The model a dog's <paramref name="itemName"/> shows: its
        /// toy design or its ball colour; null for any other subject.</summary>
        public static PlayItemVariant ModelFor(string itemName, string dogName)
        {
            if (itemName == ItemCatalog.ToyItemName)
            {
                return ToyDesignOf(dogName);
            }

            if (itemName == ItemCatalog.BallItemName)
            {
                return BallColourOf(dogName);
            }

            return null;
        }

        /// <summary>The dog's toy design: its name's hash, mod the design
        /// count.</summary>
        public static PlayItemVariant ToyDesignOf(string dogName) =>
            ToyDesigns[(int)(HashOf(dogName) % (uint)ToyDesigns.Count)];

        /// <summary>The dog's ball colour: its name's hash, divided by the
        /// design count, mod the colour count, so it doesn't follow the toy.</summary>
        public static PlayItemVariant BallColourOf(string dogName) =>
            BallColours[(int)(HashOf(dogName) / (uint)ToyDesigns.Count % (uint)BallColours.Count)];

        /// <summary>The 32-bit FNV-1a hash of the name's UTF-16 code units:
        /// fixed, so the same on every run, platform and version (unlike
        /// <c>string.GetHashCode</c>).</summary>
        private static uint HashOf(string name)
        {
            var hash = HashBasis;
            foreach (var c in name ?? string.Empty)
            {
                hash = unchecked((hash ^ c) * HashPrime);
            }

            return hash;
        }

        private static string AssetPath(string itemName, string resource) =>
            ItemsRoot + itemName + ResourcesFolder + resource + GltfFile;

        private static IReadOnlyList<PlayItemVariant> BuildToys()
        {
            var toys = new List<PlayItemVariant>();
            for (var i = 0; i < ToyKit.GetLength(0); i++)
            {
                var key = ToyKit[i, KitKey];
                var resource = ToyResourcePrefix + key;
                toys.Add(new PlayItemVariant(ItemCatalog.ToyItemName, key, ToyNodePrefix + key,
                    ToyKit[i, KitMaterial], resource, AssetPath(ItemCatalog.ToyItemName, resource)));
            }

            return toys;
        }

        private static IReadOnlyList<PlayItemVariant> BuildBalls()
        {
            var balls = new List<PlayItemVariant>();
            for (var i = 0; i < BallKit.GetLength(0); i++)
            {
                var key = BallKit[i, KitKey];
                var resource = BallResourcePrefix + key;
                balls.Add(new PlayItemVariant(ItemCatalog.BallItemName, key, BallNodeName,
                    BallMaterialPrefix + BallKit[i, KitMaterial], resource,
                    AssetPath(ItemCatalog.BallItemName, resource)));
            }

            return balls;
        }
    }
}
