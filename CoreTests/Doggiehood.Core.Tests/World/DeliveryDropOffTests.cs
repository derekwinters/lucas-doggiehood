using System.Collections.Generic;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#930: the delivery drop-off at the stop — the rear door opens,
    /// the package hops to the doorstep and lands, the door closes, and the
    /// truck drives off — in that order, each step a named duration. The quest
    /// completes when the package lands.</summary>
    public class DeliveryDropOffTests
    {
        private const float Frame = 0.02f;
        private const float Tolerance = 0.0001f;

        [Test]
        public void EveryStepHasANamedPositiveDuration()
        {
            Assert.That(DeliveryDropOff.DoorOpenSeconds, Is.GreaterThan(0f));
            Assert.That(DeliveryDropOff.HopSeconds, Is.GreaterThan(0f));
            Assert.That(DeliveryDropOff.LandedSeconds, Is.GreaterThan(0f));
            Assert.That(DeliveryDropOff.DoorCloseSeconds, Is.GreaterThan(0f));
            Assert.That(DeliveryDropOff.TotalSeconds, Is.EqualTo(
                DeliveryDropOff.DoorOpenSeconds + DeliveryDropOff.HopSeconds
                + DeliveryDropOff.LandedSeconds + DeliveryDropOff.DoorCloseSeconds).Within(Tolerance));
        }

        [Test]
        public void TheStepsRunInOrder_DoorOpen_Hop_Land_DoorClose_DriveOff()
        {
            var dropOff = new DeliveryDropOff();
            var seen = new List<DropOffStep> { dropOff.Step };

            for (var t = 0f; t < DeliveryDropOff.TotalSeconds * 2f; t += Frame)
            {
                dropOff.Advance(Frame);
                if (seen[seen.Count - 1] != dropOff.Step)
                {
                    seen.Add(dropOff.Step);
                }
            }

            Assert.That(seen, Is.EqualTo(new[]
            {
                DropOffStep.DoorOpening, DropOffStep.Hopping, DropOffStep.Landed,
                DropOffStep.DoorClosing, DropOffStep.DrivingOff,
            }));
        }

        [Test]
        public void EachStepStartsWhenTheStepsBeforeItHaveRunTheirDurations()
        {
            Assert.That(StepAt(0f), Is.EqualTo(DropOffStep.DoorOpening));
            Assert.That(StepAt(DeliveryDropOff.DoorOpenSeconds - Frame), Is.EqualTo(DropOffStep.DoorOpening));
            Assert.That(StepAt(DeliveryDropOff.DoorOpenSeconds + Frame), Is.EqualTo(DropOffStep.Hopping));

            var landsAt = DeliveryDropOff.DoorOpenSeconds + DeliveryDropOff.HopSeconds;
            Assert.That(StepAt(landsAt - Frame), Is.EqualTo(DropOffStep.Hopping));
            Assert.That(StepAt(landsAt + Frame), Is.EqualTo(DropOffStep.Landed));

            var closesAt = landsAt + DeliveryDropOff.LandedSeconds;
            Assert.That(StepAt(closesAt - Frame), Is.EqualTo(DropOffStep.Landed));
            Assert.That(StepAt(closesAt + Frame), Is.EqualTo(DropOffStep.DoorClosing));

            Assert.That(StepAt(DeliveryDropOff.TotalSeconds - Frame), Is.EqualTo(DropOffStep.DoorClosing));
            Assert.That(StepAt(DeliveryDropOff.TotalSeconds + Frame), Is.EqualTo(DropOffStep.DrivingOff));
        }

        [Test]
        public void TheDoorSwingsOpen_StaysOpenWhileThePackageHops_ThenSwingsShut()
        {
            Assert.That(At(0f).DoorOpenFraction, Is.EqualTo(0f));
            Assert.That(At(DeliveryDropOff.DoorOpenSeconds / 2f).DoorOpenFraction,
                Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(At(DeliveryDropOff.DoorOpenSeconds).DoorOpenFraction, Is.EqualTo(1f).Within(Tolerance));

            var landsAt = DeliveryDropOff.DoorOpenSeconds + DeliveryDropOff.HopSeconds;
            Assert.That(At(landsAt - Frame).DoorOpenFraction, Is.EqualTo(1f), "open for the whole hop");
            Assert.That(At(landsAt + DeliveryDropOff.LandedSeconds - Frame).DoorOpenFraction, Is.EqualTo(1f));

            var closingMid = DeliveryDropOff.TotalSeconds - DeliveryDropOff.DoorCloseSeconds / 2f;
            Assert.That(At(closingMid).DoorOpenFraction, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(At(DeliveryDropOff.TotalSeconds).DoorOpenFraction, Is.EqualTo(0f).Within(Tolerance),
                "the door is shut before the truck drives off");
        }

        [Test]
        public void ThePackageWaitsForTheDoor_ThenHopsFromStartToFinish()
        {
            Assert.That(At(0f).HopProgress, Is.EqualTo(0f));
            Assert.That(At(DeliveryDropOff.DoorOpenSeconds - Frame).HopProgress, Is.EqualTo(0f),
                "the package does not move until the door is open");

            var midHop = DeliveryDropOff.DoorOpenSeconds + DeliveryDropOff.HopSeconds / 2f;
            Assert.That(At(midHop).HopProgress, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(At(DeliveryDropOff.DoorOpenSeconds + DeliveryDropOff.HopSeconds).HopProgress,
                Is.EqualTo(1f).Within(Tolerance));
            Assert.That(At(DeliveryDropOff.TotalSeconds * 2f).HopProgress, Is.EqualTo(1f));
        }

        [Test]
        public void TheHopIsAnArc_FromTheGroundOfItsStartToTheGroundAtTheDoor()
        {
            Assert.That(DeliveryDropOff.HopArcHeight, Is.GreaterThan(0f));
            Assert.That(DeliveryDropOff.HopLift(0f), Is.EqualTo(0f));
            Assert.That(DeliveryDropOff.HopLift(1f), Is.EqualTo(0f));
            Assert.That(DeliveryDropOff.HopLift(0.5f), Is.EqualTo(DeliveryDropOff.HopArcHeight).Within(Tolerance),
                "the top of the arc is halfway along");
            Assert.That(DeliveryDropOff.HopLift(0.25f), Is.EqualTo(DeliveryDropOff.HopLift(0.75f)).Within(Tolerance));
            Assert.That(DeliveryDropOff.HopLift(0.25f), Is.GreaterThan(0f).And.LessThan(DeliveryDropOff.HopArcHeight));
        }

        [Test]
        public void ThePackageLandsExactlyOnce_AtTheEndOfTheHop_WhichIsWhenTheQuestCompletes()
        {
            var dropOff = new DeliveryDropOff();
            var landings = 0;
            var landedAt = -1f;
            var elapsed = 0f;

            for (var t = 0f; t < DeliveryDropOff.TotalSeconds * 2f; t += Frame)
            {
                Assert.That(dropOff.HasLanded, Is.EqualTo(landings == 1));
                elapsed += Frame;
                if (dropOff.Advance(Frame))
                {
                    landings++;
                    landedAt = elapsed;
                }
            }

            Assert.That(landings, Is.EqualTo(1), "the package lands once, and the quest completes once");
            var landsAt = DeliveryDropOff.DoorOpenSeconds + DeliveryDropOff.HopSeconds;
            Assert.That(landedAt, Is.GreaterThanOrEqualTo(landsAt - Tolerance).And.LessThan(landsAt + Frame + Tolerance),
                "completion is the moment the package lands at the door, not when the truck stops");
        }

        [Test]
        public void LandNow_SkipsTheHop_SoAHopThatCannotRunStillLands()
        {
            // #677: if the hop can't run, the gift still lands and the quest
            // still completes.
            var dropOff = new DeliveryDropOff();

            Assert.That(dropOff.LandNow(), Is.True, "the first call is the landing");
            Assert.That(dropOff.HasLanded, Is.True);
            Assert.That(dropOff.HopProgress, Is.EqualTo(1f));
            Assert.That(dropOff.LandNow(), Is.False, "it never lands twice");
            Assert.That(dropOff.Advance(DeliveryDropOff.TotalSeconds), Is.False, "nor on a later step");
        }

        [Test]
        public void TheTruckMayDriveOffOnlyOnceTheDoorIsShut()
        {
            Assert.That(At(DeliveryDropOff.TotalSeconds - Frame).IsComplete, Is.False);
            Assert.That(At(DeliveryDropOff.TotalSeconds).IsComplete, Is.True);
        }

        [Test]
        public void NonPositiveStepsNeverRewindOrAdvanceIt()
        {
            var dropOff = At(DeliveryDropOff.DoorOpenSeconds);
            var before = dropOff.ElapsedSeconds;

            dropOff.Advance(0f);
            dropOff.Advance(-1f);

            Assert.That(dropOff.ElapsedSeconds, Is.EqualTo(before));
        }

        private static DropOffStep StepAt(float seconds) => At(seconds).Step;

        private static DeliveryDropOff At(float seconds)
        {
            var dropOff = new DeliveryDropOff();
            dropOff.Advance(seconds);
            return dropOff;
        }
    }
}
