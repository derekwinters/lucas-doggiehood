using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Showcase;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using Doggiehood.Unity.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #868, STORE-SHOT-016: staging a store shot builds a frozen scene. The
    /// simulation stays paused (no director that ticks the game exists, and no
    /// dog runs its own update), the shot's overlay is the one open, each
    /// featured dog holds its pose, and staging the same shot twice gives the
    /// same scene.
    /// </summary>
    public class StoreShotStagerTests
    {
        /// <summary>Positions agree to a hundredth of a millimetre.</summary>
        private const float PositionTolerance = 1e-5f;

        private GameState showcase;
        private readonly List<StagedStoreShot> staged = new List<StagedStoreShot>();

        [SetUp]
        public void BuildShowcase()
        {
            showcase = ShowcaseSave.Build(FrontierEditModeWorld.LoadTargetMap());
        }

        [TearDown]
        public void Teardown()
        {
            foreach (var shot in staged)
            {
                shot.Dispose();
            }

            staged.Clear();
        }

        private StagedStoreShot Stage(string id)
        {
            // A fresh showcase per staging: staging must not depend on anything
            // a previous staging left behind.
            var state = ShowcaseSave.Build(FrontierEditModeWorld.LoadTargetMap());
            var definition = ShowcaseShots.For(state).Single(s => s.Id == id);
            var shot = StoreShotStager.Stage(definition, state);
            staged.Add(shot);
            return shot;
        }

        private static IEnumerable<string> Ids() => new[]
        {
            ShowcaseShots.Neighborhood, ShowcaseShots.Conversation, ShowcaseShots.Delivery,
            ShowcaseShots.Patio, ShowcaseShots.Welcome, ShowcaseShots.Unlock,
        };

        [TestCaseSource(nameof(Ids))]
        public void Staging_LeavesTheSimulationPaused(string id)
        {
            var shot = Stage(id);

            Assert.That(Object.FindObjectsByType<QuestDirector>(FindObjectsSortMode.None), Is.Empty, id);
            Assert.That(Object.FindObjectsByType<AutoSaveDirector>(FindObjectsSortMode.None), Is.Empty, id);
            Assert.That(Object.FindObjectsByType<ExpansionUnlockDirector>(FindObjectsSortMode.None), Is.Empty, id);
            Assert.That(Object.FindObjectsByType<WelcomePopupDirector>(FindObjectsSortMode.None), Is.Empty, id);
            Assert.That(Object.FindObjectsByType<OnboardingOverlay>(FindObjectsSortMode.None), Is.Empty, id);

            var dogs = shot.WorldRoot.GetComponentsInChildren<DogView>(true);
            Assert.That(dogs, Is.Not.Empty, id);
            Assert.That(dogs.All(d => !d.enabled), Is.True, $"{id}: no dog runs its own update");
            var trucks = shot.WorldRoot.GetComponentsInChildren<DeliveryTruckView>(true);
            Assert.That(trucks.All(t => !t.enabled), Is.True, $"{id}: no truck drives on");
            Assert.That(shot.Toast == null || !shot.Toast.enabled, Is.True, $"{id}: the toast never times out");
            Assert.That(shot.Hud.Clock(), Is.EqualTo(ShowcaseSave.FixedUtc), $"{id}: the HUD reads the fixed time");
        }

        [Test]
        public void EachShot_OpensOnlyItsOwnOverlay()
        {
            foreach (var id in Ids())
            {
                var shot = Stage(id);
                var overlay = ShowcaseShots.For(showcase).Single(s => s.Id == id).Overlay;

                Assert.That(shot.Conversation.IsOpen, Is.EqualTo(overlay == ShowcaseShotOverlay.Conversation), id);
                Assert.That(shot.Toast != null && shot.Toast.IsShowing,
                    Is.EqualTo(overlay == ShowcaseShotOverlay.QuestCompleteToast), id);
                Assert.That(shot.Welcome.IsOpen, Is.EqualTo(overlay == ShowcaseShotOverlay.WelcomePopup), id);
                Assert.That(shot.Dialog.IsOpen, Is.EqualTo(overlay == ShowcaseShotOverlay.UnlockDialog), id);
                shot.Dispose();
                staged.Remove(shot);
            }
        }

        [Test]
        public void TheDeliveryShot_StopsTheTruckAtTheDoor_WithThePackageDown()
        {
            var shot = Stage(ShowcaseShots.Delivery);
            var truck = shot.WorldRoot.GetComponentInChildren<DeliveryTruckView>(true);

            Assert.That(truck, Is.Not.Null);
            Assert.That(truck.IsDroppingOff, Is.True, "stopped for the drop-off");
            Assert.That(truck.DroppedPackage, Is.Not.Null, "the package was dropped");
            Assert.That(truck.DroppedPackage.HasLanded, Is.True, "the package is down at the door");
            Assert.That(truck.DroppedPackage.enabled, Is.False, "the package stays where it landed");
        }

        /// <summary>Lock markers face the shot's own camera yaw, never the
        /// default yaw or a previous shot's (they are built after the camera
        /// is placed).</summary>
        [TestCaseSource(nameof(Ids))]
        public void EveryLockMarker_FacesTheShotsCamera(string id)
        {
            var shot = Stage(id);
            var facing = Doggiehood.Core.Cameras.CameraFacing.Resolve(shot.Definition.Camera.YawDegrees);
            var locks = shot.WorldRoot.GetComponentsInChildren<ExpansionIndicatorView>(true);

            Assert.That(locks, Is.Not.Empty, id);
            foreach (var marker in locks)
            {
                Assert.That(Mathf.DeltaAngle(marker.transform.rotation.eulerAngles.y, facing.YawDegrees),
                    Is.EqualTo(0f).Within(PositionTolerance * 10f), id);
            }
        }

        [Test]
        public void ThePatioShot_DrawsTheDeliveredBed()
        {
            var shot = Stage(ShowcaseShots.Patio);
            var views = shot.WorldRoot.GetComponentsInChildren<DecorationView>(true);

            Assert.That(views.Select(v => v.Decoration), Is.EquivalentTo(shot.State.Decorations),
                "every delivered decoration is drawn, as the game draws it on load");
        }

        [TestCaseSource(nameof(Ids))]
        public void EachFeaturedDog_HoldsItsPose(string id)
        {
            var shot = Stage(id);
            foreach (var pose in shot.Definition.FeaturedDogs)
            {
                var view = shot.WorldRoot.GetComponentsInChildren<DogView>(true).Single(v => v.Dog.Name == pose.DogName);
                var p = view.transform.position;
                Assert.That(p.x, Is.EqualTo(pose.Position.X).Within(PositionTolerance), pose.DogName);
                Assert.That(p.y, Is.EqualTo(pose.Height).Within(PositionTolerance), pose.DogName);
                Assert.That(p.z, Is.EqualTo(pose.Position.Z).Within(PositionTolerance), pose.DogName);
                if (view.CurrentAnimationClip.HasValue)
                {
                    Assert.That(view.CurrentAnimationClip, Is.EqualTo(pose.Clip), pose.DogName);
                    Assert.That(view.CurrentAnimationTime, Is.EqualTo(pose.ClipSeconds).Within(PositionTolerance), pose.DogName);
                }
            }
        }

        [TestCaseSource(nameof(Ids))]
        public void StagingTheSameShotTwice_GivesIdenticalSceneState(string id)
        {
            var first = Snapshot(Stage(id));
            Teardown();
            var second = Snapshot(Stage(id));

            Assert.That(second, Is.EqualTo(first));
        }

        /// <summary>Every staged object's path, position, rotation and scale,
        /// every dog's clip and clip time, and the camera.</summary>
        private static List<string> Snapshot(StagedStoreShot shot)
        {
            var lines = new List<string>();
            foreach (var root in shot.Roots)
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    lines.Add($"{Path(t)} {t.position:F5} {t.rotation.eulerAngles:F4} {t.lossyScale:F5} {t.gameObject.activeInHierarchy}");
                }
            }

            foreach (var dog in shot.WorldRoot.GetComponentsInChildren<DogView>(true))
            {
                lines.Add($"{dog.Dog.Name} {dog.CurrentAnimationClipName} {dog.CurrentAnimationTime:F6}");
            }

            var camera = shot.Camera;
            lines.Add($"camera {camera.transform.position:F5} {camera.transform.rotation.eulerAngles:F4} {camera.orthographicSize:F5}");
            return lines;
        }

        private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
    }
}
