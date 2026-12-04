using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Quests;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #927: the bug-problem marker flies the approved bug model (#334) over
    /// the house instead of graybox cubes, and a spray plays a short mist and
    /// scatter before the marker is removed. The house stays the tap target
    /// (no collider anywhere in the marker or the spray). Time is advanced
    /// through Tick, so EditMode observes exactly what Play mode does.
    /// </summary>
    public class BugSwarmViewTests
    {
        private const int HouseId = 7;
        private const float HouseHeight = 4f;
        private const float FlightSeconds = 2.5f;
        private const float WingMovedDegrees = 10f;
        // Half a wing beat (#334: 4 beats per 0.8 s loop, frame 0 wings up),
        // so the first bug's wings have swung all the way down.
        private const float WingSampleSeconds = 0.1f;
        private const string WingNodeName = "pest_bug_wing_L";
        private const float Tolerance = 1e-3f;

        private GameObject parent;
        private GameObject house;

        [SetUp]
        public void BuildAHouse()
        {
            parent = new GameObject("bug-swarm-test-world");
            house = GameObject.CreatePrimitive(PrimitiveType.Cube);
            house.name = "house";
            house.transform.SetParent(parent.transform);
            house.transform.localScale = new Vector3(HouseHeight, HouseHeight, HouseHeight);
            house.transform.position = new Vector3(10f, HouseHeight / 2f, -6f);
        }

        [TearDown]
        public void Cleanup()
        {
            Object.DestroyImmediate(parent);
        }

        private float RoofTop => house.GetComponent<Renderer>().bounds.max.y;

        private BugSwarmView Spawn() => BugSwarmView.Spawn(HouseId, house.transform, parent.transform);

        private static float HorizontalDistance(Vector3 a, Vector3 b) =>
            Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        [Test]
        public void AHouseWithABugProblem_SpawnsFiveBugModels_AboveTheRoofline_WithNoCollider()
        {
            var swarm = Spawn();

            Assert.That(swarm.Bugs.Count, Is.EqualTo(BugSwarmFlight.BugCount));
            foreach (var bug in swarm.Bugs)
            {
                var model = bug.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(t => t.name == PestModelCatalog.BugRootNodeName);
                Assert.That(model, Is.Not.Null, bug.name + " is not the approved bug model");

                var renderers = bug.GetComponentsInChildren<Renderer>();
                Assert.That(renderers, Is.Not.Empty, bug.name + " draws nothing");
                Assert.That(renderers.Min(r => r.bounds.min.y), Is.GreaterThan(RoofTop),
                    bug.name + " must fly above the measured roofline");
            }

            Assert.That(swarm.GetComponentsInChildren<Collider>(true), Is.Empty,
                "the marker is feedback only: the house stays the tap target");
        }

        [Test]
        public void EveryBug_CarriesItsCoreLevelsOfDetail_AndFlapsOnEveryLevel()
        {
            // #975: LOD0 → LOD1 → LOD2 (#1032), never hidden, each level beating its wings.
            var swarm = Spawn();
            foreach (var bug in swarm.Bugs)
            {
                LodAssert.MatchesCore(bug.GetComponent<LODGroup>(), LodFamily.PestBug, bug.name);
            }

            var wings = swarm.Bugs[0].GetComponentsInChildren<Transform>(true).Where(t => t.name == WingNodeName).ToList();
            Assert.That(wings.Count, Is.EqualTo(3), "one wing per level");
            var before = wings.Select(w => w.localRotation).ToList();
            swarm.Tick(WingSampleSeconds);
            for (var i = 0; i < wings.Count; i++)
            {
                Assert.That(Quaternion.Angle(before[i], wings[i].localRotation), Is.GreaterThan(WingMovedDegrees),
                    "level " + i + "'s wing flaps");
            }
        }

        [Test]
        public void TheBugsFlapTheirWings()
        {
            var swarm = Spawn();
            var wing = swarm.Bugs[0].GetComponentsInChildren<Transform>(true).First(t => t.name == WingNodeName);
            var before = wing.localRotation;

            swarm.Tick(WingSampleSeconds);

            Assert.That(Quaternion.Angle(before, wing.localRotation), Is.GreaterThan(WingMovedDegrees),
                "WingFlap did not move the wing (its curve paths do not bind to the model)");
        }

        [Test]
        public void TheBugsFlyTheirLoop_AndNeverLeaveTheirHouse()
        {
            var swarm = Spawn();
            var start = swarm.Bugs[0].position;

            for (var t = 0f; t < FlightSeconds; t += Time.fixedDeltaTime)
            {
                swarm.Tick(Time.fixedDeltaTime);
                foreach (var bug in swarm.Bugs)
                {
                    Assert.That(HorizontalDistance(bug.position, house.transform.position),
                        Is.LessThanOrEqualTo(BugSwarmFlight.SwarmRadius + Tolerance), bug.name + " drifted off its house");
                }
            }

            Assert.That(Vector3.Distance(start, swarm.Bugs[0].position), Is.GreaterThan(Tolerance),
                "the bugs fly rather than sitting still");
        }

        [Test]
        public void Spraying_PlaysAMistAndScatter_RemovesTheMarker_AndEndsOnItsOwn()
        {
            var swarm = Spawn();
            var spray = swarm.Spray();

            Assert.That(Object.FindObjectsByType<BugSwarmView>(FindObjectsSortMode.None), Is.Empty,
                "the marker is removed the moment the house is sprayed");
            Assert.That(spray, Is.Not.Null);
            Assert.That(spray.HouseId, Is.EqualTo(HouseId));
            Assert.That(spray.Bugs.Count, Is.EqualTo(BugSwarmFlight.BugCount), "the bugs scatter rather than vanish");
            Assert.That(spray.MistPuffs, Is.Not.Empty, "a spray mist plays");
            Assert.That(spray.GetComponentsInChildren<Collider>(true), Is.Empty,
                "the spray is feedback only: it never takes a tap");

            var startHeights = spray.Bugs.Select(b => b.position.y).ToList();
            var startDistances = spray.Bugs.Select(b => HorizontalDistance(b.position, house.transform.position)).ToList();
            spray.Tick(BugSwarmFlight.SprayDurationSeconds / 2f);
            for (var i = 0; i < spray.Bugs.Count; i++)
            {
                Assert.That(spray.Bugs[i].position.y, Is.GreaterThan(startHeights[i]), "the bugs scatter up");
                Assert.That(HorizontalDistance(spray.Bugs[i].position, house.transform.position),
                    Is.GreaterThan(startDistances[i]), "and away from the house");
            }

            spray.Tick(BugSwarmFlight.SprayDurationSeconds);

            Assert.That(spray == null, Is.True, "the spray removes itself when it has played");
            Assert.That(Object.FindObjectsByType<BugSprayEffect>(FindObjectsSortMode.None), Is.Empty);
        }
    }
}
