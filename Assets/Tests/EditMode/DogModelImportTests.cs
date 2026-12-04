using System;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Dogs;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// Load and playback checks for the Blender dog breeds (#922), data-driven
    /// from the Core <see cref="DogModelCatalog"/>: every breed's coats, its
    /// LOD and its motion clips load through glTFast, the clips actually move
    /// the model's bones (their curve paths bind to the coat and LOD models),
    /// each model faces +Z, and <see cref="DogModelRig"/> renders it at the
    /// breed's game scale. Needs the Unity Editor, so CI runs it.
    /// </summary>
    public class DogModelImportTests
    {
        private const string PreviewClipPrefix = "__preview__";
        private const string FurMaterialPrefix = "DH_Dog_Fur_";
        private const string MovingBoneName = "back_foot_L";
        private const float BoneMovedDegrees = 1f;
        private const float WalkSampleSeconds = 0.25f;
        private const float ScaleTolerance = 1e-4f;

        private static Breed[] AllBreeds => (Breed[])Enum.GetValues(typeof(Breed));
        private static DogClip[] AllClips => (DogClip[])Enum.GetValues(typeof(DogClip));

        private GameObject host;

        [SetUp]
        public void CreateHost()
        {
            host = new GameObject("dog-model-host");
        }

        [TearDown]
        public void DestroyHost()
        {
            Object.DestroyImmediate(host);
        }

        [Test]
        public void EveryBreedsCoatsAndLod_LoadAsSkinnedModels()
        {
            foreach (var breed in AllBreeds)
            {
                foreach (var coat in DogModelCatalog.Coats(breed))
                {
                    var path = DogModelCatalog.ModelResourcePath(breed, coat);
                    var prefab = Resources.Load<GameObject>(path);
                    Assert.That(prefab, Is.Not.Null, path + " does not load");
                    Assert.That(prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true), Is.Not.Empty, path);
                    var furNames = prefab.GetComponentsInChildren<Renderer>(true)
                        .SelectMany(r => r.sharedMaterials).Where(m => m != null)
                        .Select(m => m.name).Where(n => n.StartsWith(FurMaterialPrefix)).ToList();
                    Assert.That(furNames, Is.Not.Empty, path + " has no fur material");
                }

                foreach (var level in new[] { 1, 2 })
                {
                    // #975: LOD2 (#971) loads beside LOD1, skinned like it.
                    var lod = DogModelCatalog.LevelResourcePath(breed, CoatColor.Default, level);
                    var prefab = Resources.Load<GameObject>(lod);
                    Assert.That(prefab, Is.Not.Null, lod + " does not load");
                    Assert.That(prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true), Is.Not.Empty, lod);
                }
            }
        }

        [Test]
        public void EveryBreedsMotionFile_ImportsEveryClipAsAGenericClip()
        {
            foreach (var breed in AllBreeds)
            {
                var path = DogModelCatalog.AnimationResourcePath(breed);
                var clips = Resources.LoadAll<AnimationClip>(path)
                    .Where(c => c != null && !c.name.StartsWith(PreviewClipPrefix)).ToList();
                foreach (var clip in AllClips)
                {
                    var found = clips.FirstOrDefault(c => c.name == DogClips.Name(clip));
                    Assert.That(found, Is.Not.Null, path + " has no " + DogClips.Name(clip));
                    Assert.That(found.legacy, Is.False, path + " " + found.name + " must be a Mecanim (generic) clip");
                    Assert.That(found.length, Is.GreaterThan(0f), path + " " + found.name);
                }
            }
        }

        [Test]
        public void TheWalkClip_MovesTheBones_OnEveryLevel()
        {
            foreach (var breed in AllBreeds)
            {
                var rig = DogModelRig.TryCreate(breed, CoatColor.Default, false, host.transform, "import-test");
                Assert.That(rig, Is.Not.Null, breed + ": rig did not build");
                // This checks the clips' curves bind to each level's bones, not culling: the
                // camera-free EditMode world has every renderer off screen, so let every level's
                // Animator write its pose here (#975 culls them off screen in the game).
                foreach (var animator in rig.Root.GetComponentsInChildren<Animator>(true))
                {
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }

                try
                {
                    Assert.That(rig.LevelCount, Is.EqualTo(3), breed + ": LOD0, LOD1 and LOD2");
                    for (var level = 0; level < rig.LevelCount; level++)
                    {
                        var lowDetail = level > 0;
                        var bone = rig.Model(level).GetComponentsInChildren<Transform>(true)
                            .First(t => t.name == MovingBoneName);

                        rig.Play(DogClip.Idle);
                        rig.Tick(0f, 1f);
                        var idle = bone.localRotation;

                        rig.Play(DogClip.Walk);
                        rig.Tick(WalkSampleSeconds, 1f);
                        Assert.That(Quaternion.Angle(idle, bone.localRotation), Is.GreaterThan(BoneMovedDegrees),
                            breed + (lowDetail ? " LOD" + level : " full") + ": Walk did not move " + MovingBoneName
                            + " (clip curve paths do not bind to the model)");
                    }
                }
                finally
                {
                    rig.Dispose();
                }
            }
        }

        [Test]
        public void EveryBreedFacesPlusZ_HeadAheadOfTheTail()
        {
            foreach (var breed in AllBreeds)
            {
                var rig = DogModelRig.TryCreate(breed, CoatColor.Default, false, host.transform, "facing-test");
                try
                {
                    var nose = rig.Model(0).GetComponentsInChildren<Transform>(true)
                        .First(t => t.name == DogModelCatalog.FileStem(breed) + "_nose");
                    Assert.That(rig.Root.transform.InverseTransformPoint(nose.position).z, Is.GreaterThan(0f),
                        breed + "'s nose must point along +Z, the way DogView turns a dog to walk");
                }
                finally
                {
                    rig.Dispose();
                }
            }
        }

        [Test]
        public void TheRigRendersAtTheBreedsGameScale_AdultAndPuppy()
        {
            foreach (var breed in AllBreeds)
            {
                foreach (var isPuppy in new[] { false, true })
                {
                    var rig = DogModelRig.TryCreate(breed, CoatColor.Default, isPuppy, host.transform, "scale-test");
                    try
                    {
                        Assert.That(rig.Root.transform.localScale.x,
                            Is.EqualTo(DogSizes.Scale(breed, isPuppy)).Within(ScaleTolerance), breed.ToString());
                    }
                    finally
                    {
                        rig.Dispose();
                    }
                }
            }
        }

        [Test]
        public void ACoatsLowDetailModels_WearThatCoatsOwnLevelTextures()
        {
            var rig = DogModelRig.TryCreate(Breed.Labrador, CoatColor.Black, false, host.transform, "coat-test");
            try
            {
                foreach (var level in new[] { 1, 2 })
                {
                    var textures = rig.Model(level).GetComponentsInChildren<Renderer>(true)
                        .SelectMany(r => r.sharedMaterials).Where(m => m != null)
                        .SelectMany(m => m.GetTexturePropertyNames().Select(m.GetTexture))
                        .Where(t => t != null).Select(t => t.name).ToList();
                    Assert.That(textures, Does.Contain(DogModelCatalog.LevelColorTextureName(Breed.Labrador, CoatColor.Black, level)),
                        "LOD" + level);
                    Assert.That(textures,
                        Does.Not.Contain(DogModelCatalog.LevelColorTextureName(Breed.Labrador, CoatColor.Default, level)),
                        "LOD" + level);
                }
            }
            finally
            {
                rig.Dispose();
            }
        }

        [Test]
        public void TheProfilePortrait_IsTheDogsOwnBreedModel()
        {
            var dog = new Dog("Portrait", Breed.Puggle, Personality.Brave, 1, false, CoatColor.Light);
            var portrait = PortraitSubjects.ForDog(dog);
            try
            {
                Assert.That(portrait.GetComponentsInChildren<SkinnedMeshRenderer>(true), Is.Not.Empty);
                Assert.That(portrait.GetComponentsInChildren<Transform>(true).Select(t => t.name),
                    Does.Contain(DogModelCatalog.ArmatureName(Breed.Puggle)));
                var furNames = portrait.GetComponentsInChildren<Renderer>()
                    .SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name).ToList();
                Assert.That(furNames, Has.Some.StartsWith(FurMaterialPrefix + "Light"));
            }
            finally
            {
                Object.DestroyImmediate(portrait);
            }
        }

        [Test]
        public void TheProfilePortrait_OfADalmatian_IsTheDalmatianModel()
        {
            // #936: the ninth breed's profile shows its own spotted model.
            var dog = new Dog("Domino", Breed.Dalmatian, Personality.Athletic, 1, false);
            var portrait = PortraitSubjects.ForDog(dog);
            try
            {
                Assert.That(portrait.GetComponentsInChildren<SkinnedMeshRenderer>(true), Is.Not.Empty);
                Assert.That(portrait.GetComponentsInChildren<Transform>(true).Select(t => t.name),
                    Does.Contain(DogModelCatalog.ArmatureName(Breed.Dalmatian)));
            }
            finally
            {
                Object.DestroyImmediate(portrait);
            }
        }

        [Test]
        public void ATransitionClip_FinishesAndHolds_WhileALoopWraps()
        {
            var rig = DogModelRig.TryCreate(Breed.Beagle, CoatColor.Default, false, host.transform, "finish-test");
            try
            {
                rig.Play(DogClip.SitDown);
                Assert.That(rig.CurrentClipFinished, Is.False);
                rig.Tick(rig.CurrentClipLength * 2f, 1f);
                Assert.That(rig.CurrentClipFinished, Is.True);
                Assert.That(rig.CurrentTime, Is.EqualTo(rig.CurrentClipLength).Within(1e-4));

                rig.Play(DogClip.Walk);
                rig.Tick(rig.CurrentClipLength * 1.5f, 1f);
                Assert.That(rig.CurrentClipFinished, Is.False);
                Assert.That(rig.CurrentTime, Is.LessThan(rig.CurrentClipLength));
            }
            finally
            {
                rig.Dispose();
            }
        }
    }
}
