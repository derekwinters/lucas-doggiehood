namespace Doggiehood.Core.World
{
    /// <summary>#930: where the delivery truck's drop-off is at a moment in
    /// time.</summary>
    public enum DropOffStep
    {
        /// <summary>The truck has stopped and its rear door is swinging open.</summary>
        DoorOpening,

        /// <summary>The package hops in an arc from the truck to the doorstep.</summary>
        Hopping,

        /// <summary>The package has landed at the door; the door is still open.</summary>
        Landed,

        /// <summary>The rear door is swinging shut.</summary>
        DoorClosing,

        /// <summary>The door is shut and the truck drives on.</summary>
        DrivingOff,
    }

    /// <summary>
    /// #930: the delivery drop-off at the truck's stop. The rear door opens,
    /// the package hops in a short arc from the truck to the doorstep and
    /// lands, the door closes, and the truck drives off — in that order, each
    /// step a named duration (#161).
    ///
    /// The quest completes when the package <b>lands</b>: <see cref="Advance"/>
    /// returns true on exactly that step (and <see cref="LandNow"/> lets a hop
    /// that can't run land straight away, #677). The truck and the package
    /// each run their own instance from the same moment, so the package's
    /// landing — and so the quest — never depends on the truck surviving to
    /// the end of its stop.
    ///
    /// This type holds the timing and the shape of the hop; the Unity layer
    /// only turns the door, places the package and drives.
    /// </summary>
    public sealed class DeliveryDropOff
    {
        /// <summary>How long the rear door takes to swing open, in seconds.</summary>
        public const float DoorOpenSeconds = 0.4f;

        /// <summary>How long the package's hop from the truck to the door takes.</summary>
        public const float HopSeconds = 0.7f;

        /// <summary>How long the door stays open after the package has landed.</summary>
        public const float LandedSeconds = 0.3f;

        /// <summary>How long the rear door takes to swing shut.</summary>
        public const float DoorCloseSeconds = 0.4f;

        /// <summary>The whole stop: the truck drives off once this has passed.</summary>
        public const float TotalSeconds = DoorOpenSeconds + HopSeconds + LandedSeconds + DoorCloseSeconds;

        /// <summary>How far the hop's arc rises above the straight line from
        /// the truck to the door at its highest point, halfway along, in metres.</summary>
        public const float HopArcHeight = 1.2f;

        private const float LandsAtSeconds = DoorOpenSeconds + HopSeconds;
        private const float ClosesAtSeconds = LandsAtSeconds + LandedSeconds;

        // A parabola through 0 at both ends peaks at a quarter of this factor
        // times its height: 4 · h · p · (1 − p) is h at p = ½.
        private const float ArcPeakFactor = 4f;

        /// <summary>Seconds since the truck stopped.</summary>
        public float ElapsedSeconds { get; private set; }

        /// <summary>True once the package has landed at the door.</summary>
        public bool HasLanded { get; private set; }

        /// <summary>True once the door is shut and the truck may drive off.</summary>
        public bool IsComplete => ElapsedSeconds >= TotalSeconds;

        /// <summary>The step the drop-off is on now.</summary>
        public DropOffStep Step
        {
            get
            {
                if (ElapsedSeconds < DoorOpenSeconds) return DropOffStep.DoorOpening;
                if (!HasLanded) return DropOffStep.Hopping;
                if (ElapsedSeconds < ClosesAtSeconds) return DropOffStep.Landed;
                if (!IsComplete) return DropOffStep.DoorClosing;
                return DropOffStep.DrivingOff;
            }
        }

        /// <summary>How far open the rear door is: 0 shut, 1 fully open.</summary>
        public float DoorOpenFraction
        {
            get
            {
                if (ElapsedSeconds < DoorOpenSeconds) return ElapsedSeconds / DoorOpenSeconds;
                if (ElapsedSeconds < ClosesAtSeconds) return 1f;
                if (IsComplete) return 0f;
                return 1f - (ElapsedSeconds - ClosesAtSeconds) / DoorCloseSeconds;
            }
        }

        /// <summary>How far along its hop the package is: 0 still in the
        /// truck, 1 at the door.</summary>
        public float HopProgress
        {
            get
            {
                if (HasLanded) return 1f;
                if (ElapsedSeconds <= DoorOpenSeconds) return 0f;
                return (ElapsedSeconds - DoorOpenSeconds) / HopSeconds;
            }
        }

        /// <summary>The package's height above the straight line from the
        /// truck to the door at <paramref name="progress"/> along its hop: a
        /// parabola, 0 at both ends and <see cref="HopArcHeight"/> halfway.</summary>
        public static float HopLift(float progress)
        {
            if (progress <= 0f || progress >= 1f) return 0f;
            return ArcPeakFactor * HopArcHeight * progress * (1f - progress);
        }

        /// <summary>Advances the drop-off by one frame. Returns true on the
        /// one step the package lands — the moment the quest completes.
        /// Non-positive steps are ignored, so it never rewinds.</summary>
        public bool Advance(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return false;
            }

            ElapsedSeconds += deltaTime;
            if (HasLanded || ElapsedSeconds < LandsAtSeconds)
            {
                return false;
            }

            HasLanded = true;
            return true;
        }

        /// <summary>#677: lands the package now, skipping whatever is left of
        /// the hop, so a hop that can't run still delivers. Returns true if
        /// this was the landing, false if it had already landed.</summary>
        public bool LandNow()
        {
            if (HasLanded)
            {
                return false;
            }

            HasLanded = true;
            return true;
        }
    }
}
