using Doggiehood.Core.Art;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.World;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// Prepares the tinted model a <see cref="PortraitCamera"/> snapshots for a
    /// profile box (#464): a house's ACTUAL model (since #1111 its stored base's
    /// Blender model in its colour scheme, its framing while vacant since #609)
    /// or a dog's own breed model in its coat
    /// (#922). Resolution and tinting reuse the SAME code the world render uses —
    /// the model name comes from the Core.Art <see cref="HouseModelResolver"/>
    /// and the house tint stack from <see cref="WorldBuilder.ApplyHouseTints"/> —
    /// so a portrait can never drift from the house standing in the world. When
    /// a kit model can't load (e.g. assets not staged), it falls back to a
    /// tinted primitive, mirroring WorldBuilder's own graybox fallback.
    /// </summary>
    public static class PortraitSubjects
    {
        private const string PortraitDogName = "PortraitDog";

        public static GameObject ForHouse(House house)
        {
            // #1111: the house's stored base's Blender model, as the world draws it
            // — its framing while vacant, its finished model once occupied (#609) —
            // with its pieces (#783), mirrored when the world's house is (#981).
            var modelName = HouseModelResolver.ResolveModelName(house);
            var model = !WorldBuilder.ForcePrimitiveFallback
                ? Resources.Load<GameObject>(modelName)
                : null;

            if (model != null)
            {
                var visual = Object.Instantiate(model);
                visual.name = "PortraitHouse";
                // #981: flipped on X with its pieces, which sit in its frame below.
                visual.transform.localScale = WorldBuilder.HouseModelScaleFor(HouseModelResolver.ResolveMirrored(house));
                WorldBuilder.ApplyHouseTints(visual, house);

                // #783: its installed pieces at their attach points, in the base
                // model's own frame, as the world draws them.
                WorldBuilder.AddHousePieceModels(visual.transform, house);
                return visual;
            }

            // Graybox fallback, mirroring WorldBuilder.BuildHouse: a tinted cube
            // (vacancy grey while vacant, else the fallback wall color) — only
            // reached when the framing or finished model itself can't load.
            var fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fallback.name = "PortraitHouse";
            Paint(fallback, house.IsVacant ? Palette.VacantHouseTintHex : Palette.HouseFallbackHex);
            return fallback;
        }

        /// <summary>#922: the dog's own breed model in its saved coat, through
        /// the same <see cref="DogModelRig"/> <see cref="DogView"/> uses, posed
        /// on the first frame of its Idle clip. The portrait is a still, so the
        /// rig's PlayableGraph is released at once; the bones keep the pose.</summary>
        public static GameObject ForDog(Dog dog)
        {
            var rig = WorldBuilder.ForcePrimitiveFallback
                ? null
                : DogModelRig.TryCreate(dog.Breed, dog.Coat, dog.IsPuppy, null, "PortraitDog." + dog.Name);

            if (rig != null)
            {
                rig.Dispose();
                rig.Root.name = PortraitDogName;
                return rig.Root;
            }

            // Graybox fallback, mirroring DogView: a coat-tinted capsule.
            var fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            fallback.name = PortraitDogName;
            PaintModel(fallback, BreedCoats.ForDog(dog));
            return fallback;
        }

        private static void Paint(GameObject target, string colorHex)
        {
            var renderer = target.GetComponent<Renderer>();
            var material = new Material(Shader.Find("Standard"));
            material.color = CoreColors.FromHex(colorHex);
            renderer.sharedMaterial = material;
        }

        private static void PaintModel(GameObject root, Color color)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                var material = renderer.sharedMaterial != null
                    ? new Material(renderer.sharedMaterial)
                    : new Material(Shader.Find("Standard"));
                material.color = color;
                renderer.sharedMaterial = material;
            }
        }
    }
}
