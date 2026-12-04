using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #975: <see cref="LodGroups"/> builds a model's LODGroup from Core's model-family table
    /// (<see cref="ModelLod"/>): its levels' screen heights are Core's switch points, never tuned
    /// here, an always-drawn family's last level reaches 0, and a may-hide family hides only below
    /// the 12 px switch point. Built on primitives so it needs no imported art.
    /// </summary>
    public class LodGroupsTests
    {
        private const float HeightTolerance = 1e-4f;
        private const float Lod0Height = 3f;
        private const float HostScale = 2f;
        private GameObject host;

        [SetUp]
        public void CreateHost()
        {
            host = new GameObject("lod-host");
        }

        [TearDown]
        public void DestroyHost()
        {
            Object.DestroyImmediate(host);
        }

        private Renderer[] Level(PrimitiveType type, float height)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(host.transform, false);
            go.transform.localScale = new Vector3(1f, height, 1f);
            return new[] { go.GetComponent<Renderer>() };
        }

        [Test]
        public void ALevelledAlwaysDrawnFamily_GetsThreeLevelsAtCoresSwitchHeights_TheLastReachingZero()
        {
            var levels = new List<IReadOnlyList<Renderer>>
            {
                Level(PrimitiveType.Sphere, 1f), Level(PrimitiveType.Capsule, 1f), Level(PrimitiveType.Cube, 1f),
            };
            var group = LodGroups.Build(host, LodFamily.Dog, levels);

            Assert.That(group, Is.Not.Null);
            var lods = group.GetLODs();
            Assert.That(lods.Length, Is.EqualTo(3));
            Assert.That(lods[0].screenRelativeTransitionHeight, Is.EqualTo(LodSwitch.Lod1ScreenFraction));
            Assert.That(lods[1].screenRelativeTransitionHeight, Is.EqualTo(LodSwitch.Lod2ScreenFraction));
            Assert.That(lods[2].screenRelativeTransitionHeight, Is.EqualTo(0f), "a dog is never hidden");
            for (var i = 0; i < lods.Length; i++)
            {
                Assert.That(lods[i].renderers, Is.EqualTo(levels[i]), "level " + i);
            }
        }

        [Test]
        public void AMayHideFamilyWithLevels_IsLod0ThenLod1ThenHiddenBelowTheLod2Switch()
        {
            var levels = new List<IReadOnlyList<Renderer>> { Level(PrimitiveType.Sphere, 1f), Level(PrimitiveType.Cube, 1f) };
            var lods = LodGroups.Build(host, LodFamily.Ball, levels).GetLODs();

            Assert.That(lods.Select(l => l.screenRelativeTransitionHeight),
                Is.EqualTo(new[] { LodSwitch.Lod1ScreenFraction, LodSwitch.Lod2ScreenFraction }));
        }

        [Test]
        public void AnExemptMayHideModel_IsLod0ThenHiddenBelowTheLod2Switch()
        {
            var lods = LodGroups.Build(host, LodFamily.StopSign,
                new List<IReadOnlyList<Renderer>> { Level(PrimitiveType.Cube, 1f) }).GetLODs();

            Assert.That(lods.Select(l => l.screenRelativeTransitionHeight), Is.EqualTo(new[] { LodSwitch.Lod2ScreenFraction }));
        }

        [Test]
        public void AnExemptAlwaysDrawnModel_GetsNoLodGroup()
        {
            var group = LodGroups.Build(host, LodFamily.FencePiece,
                new List<IReadOnlyList<Renderer>> { Level(PrimitiveType.Cube, 1f) });

            Assert.That(group, Is.Null);
            Assert.That(host.GetComponent<LODGroup>(), Is.Null);
        }

        [Test]
        public void LevelsThatDoNotMatchTheFamily_BuildNoLodGroup_SoNothingIsEverHiddenByMistake()
        {
            // A dog missing its LOD2 keeps LOD0 at every zoom rather than ending on a hidden range.
            var group = LodGroups.Build(host, LodFamily.Dog,
                new List<IReadOnlyList<Renderer>> { Level(PrimitiveType.Sphere, 1f), Level(PrimitiveType.Cube, 1f) });

            Assert.That(group, Is.Null);
        }

        [Test]
        public void TheGroupsSize_IsLod0sWorldHeight_InTheHostsOwnUnits()
        {
            // #975 (Derek, 2026-12-04): the LODGroup's size is the model's world height, so the
            // engine's screen-relative height is that height over the view height, as the spec reads.
            var levels = new List<IReadOnlyList<Renderer>>
            {
                Level(PrimitiveType.Cube, Lod0Height), Level(PrimitiveType.Cube, 1f), Level(PrimitiveType.Cube, 1f),
            };
            host.transform.localScale = Vector3.one * HostScale;

            var group = LodGroups.Build(host, LodFamily.House, levels);

            Assert.That(group.size * HostScale, Is.EqualTo(Lod0Height * HostScale).Within(HeightTolerance),
                "the group's world size is LOD0's world height");
        }

        [Test]
        public void TheStandardShader_HasNoCrossFade_SoTheSwitchIsInstant()
        {
            var levels = new List<IReadOnlyList<Renderer>>
            {
                Level(PrimitiveType.Sphere, 1f), Level(PrimitiveType.Capsule, 1f), Level(PrimitiveType.Cube, 1f),
            };
            foreach (var renderer in levels.SelectMany(l => l))
            {
                renderer.sharedMaterial = new Material(Shader.Find("Standard"));
            }

            var group = LodGroups.Build(host, LodFamily.Tree, levels);

            Assert.That(LodGroups.SupportsCrossFade(levels[0][0]), Is.False);
            Assert.That(group.fadeMode, Is.EqualTo(LODFadeMode.None));
        }

        [Test]
        public void TheSwitchHeightsAreLiteral_TheQualityLodBiasIsOne()
        {
            var before = QualitySettings.lodBias;
            try
            {
                QualitySettings.lodBias = 0.5f;
                LodGroups.UseLiteralSwitchHeights();
                Assert.That(QualitySettings.lodBias, Is.EqualTo(LodGroups.LiteralLodBias));
                Assert.That(LodGroups.LiteralLodBias, Is.EqualTo(1f));
            }
            finally
            {
                QualitySettings.lodBias = before;
            }
        }

        [Test]
        public void ALevelInstance_IsMarkedAsAboveLod0_AndLod0IsNot()
        {
            var lod0 = new GameObject("lod0");
            lod0.transform.SetParent(host.transform, false);
            var level = new GameObject(LodGroups.LevelName(1));
            level.transform.SetParent(host.transform, false);
            var leaf = new GameObject("leaf");
            leaf.transform.SetParent(level.transform, false);

            Assert.That(LodGroups.IsAboveLod0(lod0.transform), Is.False);
            Assert.That(LodGroups.IsAboveLod0(level.transform), Is.True);
            Assert.That(LodGroups.IsAboveLod0(leaf.transform), Is.True);
        }
    }
}
