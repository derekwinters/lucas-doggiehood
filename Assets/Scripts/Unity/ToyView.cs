using Doggiehood.Core.Art;
using Doggiehood.Core.World;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #929: a delivered toy, ball or chew bone standing in its kind's toy slot
    /// in the dog's back yard, at the spot and yaw Core gave it
    /// (<see cref="ToyPlacement.ToysFor"/>). It draws the approved model in the
    /// design or colour of the dog that asked for it
    /// (<see cref="PlayItemModels.DeliveredModelFor"/>), at scale 1 on the lawn;
    /// a model that cannot load shows a small graybox sphere instead.
    ///
    /// <para>No collider, so it never swallows a tap meant for what is under
    /// it (the #703 delivered-package lesson). Dogs that play with it know
    /// where it is from Core, not from physics.</para>
    /// </summary>
    public sealed class ToyView : MonoBehaviour
    {
        /// <summary>World-object name prefix: "Toy - house - item".</summary>
        public const string NamePrefix = "Toy - ";

        /// <summary>Child name of the instantiated model.</summary>
        public const string ModelName = "Model";

        /// <summary>Child name of the graybox sphere a missing model falls back to.</summary>
        public const string FallbackName = "Fallback";

        private const string NameSeparator = " - ";

        /// <summary>The graybox sphere's diameter: about a ball's size.</summary>
        private const float FallbackDiameter = 0.25f;

        /// <summary>The lawn the toy rests on (the same ground as a decoration).</summary>
        private const float GroundHeight = DecorationView.GroundHeight;

        /// <summary>Test seam mirroring <see cref="PoolView.ForcePrimitiveFallback"/>:
        /// forces the graybox sphere, the branch a null <c>Resources.Load</c>
        /// takes. Left <c>false</c> in normal play.</summary>
        public static bool ForcePrimitiveFallback { get; set; }

        public int HouseId { get; private set; }
        public string ItemName { get; private set; }
        public string OwnerDogName { get; private set; }

        public static ToyView Spawn(DeliveredToy toy, Transform parent)
        {
            var go = new GameObject(NamePrefix + toy.HouseId + NameSeparator + toy.ItemName);
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(toy.Position.X, GroundHeight, toy.Position.Z);
            go.transform.rotation = Quaternion.Euler(0f, toy.YawDegrees, 0f);

            var variant = PlayItemModels.DeliveredModelFor(toy.ItemName, toy.OwnerDogName);
            var prefab = ForcePrimitiveFallback || variant == null
                ? null
                : Resources.Load<GameObject>(variant.ResourcePath);
            if (prefab != null)
            {
                var model = Instantiate(prefab, go.transform);
                model.name = ModelName;
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;

                // #975: as its Core family gives it: a toy or ball LOD0 → LOD1 → hidden, the
                // chew bone LOD0 → hidden.
                var family = ModelLod.ForItem(variant.ItemName);
                LodGroups.Wire(go, model, family,
                    level => ModelLod.LevelResourcePath(family, variant.ResourcePath, level), nestUnderLod0: false);
            }
            else
            {
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = FallbackName;
                sphere.transform.SetParent(go.transform, worldPositionStays: false);
                sphere.transform.localScale = Vector3.one * FallbackDiameter;
                sphere.transform.localPosition = new Vector3(0f, FallbackDiameter / 2f, 0f);
            }

            RemoveColliders(go);

            var view = go.AddComponent<ToyView>();
            view.HouseId = toy.HouseId;
            view.ItemName = toy.ItemName;
            view.OwnerDogName = toy.OwnerDogName;
            return view;
        }

        /// <summary>The toy is decoration, never a tap target or an obstacle.</summary>
        private static void RemoveColliders(GameObject go)
        {
            foreach (var collider in go.GetComponentsInChildren<Collider>())
            {
                DestroyImmediate(collider);
            }
        }
    }
}
