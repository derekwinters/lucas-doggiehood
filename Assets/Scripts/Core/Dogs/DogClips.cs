using System;
using System.Collections.Generic;
using Doggiehood.Core.Art;
using Doggiehood.Core.Economy;

namespace Doggiehood.Core.Dogs
{
    /// <summary>The motion clips every breed's kit exports (#922, #933).
    /// The names are the kit's own clip names.</summary>
    public enum DogClip
    {
        Idle,
        Walk,
        Run,
        SitDown,
        SitIdle,
        TailWag,
        PlayBow,
        LieDown,
        LieIdle,
        Swim,
        Shake,
    }

    /// <summary>
    /// Which clip a dog plays for its state (#922). Standing: Idle; moving:
    /// Walk, at a playback rate that matches the dog's own speed (so each
    /// mood's gait keeps its feet planted); waiting for a delivery: SitDown
    /// once, then SitIdle; resting on a comfort item: LieDown once, then
    /// LieIdle; at its pool, Swim and Shake (#921, <see cref="ForPoolSwim"/>).
    /// At a delivered toy, PlayBow and TailWag, or sitting by the chew bone
    /// (#929, <see cref="ForToyPlay"/>). Run is imported but no state plays it yet.
    /// </summary>
    public static class DogClips
    {
        // Each breed's Walk ground speed at its built size, in metres per
        // second (art-source/blender/dogs/<folder>/motion/exports/*_clips.json).
        private static readonly Dictionary<Breed, float> WalkGroundSpeeds = new Dictionary<Breed, float>
        {
            { Breed.GermanShepherd, 0.8f },
            { Breed.GoldenRetriever, 0.8f },
            { Breed.Labrador, 0.8f },
            { Breed.Dalmatian, 0.8f },
            { Breed.Beagle, 0.61f },
            { Breed.Puggle, 0.6f },
            { Breed.Frenchton, 0.6f },
            { Breed.FrenchBulldog, 0.53f },
            { Breed.Chihuahua, 0.5f },
        };

        /// <summary>The kit's name for the clip.</summary>
        public static string Name(DogClip clip) => clip.ToString();

        /// <summary>False for the clips that play once: the two transitions
        /// and the play bow.</summary>
        public static bool Loops(DogClip clip)
        {
            switch (clip)
            {
                case DogClip.SitDown:
                case DogClip.LieDown:
                case DogClip.PlayBow:
                case DogClip.Shake:
                    return false;
                default:
                    return true;
            }
        }

        /// <summary>The clip to play next, given the dog's state, whether it is
        /// moving, the clip playing now and whether that clip has finished.</summary>
        public static DogClip Select(DogState state, bool isMoving, DogClip current, bool currentFinished)
        {
            switch (state)
            {
                case DogState.Sit:
                    return Settle(current, currentFinished, DogClip.SitDown, DogClip.SitIdle);
                case DogState.Rest:
                    return Settle(current, currentFinished, DogClip.LieDown, DogClip.LieIdle);
                default:
                    return isMoving ? DogClip.Walk : DogClip.Idle;
            }
        }

        /// <summary>#921: the clip for a dog at its pool. The hops over the rim
        /// are a short tween with no clip of their own, so the dog holds Idle.</summary>
        public static DogClip ForPoolSwim(PoolSwimPhase phase)
        {
            switch (phase)
            {
                case PoolSwimPhase.Swimming:
                    return DogClip.Swim;
                case PoolSwimPhase.Shaking:
                    return DogClip.Shake;
                default:
                    return DogClip.Idle;
            }
        }

        /// <summary>#929: the clip for a dog playing beside a delivered toy: a
        /// PlayBow once, then TailWag, at the toy or the ball; SitDown once,
        /// then SitIdle, beside the chew bone. Only the kit's existing clips.</summary>
        public static DogClip ForToyPlay(string itemName, DogClip current, bool currentFinished)
        {
            return itemName == ItemCatalog.ChewBoneItemName
                ? Settle(current, currentFinished, DogClip.SitDown, DogClip.SitIdle)
                : Settle(current, currentFinished, DogClip.PlayBow, DogClip.TailWag);
        }

        private static DogClip Settle(DogClip current, bool currentFinished, DogClip transition, DogClip hold)
        {
            if (current == hold || (current == transition && currentFinished))
            {
                return hold;
            }

            return transition;
        }

        /// <summary>The breed's Walk ground speed at its built size (m/s).</summary>
        public static float WalkGroundSpeed(Breed breed)
        {
            if (!WalkGroundSpeeds.TryGetValue(breed, out var speed))
            {
                throw new ArgumentOutOfRangeException(nameof(breed), breed, "no walk speed for this breed");
            }

            return speed;
        }

        /// <summary>The Walk playback rate for a dog moving at
        /// <paramref name="moveSpeed"/> m/s: its speed over the clip's ground
        /// speed at the dog's rendered size.</summary>
        public static float WalkPlaybackRate(Breed breed, bool isPuppy, float moveSpeed) =>
            moveSpeed / (WalkGroundSpeed(breed) * DogSizes.Scale(breed, isPuppy));
    }
}
