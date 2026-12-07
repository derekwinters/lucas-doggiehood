using System;
using System.Collections.Generic;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Showcase
{
    /// <summary>The UI overlay a staged store shot opens (#868).</summary>
    public enum ShowcaseShotOverlay
    {
        None,
        Conversation,
        QuestCompleteToast,
        WelcomePopup,
        UnlockDialog,
    }

    /// <summary>Where the store camera sits for one shot: the same three
    /// numbers the game's <see cref="Cameras.CameraController"/> holds.</summary>
    public readonly struct ShowcaseCameraPose
    {
        public ShowcaseCameraPose(GridPoint focus, float zoom, float yawDegrees)
        {
            Focus = focus;
            Zoom = zoom;
            YawDegrees = yawDegrees;
        }

        public GridPoint Focus { get; }
        public float Zoom { get; }
        public float YawDegrees { get; }
    }

    /// <summary>One featured dog, frozen: a fixed spot, height and facing, on a
    /// fixed animation clip sampled at a fixed time (STORE-SHOT-016).</summary>
    public readonly struct ShowcaseDogPose
    {
        public ShowcaseDogPose(string dogName, GridPoint position, float height, float facingDegrees,
            DogClip clip, float clipSeconds)
        {
            DogName = dogName;
            Position = position;
            Height = height;
            FacingDegrees = facingDegrees;
            Clip = clip;
            ClipSeconds = clipSeconds;
        }

        public string DogName { get; }
        public GridPoint Position { get; }

        /// <summary>World height of the dog's feet (or its rest spot).</summary>
        public float Height { get; }

        /// <summary>Yaw about the vertical axis, degrees, 0 facing +Z.</summary>
        public float FacingDegrees { get; }

        public DogClip Clip { get; }
        public float ClipSeconds { get; }
    }

    /// <summary>
    /// #868: how one STORE-SHOT ID from docs/specs/store-listing.md is staged —
    /// its camera pose, the dogs it poses and the overlay it opens. Pure data;
    /// the Unity stager only applies it.
    /// </summary>
    public sealed class ShowcaseShotDefinition
    {
        public ShowcaseShotDefinition(string id, ShowcaseCameraPose camera, ShowcaseShotOverlay overlay,
            IReadOnlyList<ShowcaseDogPose> featuredDogs)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Camera = camera;
            Overlay = overlay;
            FeaturedDogs = featuredDogs ?? throw new ArgumentNullException(nameof(featuredDogs));
        }

        public string Id { get; }
        public ShowcaseCameraPose Camera { get; }
        public ShowcaseShotOverlay Overlay { get; }
        public IReadOnlyList<ShowcaseDogPose> FeaturedDogs { get; }
    }
}
