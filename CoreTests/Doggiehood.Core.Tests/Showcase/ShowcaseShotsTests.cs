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
            Assert.That(shots["STORE-SHOT-005"].FeaturedDogs.Select(p => p.DogName),
                Is.EquivalentTo(ShowcaseSave.NewestHousehold(state).Select(d => d.Name)));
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
