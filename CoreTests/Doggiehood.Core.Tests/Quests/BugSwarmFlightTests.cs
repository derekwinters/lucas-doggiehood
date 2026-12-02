using System;
using System.Linq;
using Doggiehood.Core.Quests;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Quests
{
    /// <summary>#927: the bug-problem swarm's flight path and spray scatter.
    /// Each bug flies a loose, looping orbit over its house; the invariant is
    /// that a bug never drifts off its house — its path stays inside the
    /// swarm's radius, at the swarm's height above the roofline.</summary>
    public class BugSwarmFlightTests
    {
        // Samples well past several orbits and bob cycles, at a step far
        // shorter than any of them.
        private const float SampleSeconds = 120f;
        private const float SampleStep = 0.05f;
        private const float Tolerance = 1e-4f;

        private static float Horizontal(BugFlightPoint p) => (float)Math.Sqrt(p.X * p.X + p.Z * p.Z);

        [Test]
        public void KeepsTodaysFiveBugs()
        {
            Assert.That(BugSwarmFlight.BugCount, Is.EqualTo(5));
        }

        [Test]
        public void EveryBugsFlightPath_StaysWithinItsRadius_AboveTheHouse()
        {
            for (var bug = 0; bug < BugSwarmFlight.BugCount; bug++)
            {
                for (var t = 0f; t <= SampleSeconds; t += SampleStep)
                {
                    var p = BugSwarmFlight.Position(bug, t);
                    Assert.That(Horizontal(p), Is.LessThanOrEqualTo(BugSwarmFlight.SwarmRadius + Tolerance),
                        $"bug {bug} drifted off its house at t={t}");
                    Assert.That(Math.Abs(p.Y), Is.LessThanOrEqualTo(BugSwarmFlight.HoverBob + Tolerance),
                        $"bug {bug} left the swarm's height at t={t}");
                }
            }
        }

        [Test]
        public void TheSwarmRadius_IsTheLooseOrbitPlusItsWobble()
        {
            Assert.That(BugSwarmFlight.SwarmRadius,
                Is.EqualTo(BugSwarmFlight.OrbitRadius + BugSwarmFlight.OrbitWobble).Within(Tolerance));
            Assert.That(BugSwarmFlight.OrbitWobble, Is.LessThan(BugSwarmFlight.OrbitRadius),
                "the wobble keeps every bug off the swarm's centre");
        }

        [Test]
        public void TheBugsActuallyFly_TheyMoveAroundTheLoop()
        {
            var start = BugSwarmFlight.Position(0, 0f);
            var later = BugSwarmFlight.Position(0, 1f);
            var moved = Math.Sqrt(Math.Pow(later.X - start.X, 2) + Math.Pow(later.Z - start.Z, 2));
            Assert.That(moved, Is.GreaterThan(0.1), "a bug flies its loop rather than hovering in place");
        }

        [Test]
        public void TheBugsAreSpreadAroundTheLoop_NotStacked()
        {
            var points = Enumerable.Range(0, BugSwarmFlight.BugCount)
                .Select(bug => BugSwarmFlight.Position(bug, 0f)).ToList();
            for (var a = 0; a < points.Count; a++)
            {
                for (var b = a + 1; b < points.Count; b++)
                {
                    var gap = Math.Sqrt(Math.Pow(points[a].X - points[b].X, 2) + Math.Pow(points[a].Z - points[b].Z, 2));
                    Assert.That(gap, Is.GreaterThan(BugSwarmFlight.MinimumBugGap), $"bugs {a} and {b} overlap");
                }
            }
        }

        [Test]
        public void EachBugFacesTheWayItIsFlying()
        {
            const float dt = 0.01f;
            for (var bug = 0; bug < BugSwarmFlight.BugCount; bug++)
            {
                var t = 3f + bug;
                var a = BugSwarmFlight.Position(bug, t);
                var b = BugSwarmFlight.Position(bug, t + dt);
                var yaw = BugSwarmFlight.HeadingYawDegrees(bug, t) * Math.PI / 180.0;
                // Unity yaw: forward is (sin yaw, 0, cos yaw); the model's front is +Z.
                var dot = Math.Sin(yaw) * (b.X - a.X) + Math.Cos(yaw) * (b.Z - a.Z);
                Assert.That(dot, Is.GreaterThan(0), $"bug {bug} flies backwards");
            }
        }

        [Test]
        public void TheWingBeats_AreStaggered_SoTheSwarmDoesNotFlapInStep()
        {
            var starts = Enumerable.Range(0, BugSwarmFlight.BugCount)
                .Select(BugSwarmFlight.WingFlapStartFraction).ToList();
            Assert.That(starts.Distinct().Count(), Is.EqualTo(BugSwarmFlight.BugCount));
            Assert.That(starts.All(s => s >= 0f && s < 1f), Is.True);
        }

        [Test]
        public void SprayScatter_SendsEveryBugUpAndAwayFromTheHouse()
        {
            for (var bug = 0; bug < BugSwarmFlight.BugCount; bug++)
            {
                var from = BugSwarmFlight.Position(bug, 2f);
                var previous = from;
                for (var progress = 0.1f; progress <= 1f + Tolerance; progress += 0.1f)
                {
                    var p = BugSwarmFlight.ScatterPosition(from, progress);
                    Assert.That(p.Y, Is.GreaterThan(previous.Y), $"bug {bug} rises while scattering");
                    Assert.That(Horizontal(p), Is.GreaterThan(Horizontal(previous)), $"bug {bug} flies away while scattering");
                    previous = p;
                }

                Assert.That(Horizontal(previous), Is.GreaterThan(BugSwarmFlight.SwarmRadius),
                    "by the end of the scatter the bug has left the house");
            }
        }

        [Test]
        public void ScatterStartsWhereTheBugWas()
        {
            var from = BugSwarmFlight.Position(3, 4f);
            var p = BugSwarmFlight.ScatterPosition(from, 0f);
            Assert.That(p.X, Is.EqualTo(from.X).Within(Tolerance));
            Assert.That(p.Y, Is.EqualTo(from.Y).Within(Tolerance));
            Assert.That(p.Z, Is.EqualTo(from.Z).Within(Tolerance));
        }

        [Test]
        public void TheSprayIsShort_AndTheMarkerIsGoneWhenItEnds()
        {
            Assert.That(BugSwarmFlight.SprayDurationSeconds, Is.GreaterThan(0f).And.LessThanOrEqualTo(2f));
            Assert.That(BugSwarmFlight.ScatterProgress(0f), Is.EqualTo(0f));
            Assert.That(BugSwarmFlight.ScatterProgress(BugSwarmFlight.SprayDurationSeconds / 2f), Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(BugSwarmFlight.ScatterProgress(BugSwarmFlight.SprayDurationSeconds * 3f), Is.EqualTo(1f));
            Assert.That(BugSwarmFlight.IsSprayFinished(BugSwarmFlight.SprayDurationSeconds), Is.True);
            Assert.That(BugSwarmFlight.IsSprayFinished(BugSwarmFlight.SprayDurationSeconds / 2f), Is.False);
        }
    }
}
