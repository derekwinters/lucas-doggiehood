using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Doggiehood.Core.Art;
using Doggiehood.Core.Dogs;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Dogs
{
    /// <summary>#922: which of the breed's motion clips a dog plays for its
    /// state. Idle standing, Walk moving (at a playback rate that matches the
    /// dog's own speed, so each mood's gait keeps its feet planted), SitDown
    /// then SitIdle while waiting for a delivery, LieDown then LieIdle on a
    /// comfort item (#933).</summary>
    public class DogClipsTests
    {
        [TestCase(DogClip.Idle, "Idle")]
        [TestCase(DogClip.Walk, "Walk")]
        [TestCase(DogClip.Run, "Run")]
        [TestCase(DogClip.SitDown, "SitDown")]
        [TestCase(DogClip.SitIdle, "SitIdle")]
        [TestCase(DogClip.TailWag, "TailWag")]
        [TestCase(DogClip.PlayBow, "PlayBow")]
        [TestCase(DogClip.LieDown, "LieDown")]
        [TestCase(DogClip.LieIdle, "LieIdle")]
        [TestCase(DogClip.Swim, "Swim")]
        [TestCase(DogClip.Shake, "Shake")]
        public void EachClipCarriesTheKitsClipName(DogClip clip, string kitName)
        {
            Assert.That(DogClips.Name(clip), Is.EqualTo(kitName));
        }

        [TestCase(DogClip.SitDown)]
        [TestCase(DogClip.LieDown)]
        [TestCase(DogClip.PlayBow)]
        [TestCase(DogClip.Shake)]
        public void TransitionsAndThePlayBowPlayOnce(DogClip clip)
        {
            Assert.That(DogClips.Loops(clip), Is.False);
        }

        [TestCase(DogClip.Idle)]
        [TestCase(DogClip.Walk)]
        [TestCase(DogClip.Run)]
        [TestCase(DogClip.SitIdle)]
        [TestCase(DogClip.LieIdle)]
        [TestCase(DogClip.TailWag)]
        [TestCase(DogClip.Swim)]
        public void HoldsAndGaitsLoop(DogClip clip)
        {
            Assert.That(DogClips.Loops(clip), Is.True);
        }

        [Test]
        public void AWanderingDog_WalksWhileMoving_AndIdlesWhenStopped()
        {
            Assert.That(DogClips.Select(DogState.IdleWander, true, DogClip.Idle, false), Is.EqualTo(DogClip.Walk));
            Assert.That(DogClips.Select(DogState.IdleWander, false, DogClip.Walk, false), Is.EqualTo(DogClip.Idle));
        }

        [Test]
        public void AWindowDog_Idles()
        {
            Assert.That(DogClips.Select(DogState.WindowWatch, false, DogClip.Idle, false), Is.EqualTo(DogClip.Idle));
        }

        [Test]
        public void WaitingForADelivery_SitsDownThenHoldsTheSit()
        {
            var clip = DogClips.Select(DogState.Sit, false, DogClip.Walk, false);
            Assert.That(clip, Is.EqualTo(DogClip.SitDown), "arriving: sit down");

            clip = DogClips.Select(DogState.Sit, false, clip, false);
            Assert.That(clip, Is.EqualTo(DogClip.SitDown), "keeps sitting down until the clip ends");

            clip = DogClips.Select(DogState.Sit, false, clip, true);
            Assert.That(clip, Is.EqualTo(DogClip.SitIdle), "then holds the sit");

            clip = DogClips.Select(DogState.Sit, false, clip, true);
            Assert.That(clip, Is.EqualTo(DogClip.SitIdle), "and stays sitting");
        }

        [Test]
        public void RestingOnAComfortItem_LiesDownThenHoldsTheLie()
        {
            var clip = DogClips.Select(DogState.Rest, false, DogClip.Walk, false);
            Assert.That(clip, Is.EqualTo(DogClip.LieDown));

            clip = DogClips.Select(DogState.Rest, false, clip, false);
            Assert.That(clip, Is.EqualTo(DogClip.LieDown));

            clip = DogClips.Select(DogState.Rest, false, clip, true);
            Assert.That(clip, Is.EqualTo(DogClip.LieIdle));

            clip = DogClips.Select(DogState.Rest, false, clip, true);
            Assert.That(clip, Is.EqualTo(DogClip.LieIdle));
        }

        [TestCase(PoolSwimPhase.HoppingIn, DogClip.Idle)]
        [TestCase(PoolSwimPhase.Swimming, DogClip.Swim)]
        [TestCase(PoolSwimPhase.HoppingOut, DogClip.Idle)]
        [TestCase(PoolSwimPhase.Shaking, DogClip.Shake)]
        public void AtItsPool_ADogSwimsInTheWater_AndShakesOnTheLawn(PoolSwimPhase phase, DogClip clip)
        {
            // #921: the hops over the rim are a tween with no clip of their own.
            Assert.That(DogClips.ForPoolSwim(phase), Is.EqualTo(clip));
        }

        [Test]
        public void GettingUpFromASit_ReturnsToTheGait()
        {
            Assert.That(DogClips.Select(DogState.IdleWander, false, DogClip.SitIdle, false), Is.EqualTo(DogClip.Idle));
            Assert.That(DogClips.Select(DogState.IdleWander, true, DogClip.LieIdle, false), Is.EqualTo(DogClip.Walk));
        }

        [Test]
        public void WalkPlaybackRate_MatchesTheDogsSpeedToItsScaledStride()
        {
            // Labrador Walk covers 0.8 m/s at its built size.
            var labScale = DogSizes.Scale(Breed.Labrador, isPuppy: false);
            var rate = DogClips.WalkPlaybackRate(Breed.Labrador, false, 0.8f * labScale);
            Assert.That(rate, Is.EqualTo(1f).Within(1e-4f));

            Assert.That(DogClips.WalkGroundSpeed(Breed.Chihuahua), Is.EqualTo(0.5f));
        }

        private static Breed[] AllBreeds => (Breed[])Enum.GetValues(typeof(Breed));

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        [TestCaseSource(nameof(AllBreeds))]
        public void WalkGroundSpeed_MatchesTheBreedsKitClip(Breed breed)
        {
            // #936: the table mirrors each breed's Walk clip, so a new breed
            // (the Dalmatian) plays its Walk at its own stride.
            var path = Path.Combine(RepoRoot(), "art-source", "blender", "dogs", DogModelCatalog.Folder(breed),
                "motion", "exports", DogModelCatalog.FileStem(breed) + "_anim_clips.json");
            var walk = JsonDocument.Parse(File.ReadAllText(path)).RootElement
                .GetProperty("clips").GetProperty("Walk");

            Assert.That(DogClips.WalkGroundSpeed(breed),
                Is.EqualTo(walk.GetProperty("ground_speed_mps").GetSingle()).Within(1e-4f));
        }

        [Test]
        public void EachMoodsGait_PlaysTheWalkFasterForAFasterDog()
        {
            var excited = MovementProfile.ForPersonality(Personality.Excited).Speed;
            var calm = MovementProfile.Base.Speed;
            foreach (Breed breed in Enum.GetValues(typeof(Breed)))
            {
                Assert.That(DogClips.WalkPlaybackRate(breed, false, excited),
                    Is.GreaterThan(DogClips.WalkPlaybackRate(breed, false, calm)), breed.ToString());
            }
        }

        [Test]
        public void APuppyTakesFasterStepsThanItsParentAtTheSameSpeed()
        {
            Assert.That(DogClips.WalkPlaybackRate(Breed.Beagle, true, 1f),
                Is.EqualTo(DogClips.WalkPlaybackRate(Breed.Beagle, false, 1f) / DogSizes.PuppyScale).Within(1e-4f));
        }
    }
}
