using System.Collections.Generic;
using Doggiehood.Core.Art;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.World;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// A yard decoration at its Core-assigned position (#48). #932: a comfort
    /// item shows its approved Blender model (bed #411, cushion #412, blanket
    /// #413) in the colour it was delivered with. Which model and which colour
    /// are Core's (<see cref="ComfortItemModels"/>); this only loads the model,
    /// tints its colour materials, and falls back to the graybox slab when the
    /// model can't load.
    /// </summary>
    public sealed class DecorationView : MonoBehaviour
    {
        /// <summary>The height of the yard ground a decoration stands on.</summary>
        public const float GroundHeight = 0f;

        public const string ModelChildName = "Model";
        public const string SlabChildName = "Slab";

        // The graybox fallback (only drawn if the model can't load): the
        // pre-#932 1.4 x 0.35 x 1.0 m slab, resting on the ground.
        private const float SlabWidth = 1.4f;
        private const float SlabHeight = 0.35f;
        private const float SlabDepth = 1f;
        private const float SlabCentreHeight = SlabHeight / 2f;

        // One tinted copy per (imported material, hex), shared by every
        // decoration in that colour, as HouseSchemePainter does for houses.
        private static readonly Dictionary<(Material, string), Material> Tinted =
            new Dictionary<(Material, string), Material>();

        /// <summary>
        /// Test seam mirroring <see cref="PackageView.ForcePrimitiveFallback"/>:
        /// forces the graybox slab, the branch a null <c>Resources.Load</c>
        /// takes. Left <c>false</c> in normal play.
        /// </summary>
        public static bool ForcePrimitiveFallback { get; set; }

        public Decoration Decoration { get; private set; }

        /// <summary>The colour this decoration shows (Core-resolved); null for
        /// an item with no model.</summary>
        public string ColourId { get; private set; }

        /// <summary>#932: where a resting dog lies on this item: over its
        /// position, at the model's rest height.</summary>
        public Vector3 RestSpot =>
            transform.position + Vector3.up * ComfortItemModels.RestHeightFor(Decoration.ItemName);

        /// <summary>#967: a decoration drawn the way Core resolves it
        /// (<see cref="ComfortItemPose.For"/>): a comfort item at its patio spot,
        /// on the paver top, turned with its house.</summary>
        public static DecorationView Spawn(Decoration decoration, Transform parent, GameState state)
        {
            var pose = ComfortItemPose.For(state, decoration);
            var view = Spawn(decoration, parent);
            view.transform.position = new Vector3(pose.Position.X, GroundHeight + pose.Height, pose.Position.Z);
            view.transform.rotation = Quaternion.Euler(0f, pose.YawDegrees, 0f);
            return view;
        }

        public static DecorationView Spawn(Decoration decoration, Transform parent)
        {
            var go = new GameObject("Decoration - " + decoration.ItemName);
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(decoration.YardPosition.X, GroundHeight, decoration.YardPosition.Z);

            var view = go.AddComponent<DecorationView>();
            view.Decoration = decoration;
            view.ColourId = ComfortItemModels.ResolveColourId(
                decoration.ItemName, decoration.ColourId, decoration.HouseId);

            if (!view.TryAddModel())
            {
                view.AddSlab();
            }

            return view;
        }

        /// <summary>The item's model in its colour, its pivot on the ground at
        /// the item's position; false when there is none or it can't load.</summary>
        private bool TryAddModel()
        {
            if (ForcePrimitiveFallback || !ComfortItemModels.TryGet(Decoration.ItemName, out var model))
            {
                return false;
            }

            var colour = model.Colour(ColourId);
            var prefab = Resources.Load<GameObject>(colour.ResourcePath);
            if (prefab == null)
            {
                return false;
            }

            var instance = Instantiate(prefab, transform);
            instance.name = ModelChildName;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            // #975: its LOD1 (#1032) beside it, LOD0 → LOD1 → hidden as Core's family gives it,
            // tinted like LOD0. If the level can't load the item keeps LOD0 at every zoom.
            var family = ModelLod.ForItem(Decoration.ItemName);
            var levels = LodGroups.AddLevels(instance, family,
                level => ModelLod.LevelResourcePath(family, colour.ResourcePath, level), nestUnderLod0: false);
            if (levels != null)
            {
                LodGroups.Build(gameObject, family, LodGroups.RenderersOf(levels));
            }

            foreach (var level in levels ?? new List<GameObject> { instance })
            {
                Tint(level, colour.MaterialTints);
            }

            return true;
        }

        private static void Tint(GameObject model, IReadOnlyDictionary<string, string> tints)
        {
            if (tints.Count == 0)
            {
                return;
            }

            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                var changed = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || !tints.TryGetValue(materials[i].name, out var hex))
                    {
                        continue;
                    }

                    materials[i] = TintedCopy(materials[i], hex);
                    changed = true;
                }

                if (changed)
                {
                    renderer.sharedMaterials = materials;
                }
            }
        }

        private static Material TintedCopy(Material original, string hex)
        {
            if (Tinted.TryGetValue((original, hex), out var copy) && copy != null)
            {
                return copy;
            }

            copy = new Material(original) { name = original.name };
            var colour = CoreColors.FromHex(hex);
            foreach (var property in HouseSchemePainter.ColourProperties)
            {
                if (copy.HasProperty(property))
                {
                    copy.SetColor(property, colour);
                }
            }

            Tinted[(original, hex)] = copy;
            return copy;
        }

        /// <summary>The graybox slab, tinted by item name as before #932.</summary>
        private void AddSlab()
        {
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = SlabChildName;
            slab.transform.SetParent(transform, false);
            slab.transform.localScale = new Vector3(SlabWidth, SlabHeight, SlabDepth);
            slab.transform.localPosition = new Vector3(0f, SlabCentreHeight, 0f);

            var material = new Material(Shader.Find("Standard"));
            material.color = ColorFor(Decoration.ItemName);
            slab.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static Color ColorFor(string itemName)
        {
            switch (itemName)
            {
                case "bed": return CoreColors.FromHex("#6C4FC4");
                case "cushion": return CoreColors.FromHex("#FF6F61");
                case "blanket": return CoreColors.FromHex("#3FA7D6");
                default: return CoreColors.FromHex("#FFD23F");
            }
        }
    }
}
