using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Cameras;
using Doggiehood.Core.Decorations;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>#932: a delivered bed, cushion or blanket renders its approved
    /// Blender model (#411, #412, #413) in its delivered colour, at its placed
    /// position, with the graybox slab kept only as the fallback.</summary>
    public class DecorationViewTests
    {
        private const float PositionTolerance = 0.001f;
        private static readonly GridPoint Spot = new GridPoint(9.5f, -6.25f);
        private const int HouseId = 2;

        private GameObject root;

        [SetUp]
        public void MakeRoot()
        {
            DecorationView.ForcePrimitiveFallback = false;
            root = new GameObject("decoration-test-root");
        }

        [TearDown]
        public void Cleanup()
        {
            DecorationView.ForcePrimitiveFallback = false;
            Object.DestroyImmediate(root);
        }

        private static Color BaseColour(Material material)
        {
            var property = HouseSchemePainter.ColourProperties.First(material.HasProperty);
            return material.GetColor(property);
        }

        [Test]
        public void EveryComfortItemColour_ResolvesItsModelFromResources()
        {
            foreach (var model in ComfortItemModels.All)
            {
                foreach (var colour in model.Colours)
                {
                    Assert.That(Resources.Load<GameObject>(colour.ResourcePath), Is.Not.Null,
                        model.ItemName + " " + colour.Name + " loads from " + colour.ResourcePath);
                }
            }
        }

        [Test]
        public void EachDeliveredDecoration_RendersItsModel_AtItsPlacedPosition()
        {
            foreach (var model in ComfortItemModels.All)
            {
                var colour = model.Colours.Last();
                var view = DecorationView.Spawn(new Decoration(model.ItemName, HouseId, Spot, colour.Id), root.transform);

                Assert.That(view.transform.position.x, Is.EqualTo(Spot.X).Within(PositionTolerance), model.ItemName);
                Assert.That(view.transform.position.y, Is.EqualTo(DecorationView.GroundHeight), model.ItemName);
                Assert.That(view.transform.position.z, Is.EqualTo(Spot.Z).Within(PositionTolerance), model.ItemName);

                var shown = view.transform.Find(DecorationView.ModelChildName);
                Assert.That(shown, Is.Not.Null, model.ItemName + " carries its model");
                Assert.That(view.transform.Find(DecorationView.SlabChildName), Is.Null, "no slab when the model loads");
                Assert.That(shown.localPosition, Is.EqualTo(Vector3.zero), "the model's pivot is the item's position");
                Assert.That(shown.GetComponentsInChildren<Renderer>(), Is.Not.Empty);
                Assert.That(view.ColourId, Is.EqualTo(colour.Id));

                // The model sits within its footprint, on the ground.
                var bounds = shown.GetComponentsInChildren<Renderer>().Select(r => r.bounds)
                    .Aggregate((a, b) => { a.Encapsulate(b); return a; });
                Assert.That(bounds.size.x, Is.EqualTo(model.FootprintX).Within(0.02f), model.ItemName);
                Assert.That(bounds.size.z, Is.EqualTo(model.FootprintZ).Within(0.02f), model.ItemName);
                Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(DecorationView.GroundHeight - PositionTolerance));
                Assert.That(bounds.center.x, Is.EqualTo(Spot.X).Within(0.02f));
                Assert.That(bounds.center.z, Is.EqualTo(Spot.Z).Within(0.02f));
            }
        }

        [Test]
        public void ABedOrCushion_IsTintedInItsDeliveredColour_OnlyOnItsColourMaterials()
        {
            foreach (var itemName in new[] { ComfortItemModels.BedItemName, ComfortItemModels.CushionItemName })
            {
                ComfortItemModels.TryGet(itemName, out var model);
                var colour = model.Colour("teal");
                var view = DecorationView.Spawn(new Decoration(itemName, HouseId, Spot, colour.Id), root.transform);

                var tinted = 0;
                foreach (var material in view.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials))
                {
                    if (colour.MaterialTints.TryGetValue(material.name, out var hex))
                    {
                        Assert.That(BaseColour(material), Is.EqualTo(CoreColors.FromHex(hex)), material.name);
                        tinted++;
                    }
                }

                Assert.That(tinted, Is.EqualTo(colour.MaterialTints.Count), itemName + ": every colour material is tinted");
            }
        }

        [Test]
        public void ADecorationSavedWithoutAColour_ShowsTheColourDerivedFromItsHouse()
        {
            var view = DecorationView.Spawn(new Decoration("blanket", HouseId, Spot), root.transform);

            Assert.That(view.ColourId, Is.EqualTo(ComfortItemModels.ResolveColourId("blanket", null, HouseId)));
        }

        [Test]
        public void WhenTheModelCannotLoad_TheSlabIsTheFallback()
        {
            DecorationView.ForcePrimitiveFallback = true;

            var view = DecorationView.Spawn(new Decoration("bed", HouseId, Spot, "teal"), root.transform);

            Assert.That(view.transform.Find(DecorationView.SlabChildName), Is.Not.Null);
            Assert.That(view.transform.Find(DecorationView.ModelChildName), Is.Null);
            Assert.That(view.transform.position.x, Is.EqualTo(Spot.X).Within(PositionTolerance));
            Assert.That(view.transform.position.z, Is.EqualTo(Spot.Z).Within(PositionTolerance));
        }
    }

    /// <summary>#932: a dog that walks over to its comfort item lies on the
    /// model's rest spot: on the bed's cushion, on the cushion's top, on the
    /// blanket. Never floating above it or sunk into it.</summary>
    public class DecorationRestSpotTests
    {
        private const float RestTolerance = 0.01f;
        private const float TickSeconds = 0.05f;
        private const int MaxTicks = 5000;

        private GameObject worldRoot;
        private GameState state;

        [SetUp]
        public void BuildWorldWithDogsAndDirector()
        {
            TapRouter.IsModalOpen = TapRouter.DefaultIsModalOpen;
            ModalInputGate.Shared.Clear();
            RoadCrossingGate.Shared.Clear();
            DecorationView.ForcePrimitiveFallback = false;

            state = GameState.CreateNew();
            worldRoot = WorldBuilder.Build(state);
            DogSpawner.SpawnDogs(state, worldRoot.transform);

            var host = new GameObject("quest-director-host");
            host.transform.SetParent(worldRoot.transform);
            host.AddComponent<QuestDirector>().Init(state, worldRoot.transform);
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var presenter in Object.FindObjectsByType<ConversationPresenter>(FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(presenter.gameObject);
            }

            Object.DestroyImmediate(worldRoot);
        }

        private static Bounds ModelBounds(DecorationView decoration)
        {
            return decoration.transform.Find(DecorationView.ModelChildName).GetComponentsInChildren<Renderer>()
                .Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        }

        [TestCase("bed")]
        [TestCase("cushion")]
        [TestCase("blanket")]
        public void ARestingDog_LiesOnTheModelsRestSpot_NotFloatingOrSunk(string itemName)
        {
            var dog = state.Dogs.First(d => d.HouseId == 3);
            var yard = YardPlacement.PositionFor(dog.HouseId, 0);
            var decoration = new Decoration(itemName, dog.HouseId, yard, ComfortItemModels.PickColourId(itemName, new System.Random(1)));
            state.AddDecoration(decoration);
            var decorationView = DecorationView.Spawn(decoration, worldRoot.transform);

            var view = worldRoot.GetComponentsInChildren<DogView>().Single(v => v.Dog.Name == dog.Name);
            var start = new Vector3(NeighborhoodLayout.Intersection.X, 0f, NeighborhoodLayout.Intersection.Z);
            view.transform.position = start;
            view.BeginRestApproach(RestApproach.Begin(new GridPoint(start.x, start.z), decoration,
                NeighborhoodLayout.WalkNetwork));

            for (var step = 0; step < MaxTicks && view.Dog.State != DogState.Rest; step++)
            {
                view.TickRestApproach(TickSeconds);
            }

            Assert.That(view.Dog.State, Is.EqualTo(DogState.Rest));
            Assert.That(Vector3.Distance(view.transform.position, decorationView.RestSpot), Is.LessThan(RestTolerance),
                "the dog lies on the rest spot");
            Assert.That(decorationView.RestSpot.y,
                Is.EqualTo(DecorationView.GroundHeight + ComfortItemModels.RestHeightFor(itemName)).Within(RestTolerance));

            if (itemName == ComfortItemModels.BedItemName)
            {
                // The bed's export carries the point a dog lies at.
                var attach = decorationView.GetComponentsInChildren<Transform>()
                    .Single(t => t.name == ComfortItemModels.BedRestPointName);
                Assert.That(Vector3.Distance(view.transform.position, attach.position), Is.LessThan(RestTolerance),
                    "on the bed's ATTACH_REST point, on the cushion inside the bolster");
            }
            else
            {
                // The cushion and blanket are lain on top: the dog is level
                // with the model's top surface.
                Assert.That(view.transform.position.y, Is.EqualTo(ModelBounds(decorationView).max.y).Within(RestTolerance),
                    "on top of the " + itemName);
            }
        }
    }
}
