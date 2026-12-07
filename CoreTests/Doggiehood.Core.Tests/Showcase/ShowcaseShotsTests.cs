using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Doggiehood.Core.Cameras;
using Doggiehood.Core.Showcase;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Showcase
{
    /// <summary>
    /// #868: the staging table for the store shots. It holds exactly the
    /// STORE-SHOT IDs docs/specs/store-listing.md lists under "The shots", each
    /// with a camera pose and its overlay, and every dog it poses lives in the
    /// showcase save.
    /// </summary>
    public class ShowcaseShotsTests
    {
        private static readonly Regex SpecShotRow = new Regex(@"^\|\s*\*\*(STORE-SHOT-\d{3})\*\*\s*\|", RegexOptions.Multiline);

        private static string[] SpecShotIds()
        {
            var spec = File.ReadAllText(Path.Combine(ShowcaseSaveTests.RepoRoot(), "docs", "specs", "store-listing.md"));
            return SpecShotRow.Matches(spec).Select(m => m.Groups[1].Value).ToArray();
        }

        private static System.Collections.Generic.IReadOnlyList<ShowcaseShotDefinition> Shots() =>
            ShowcaseShots.For(ShowcaseSave.Build(ShowcaseSaveTests.AuthoredTargetMap()));

        [Test]
        public void TheTable_HoldsExactlyTheSpecsShotIds_InListingOrder()
        {
            var specIds = SpecShotIds();
            Assert.That(specIds, Is.EqualTo(new[]
            {
                "STORE-SHOT-001", "STORE-SHOT-002", "STORE-SHOT-003",
                "STORE-SHOT-004", "STORE-SHOT-005", "STORE-SHOT-006",
            }), "sanity: the spec's shot table parses");
            Assert.That(Shots().Select(s => s.Id), Is.EqualTo(specIds));
        }

        [Test]
        public void EachShot_OpensTheOverlayItsMomentShows()
        {
            var overlays = Shots().ToDictionary(s => s.Id, s => s.Overlay);

            Assert.That(overlays["STORE-SHOT-001"], Is.EqualTo(ShowcaseShotOverlay.None));
            Assert.That(overlays["STORE-SHOT-002"], Is.EqualTo(ShowcaseShotOverlay.Conversation));
            Assert.That(overlays["STORE-SHOT-003"], Is.EqualTo(ShowcaseShotOverlay.QuestCompleteToast));
            Assert.That(overlays["STORE-SHOT-004"], Is.EqualTo(ShowcaseShotOverlay.None));
            Assert.That(overlays["STORE-SHOT-005"], Is.EqualTo(ShowcaseShotOverlay.WelcomePopup));
            Assert.That(overlays["STORE-SHOT-006"], Is.EqualTo(ShowcaseShotOverlay.UnlockDialog));
        }

        [Test]
        public void EachShot_HasACameraPose_InsideTheCamerasZoomRange()
        {
            foreach (var shot in Shots())
            {
                Assert.That(shot.Camera.Zoom, Is.GreaterThanOrEqualTo(CameraController.MinZoom), shot.Id);
            }
        }

        [Test]
        public void EveryPosedDog_LivesInTheShowcaseSave()
        {
            var state = ShowcaseSave.Build(ShowcaseSaveTests.AuthoredTargetMap());
            var names = state.Dogs.Select(d => d.Name).ToList();
            foreach (var shot in ShowcaseShots.For(state))
            {
                Assert.That(shot.FeaturedDogs, Is.Not.Empty, shot.Id);
                foreach (var pose in shot.FeaturedDogs)
                {
                    Assert.That(names, Does.Contain(pose.DogName), shot.Id);
                }
            }
        }

        [Test]
        public void ThePosedMoments_ShowTheDogsTheSpecNames()
        {
            var state = ShowcaseSave.Build(ShowcaseSaveTests.AuthoredTargetMap());
            var shots = ShowcaseShots.For(state).ToDictionary(s => s.Id);

            Assert.That(shots["STORE-SHOT-001"].FeaturedDogs.Count, Is.InRange(3, 4),
                "three or four dogs out walking");
            Assert.That(shots["STORE-SHOT-002"].FeaturedDogs.Select(p => p.DogName),
                Does.Contain(ShowcaseSave.AskingDogName));
            Assert.That(shots["STORE-SHOT-003"].FeaturedDogs.Select(p => p.DogName),
                Does.Contain(ShowcaseSave.DeliveryDogName));
            var resting = shots["STORE-SHOT-004"].FeaturedDogs.Single(p => p.DogName == ShowcaseSave.RestingDogName);
            Assert.That(resting.Clip, Is.EqualTo(Doggiehood.Core.Dogs.DogClip.LieIdle), "lying on the bed");
            Assert.That(resting.Height, Is.EqualTo(Doggiehood.Core.World.WorldDimensions.RoadSurfaceHeight
                    + Doggiehood.Core.World.HousePieces.PatioHeight
                    + Doggiehood.Core.Art.ComfortItemModels.RestHeightFor(Doggiehood.Core.Art.ComfortItemModels.BedItemName))
                .Within(1e-6f), "on the bed at the height a resting dog lies in play");
            Assert.That(shots["STORE-SHOT-005"].FeaturedDogs.Select(p => p.DogName),
                Is.EquivalentTo(ShowcaseSave.NewestHousehold(state).Select(d => d.Name)));
        }

        /// <summary>STORE-SHOT-004: the camera looks at the bed with the house
        /// behind it, and no yard tree of that house stands in front of it.</summary>
        [Test]
        public void ThePatioShot_LooksAtTheBed_WithTheHouseBehind_AndNoTreeInFront()
        {
            var state = ShowcaseSave.Build(ShowcaseSaveTests.AuthoredTargetMap());
            var shot = ShowcaseShots.For(state).Single(s => s.Id == ShowcaseShots.Patio);
            var bed = shot.FeaturedDogs.Single(p => p.DogName == ShowcaseSave.RestingDogName).Position;
            var site = Doggiehood.Core.World.HouseSite.For(state.GetHouseLot(ShowcaseSave.PatioHouseId), state);
            var yaw = shot.Camera.YawDegrees * System.Math.PI / 180d;
            var forwardX = System.Math.Sin(yaw);
            var forwardZ = System.Math.Cos(yaw);

            var houseAhead = (site.Position.X - bed.X) * forwardX + (site.Position.Z - bed.Z) * forwardZ;
            Assert.That(houseAhead, Is.GreaterThan(0d), "the house is behind the bed, not between it and the camera");

            foreach (var tree in site.Trees)
            {
                var ahead = (tree.Position.X - bed.X) * forwardX + (tree.Position.Z - bed.Z) * forwardZ;
                var across = (tree.Position.X - bed.X) * forwardZ - (tree.Position.Z - bed.Z) * forwardX;
                var inFront = ahead < 0d && -ahead < ShowcaseShots.TreeOcclusionReachMeters
                    && System.Math.Abs(across) < ShowcaseShots.TreeOcclusionHalfWidthMeters;
                Assert.That(inFront, Is.False, $"the tree at {tree.Position} hides the bed");
            }
        }

        /// <summary>STORE-SHOT-006: the gold lock sits to the side of the
        /// centred dialog, so both show.</summary>
        [Test]
        public void TheUnlockShot_PutsTheLockBesideTheDialog_NotBehindIt()
        {
            var state = ShowcaseSave.Build(ShowcaseSaveTests.AuthoredTargetMap());
            var shot = ShowcaseShots.For(state).Single(s => s.Id == ShowcaseShots.Unlock);
            var offer = ShowcaseSave.UnlockOffer(state);
            var lockAt = Doggiehood.Core.Expansion.ExpansionIndicator.ResolveAll(state)
                .Single(e => e.Coordinate.Equals(offer)).State.Position;
            var yaw = shot.Camera.YawDegrees * System.Math.PI / 180d;
            var rightX = System.Math.Cos(yaw);
            var rightZ = -System.Math.Sin(yaw);
            var halfWidth = shot.Camera.Zoom * ShowcaseShots.WidthPx / (double)ShowcaseShots.HeightPx;

            var across = ((lockAt.X - shot.Camera.Focus.X) * rightX + (lockAt.Z - shot.Camera.Focus.Z) * rightZ) / halfWidth;
            Assert.That(across, Is.EqualTo(ShowcaseShots.UnlockLockScreenOffset).Within(1e-3),
                "the lock sits at its fixed place right of centre");
            Assert.That(across, Is.LessThan(1d), "and still inside the frame");
        }

        [Test]
        public void EachRawCapture_HasItsFixedPath_AndTheStoreSize()
        {
            Assert.That(ShowcaseShots.RawPath("STORE-SHOT-003"), Is.EqualTo("store/screenshots/raw/STORE-SHOT-003.png"));
            Assert.That(ShowcaseShots.WidthPx, Is.EqualTo(2560));
            Assert.That(ShowcaseShots.HeightPx, Is.EqualTo(1440));
        }
    }
}
