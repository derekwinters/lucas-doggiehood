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

        private static float ModelBottom(DecorationView view)
        {
            return view.transform.Find(DecorationView.ModelChildName).GetComponentsInChildren<Renderer>()
                .Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; }).min.y;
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
        public void EachDecoration_InEveryColour_IsLod0ThenLod1ThenHidden()
        {
            // #975: the bed, cushion and blanket may hide (#1032): LOD0 → LOD1 → hidden below
            // 12 px, the LOD1 wearing the same colour as LOD0.
            foreach (var model in ComfortItemModels.All)
            {
                foreach (var colour in model.Colours)
                {
                    var view = DecorationView.Spawn(new Decoration(model.ItemName, HouseId, Spot, colour.Id), root.transform);
                    var what = model.ItemName + " " + colour.Id;
                    var group = view.GetComponent<LODGroup>();
                    LodAssert.MatchesCore(group, ModelLod.ForItem(model.ItemName), what);
                    var tinted = group.GetLODs()[1].renderers.SelectMany(r => r.sharedMaterials)
                        .Where(m => m != null && colour.MaterialTints.ContainsKey(m.name)).ToList();
                    if (colour.MaterialTints.Count > 0)
                    {
                        Assert.That(tinted, Is.Not.Empty, what + ": LOD1 carries the tinted materials");
                    }

                    foreach (var material in tinted)
                    {
                        var tint = CoreColors.FromHex(colour.MaterialTints[material.name]);
                        foreach (var property in HouseSchemePainter.ColourProperties.Where(material.HasProperty))
                        {
                            Assert.That(material.GetColor(property), Is.EqualTo(tint),
                                what + ": LOD1's " + material.name + " wears the colour");
                        }
                    }

                    Object.DestroyImmediate(view.gameObject);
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

                // #975: every level of detail is tinted the same, so the item never changes
                // colour when it switches level; the count is per level.
                var lods = view.GetComponent<LODGroup>().GetLODs();
                for (var level = 0; level < lods.Length; level++)
                {
                    var tinted = 0;
                    foreach (var material in lods[level].renderers.SelectMany(r => r.sharedMaterials))
                    {
                        if (colour.MaterialTints.TryGetValue(material.name, out var hex))
                        {
                            Assert.That(BaseColour(material), Is.EqualTo(CoreColors.FromHex(hex)),
                                itemName + " level " + level + ": " + material.name);
                            tinted++;
                        }
                    }

                    Assert.That(tinted, Is.EqualTo(colour.MaterialTints.Count),
                        itemName + " level " + level + ": every colour material is tinted");
                }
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

        [Test]
        public void ADeliveredComfortItem_StandsAtItsPatioSpot_OnThePaverTop_TurnedWithItsHouse()
        {
            // #967: a comfort item is drawn on its patio, on the paver surface
            // (neither floating nor sunk), its long side across the patio.
            foreach (var lot in NeighborhoodLayout.HouseLots)
            foreach (var model in ComfortItemModels.All)
            {
                var state = GameState.CreateNew();
                Assert.That(state.TryPlaceComfortItem(model.ItemName, lot.HouseId, null), Is.True);
                var decoration = state.Decorations.Single(d => d.HouseId == lot.HouseId);
                var site = HouseSite.For(state.GetHouseLot(lot.HouseId), state);
                var spot = site.ComfortSpotFor(model.ItemName);
                var at = "house " + lot.HouseId + " " + model.ItemName;

                var view = DecorationView.Spawn(decoration, root.transform, state);

                Assert.That(view.transform.position.x, Is.EqualTo(spot.X).Within(PositionTolerance), at);
                Assert.That(view.transform.position.z, Is.EqualTo(spot.Z).Within(PositionTolerance), at);
                Assert.That(view.transform.position.y,
                    Is.EqualTo(DecorationView.GroundHeight + HousePieces.PatioHeight).Within(PositionTolerance), at);
                Assert.That(Mathf.DeltaAngle(view.transform.eulerAngles.y, site.ComfortYawDegrees),
                    Is.EqualTo(0f).Within(PositionTolerance), at + ": turned with its house");

                // The same model standing on the grass sits exactly the paver
                // height lower: the pose lifts it onto the patio, no more, no less.
                var onGrass = DecorationView.Spawn(decoration, root.transform);
                Assert.That(ModelBottom(view) - ModelBottom(onGrass),
                    Is.EqualTo(HousePieces.PatioHeight).Within(PositionTolerance), at + ": standing on the pavers");

                Object.DestroyImmediate(view.gameObject);
                Object.DestroyImmediate(onGrass.gameObject);
            }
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
            // #967: the item is delivered onto the patio and the dog goes
            // through its house to lie on it, as Core's RestVisit plans.
            var dog = state.Dogs.First(d => d.HouseId == 3 && !d.IsPuppy);
            Assert.That(state.TryPlaceComfortItem(itemName, dog.HouseId,
                ComfortItemModels.PickColourId(itemName, new System.Random(1))), Is.True);
            var decoration = state.Decorations.Single(d => d.HouseId == dog.HouseId);
            var decorationView = DecorationView.Spawn(decoration, worldRoot.transform, state);

            var view = worldRoot.GetComponentsInChildren<DogView>().Single(v => v.Dog.Name == dog.Name);
            Assert.That(state.WalkNetwork.TryGetFrontWalkway(dog.HouseId, out var walkway), Is.True);
            view.transform.position = new Vector3(walkway.B.X, 0f, walkway.B.Z);
            Assert.That(view.TryBeginRestVisit(state), Is.True, "the dog sets off for its comfort item");
            Assert.That(view.IsOnRestVisit, Is.True);

            for (var step = 0; step < MaxTicks && !view.IsRestingOnComfortItem; step++)
            {
                view.TickRestVisit(TickSeconds);
            }

            Assert.That(view.Dog.State, Is.EqualTo(DogState.Rest));
            Assert.That(Vector3.Distance(view.transform.position, decorationView.RestSpot), Is.LessThan(RestTolerance),
                "the dog lies on the rest spot");
            Assert.That(decorationView.RestSpot.y,
                Is.EqualTo(DecorationView.GroundHeight + HousePieces.PatioHeight
                    + ComfortItemModels.RestHeightFor(itemName)).Within(RestTolerance),
                "on the item, on the patio's paver top");

            if (itemName == ComfortItemModels.BedItemName)
            {
                // The bed's export carries the point a dog lies at.
                // #975: LOD1 keeps the same ATTACH_REST point; the one checked is LOD0's.
                var attach = decorationView.GetComponentsInChildren<Transform>()
                    .Single(t => t.name == ComfortItemModels.BedRestPointName && !LodGroups.IsAboveLod0(t));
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
