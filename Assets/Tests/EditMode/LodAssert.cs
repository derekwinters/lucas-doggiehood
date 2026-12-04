using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #975: the checks every model's LODGroup must pass, shared by each family's fixture. A
    /// group's levels match the family's Core entry (3 levels, or LOD1-then-hidden for a may-hide
    /// model, or LOD0-then-hidden for an exempt may-hide model), its switch heights are Core's
    /// constants, each level has fewer triangles than the one before, an always-drawn model's last
    /// level reaches 0 (never hidden), and no level carries a collider (the single tap collider
    /// stays on the root, so a tap hits the same object at every level).
    /// </summary>
    public static class LodAssert
    {
        private const int TrianglesPerIndexTriple = 3;
        private const float TapRayHeight = 100f;
        private const float TapRayLength = 200f;

        public static void MatchesCore(LODGroup group, LodFamily family, string what)
        {
            Assert.That(ModelLod.HasLodGroup(family), Is.True, what + ": sanity, Core gives it a LODGroup");
            Assert.That(group, Is.Not.Null, what + " carries a LODGroup");
            var lods = group.GetLODs();
            Assert.That(lods.Length, Is.EqualTo(ModelLod.MeshLevelCount(family)), what + ": its Core levels");
            Assert.That(lods.Select(l => l.screenRelativeTransitionHeight), Is.EqualTo(ModelLod.ScreenTransitions(family)),
                what + ": the switch heights are Core's constants (35/1200, 12/1200)");

            var last = lods[lods.Length - 1].screenRelativeTransitionHeight;
            if (ModelLod.MayHide(family))
            {
                Assert.That(last, Is.EqualTo(LodSwitch.Lod2ScreenFraction), what + " may hide only below the 12 px switch");
            }
            else
            {
                Assert.That(last, Is.EqualTo(0f), what + " is always drawn: its last level reaches 0");
            }

            for (var i = 0; i < lods.Length; i++)
            {
                Assert.That(lods[i].renderers.Where(r => r != null), Is.Not.Empty, what + ": level " + i + " draws something");
                Assert.That(lods[i].renderers.Where(r => r != null).SelectMany(r => r.GetComponentsInChildren<Collider>(true)),
                    Is.Empty, what + ": level " + i + " carries no collider");
            }

            for (var i = 1; i < lods.Length; i++)
            {
                Assert.That(Triangles(lods[i]), Is.LessThan(Triangles(lods[i - 1])),
                    what + ": level " + i + " has fewer triangles than level " + (i - 1));
            }
        }

        public static void HasNone(GameObject model, string what)
        {
            Assert.That(model.GetComponentsInChildren<LODGroup>(true), Is.Empty, what + " is exempt: no LODGroup");
        }

        public static int Triangles(LOD lod)
        {
            return lod.renderers.Where(r => r != null).Sum(r =>
            {
                var mesh = r is SkinnedMeshRenderer skinned ? skinned.sharedMesh
                    : r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
                return mesh == null ? 0 : mesh.triangles.Length / TrianglesPerIndexTriple;
            });
        }

        /// <summary>A tap ray straight down through <paramref name="collider"/>'s centre hits the
        /// same collider whichever level <paramref name="group"/> shows.</summary>
        public static void TapHitsTheSameObjectAtEveryLevel(LODGroup group, Collider collider, string what)
        {
            // Sync first: a collider's bounds come from its physics pose, which in EditMode is
            // stale for a model moved since the last sync (the package hops from the truck to
            // the door), so the ray would aim at where it used to be.
            Assert.That(collider.enabled, Is.True, what + ": the tap collider is live");
            Physics.SyncTransforms();
            var origin = collider.bounds.center + Vector3.up * TapRayHeight;
            for (var level = 0; level < group.lodCount; level++)
            {
                group.ForceLOD(level);
                Physics.SyncTransforms();
                var hits = Physics.RaycastAll(origin, Vector3.down, TapRayLength).Select(h => h.collider).ToList();
                Assert.That(hits, Does.Contain(collider), what + ": the tap hits the same object at level " + level);
                Assert.That(hits.Where(c => c != collider && c.transform.IsChildOf(group.transform)), Is.Empty,
                    what + ": nothing in the model but its one tap collider takes the tap at level " + level);
            }

            group.ForceLOD(-1);
        }
    }
}
