using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Doggiehood.Core.Art
{
    /// <summary>
    /// #932: one colour a comfort item can be delivered in. The bed and the
    /// cushion share one export and are tinted per colour (each material named
    /// in <see cref="MaterialTints"/> takes its hex as its base colour); each
    /// blanket colourway is its own textured export and is never tinted.
    /// </summary>
    public sealed class ComfortItemColour
    {
        public ComfortItemColour(string name, string resourcePath, string assetPath,
            IReadOnlyDictionary<string, string> materialTints)
        {
            Name = name;
            Id = ComfortItemModels.SlugOf(name);
            ResourcePath = resourcePath;
            AssetPath = assetPath;
            MaterialTints = materialTints;
        }

        /// <summary>The colour's stable save id: a slug of its name, so
        /// reordering or adding colours never repaints a delivered item.</summary>
        public string Id { get; }

        /// <summary>The colour's name, as the art kit lists it.</summary>
        public string Name { get; }

        /// <summary>The model's <c>Resources.Load</c> path.</summary>
        public string ResourcePath { get; }

        /// <summary>The model's asset path, under the items model root.</summary>
        public string AssetPath { get; }

        /// <summary>Material name to the hex its base colour is set to. Empty
        /// when the export already is this colour.</summary>
        public IReadOnlyDictionary<string, string> MaterialTints { get; }
    }

    /// <summary>
    /// #932: a comfort item's approved Blender model: its ground footprint,
    /// the height a dog rests at on it, and its colours. Its pivot is on the
    /// ground at the centre of its footprint, with the long side along X, and
    /// every rest point is over that pivot.
    /// </summary>
    public sealed class ComfortItemModel
    {
        public ComfortItemModel(string itemName, float footprintX, float footprintZ, float restHeight,
            IReadOnlyList<ComfortItemColour> colours)
        {
            ItemName = itemName;
            FootprintX = footprintX;
            FootprintZ = footprintZ;
            RestHeight = restHeight;
            Colours = colours;
        }

        /// <summary>The <see cref="Economy.ItemCatalog"/> name.</summary>
        public string ItemName { get; }

        /// <summary>Footprint along X (the long side), in metres.</summary>
        public float FootprintX { get; }

        /// <summary>Footprint along Z, in metres.</summary>
        public float FootprintZ { get; }

        /// <summary>Half the footprint's diagonal: the radius that clears the
        /// item whichever way it faces.</summary>
        public float FootprintRadius =>
            (float)Math.Sqrt(FootprintX * FootprintX + FootprintZ * FootprintZ) / 2f;

        /// <summary>How far above the item's ground a resting dog lies.</summary>
        public float RestHeight { get; }

        /// <summary>The item's colours, in the art kit's order.</summary>
        public IReadOnlyList<ComfortItemColour> Colours { get; }

        /// <summary>The colour with this id, or null.</summary>
        public ComfortItemColour Colour(string id) => Colours.FirstOrDefault(c => c.Id == id);
    }

    /// <summary>
    /// #932: the comfort item to model lookup, keyed by
    /// <see cref="Economy.ItemCatalog"/> name: the bed (#411), the cushion
    /// (#412) and the blanket (#413). Footprints, rest heights and colours
    /// are checked against the committed exports and the art kit's colour
    /// lists by a Core test. A delivered item picks its colour at random once
    /// (<see cref="PickColourId"/>) and keeps it in the save; a save without
    /// one gets a colour from its house id (<see cref="ResolveColourId"/>).
    /// </summary>
    public static class ComfortItemModels
    {
        public const string BedItemName = "bed";
        public const string CushionItemName = "cushion";
        public const string BlanketItemName = "blanket";

        private const string ItemsRoot = "Assets/Art/Items/";
        private const string ResourcesFolder = "/Resources/";

        // Footprints (#411, #412, #413), long side along X.
        public const float BedFootprintX = 1.60f;
        public const float BedFootprintZ = 1.15f;
        public const float CushionFootprintX = 1.60f;
        public const float CushionFootprintZ = 1.15f;
        public const float BlanketFootprintX = 2.12f;
        public const float BlanketFootprintZ = 1.40f;

        // Rest heights above the ground: the bed's ATTACH_REST point, the
        // cushion's top, and the blanket's highest fold.
        public const float BedRestHeight = 0.18f;
        public const float CushionRestHeight = 0.3197f;
        public const float BlanketRestHeight = 0.036f;

        /// <summary>The node the bed's export carries at the point a dog lies.</summary>
        public const string BedRestPointName = "ATTACH_REST";

        private const string BedResource = "exports/dog_bed";
        private const string BedFile = ".gltf";
        private const string CushionResource = "exports/item_cushion";
        private const string CushionFile = ".gltf";
        private const string BlanketResourcePrefix = "exports/blanket_";
        private const string BlanketFile = ".glb";

        private const string BedCoverMaterial = "DH_Item_Bed_Cover";
        private const string BedBaseMaterial = "DH_Item_Bed_Base";
        private const string CushionFabricMaterial = "DH_Item_cushion_fabric";

        // The bed's palette (bed_colours.json): name, cover, base. The cushion
        // takes the same colours, its fabric in the cover colour.
        private static readonly string[,] BedPalette =
        {
            { "Heather Plum", "#6E5B82", "#4D405B" },
            { "Denim Blue", "#4A7AAD", "#345579" },
            { "Dove Grey", "#A9ADB2", "#76797D" },
            { "Charcoal", "#3F4248", "#2C2E32" },
            { "Rust", "#B5603A", "#7F4329" },
            { "Cranberry", "#8E2F45", "#632130" },
            { "Mustard", "#C9A03E", "#8D702B" },
            { "Dusty Rose", "#C48A8F", "#896164" },
            { "Teal", "#2F7A7E", "#215558" },
            { "Cocoa", "#6B4A35", "#4B3425" },
        };

        private const int PaletteName = 0;
        private const int PaletteCover = 1;
        private const int PaletteBase = 2;

        // The blanket's colourways (blanket_stats.json): export key, label.
        private static readonly string[,] BlanketColourways =
        {
            { "navy", "Navy & blue" },
            { "red", "Red & green tartan" },
            { "green", "Green & cream" },
            { "purple", "Grey & purple" },
        };

        private const int ColourwayKey = 0;
        private const int ColourwayLabel = 1;

        private static readonly IReadOnlyDictionary<string, string> NoTints = new Dictionary<string, string>();

        private static readonly ComfortItemModel[] Models =
        {
            new ComfortItemModel(BedItemName, BedFootprintX, BedFootprintZ, BedRestHeight, BedColours()),
            new ComfortItemModel(CushionItemName, CushionFootprintX, CushionFootprintZ, CushionRestHeight,
                CushionColours()),
            new ComfortItemModel(BlanketItemName, BlanketFootprintX, BlanketFootprintZ, BlanketRestHeight,
                BlanketColours()),
        };

        /// <summary>Every comfort item's model.</summary>
        public static IReadOnlyList<ComfortItemModel> All => Models;

        /// <summary>The largest footprint radius of any comfort item: the
        /// clearance to keep round a decoration whose item has no model.</summary>
        public static float LargestFootprintRadius => Models.Max(m => m.FootprintRadius);

        public static bool TryGet(string itemName, out ComfortItemModel model)
        {
            model = Models.FirstOrDefault(m => m.ItemName == itemName);
            return model != null;
        }

        /// <summary>How far above its ground a dog rests on this item; zero
        /// for an item with no model.</summary>
        public static float RestHeightFor(string itemName) =>
            TryGet(itemName, out var model) ? model.RestHeight : 0f;

        /// <summary>One of the item's colours, drawn from <paramref name="rng"/>
        /// (the delivery's pick); null for an item with no model.</summary>
        public static string PickColourId(string itemName, Random rng)
        {
            if (!TryGet(itemName, out var model))
            {
                return null;
            }

            return model.Colours[rng.Next(model.Colours.Count)].Id;
        }

        /// <summary>The colour a saved item shows: its saved id when the item
        /// knows it; otherwise (an older save, or an id since removed) one
        /// derived from the house id, the same on every load. Null for an item
        /// with no model.</summary>
        public static string ResolveColourId(string itemName, string savedId, int houseId)
        {
            if (!TryGet(itemName, out var model))
            {
                return null;
            }

            if (model.Colour(savedId) != null)
            {
                return savedId;
            }

            var count = model.Colours.Count;
            return model.Colours[(houseId % count + count) % count].Id;
        }

        /// <summary>A colour name as a save id: lower case, each run of other
        /// characters one hyphen ("Red &amp; green tartan" is
        /// "red-green-tartan").</summary>
        public static string SlugOf(string name)
        {
            var slug = new StringBuilder();
            var pendingHyphen = false;
            foreach (var c in name.ToLowerInvariant())
            {
                if (c >= 'a' && c <= 'z')
                {
                    if (pendingHyphen && slug.Length > 0)
                    {
                        slug.Append('-');
                    }

                    slug.Append(c);
                    pendingHyphen = false;
                }
                else
                {
                    pendingHyphen = true;
                }
            }

            return slug.ToString();
        }

        private static string AssetPath(string itemName, string resource, string file) =>
            ItemsRoot + itemName + ResourcesFolder + resource + file;

        private static IReadOnlyList<ComfortItemColour> BedColours()
        {
            var colours = new List<ComfortItemColour>();
            for (var i = 0; i < BedPalette.GetLength(0); i++)
            {
                colours.Add(new ComfortItemColour(BedPalette[i, PaletteName], BedResource,
                    AssetPath(BedItemName, BedResource, BedFile),
                    new Dictionary<string, string>
                    {
                        { BedCoverMaterial, BedPalette[i, PaletteCover] },
                        { BedBaseMaterial, BedPalette[i, PaletteBase] },
                    }));
            }

            return colours;
        }

        private static IReadOnlyList<ComfortItemColour> CushionColours()
        {
            var colours = new List<ComfortItemColour>();
            for (var i = 0; i < BedPalette.GetLength(0); i++)
            {
                colours.Add(new ComfortItemColour(BedPalette[i, PaletteName], CushionResource,
                    AssetPath(CushionItemName, CushionResource, CushionFile),
                    new Dictionary<string, string> { { CushionFabricMaterial, BedPalette[i, PaletteCover] } }));
            }

            return colours;
        }

        private static IReadOnlyList<ComfortItemColour> BlanketColours()
        {
            var colours = new List<ComfortItemColour>();
            for (var i = 0; i < BlanketColourways.GetLength(0); i++)
            {
                var resource = BlanketResourcePrefix + BlanketColourways[i, ColourwayKey];
                colours.Add(new ComfortItemColour(BlanketColourways[i, ColourwayLabel], resource,
                    AssetPath(BlanketItemName, resource, BlanketFile), NoTints));
            }

            return colours;
        }
    }
}
