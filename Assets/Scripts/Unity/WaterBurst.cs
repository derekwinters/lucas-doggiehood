using Doggiehood.Core.Art;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #921: the small water effects of a swim — a splash where a dog lands in
    /// its pool, and a burst of droplets when it shakes dry. Each is a one-shot
    /// particle burst in the pool's water colour that removes itself when it
    /// is done. No collider, no sound (audio waits for #16).
    /// </summary>
    public static class WaterBurst
    {
        public const string SplashName = "Splash";
        public const string DropletsName = "Droplets";

        // The splash: a ring of drops thrown up and out of the water.
        private const int SplashCount = 24;
        private const float SplashSpeed = 2.5f;
        private const float SplashSize = 0.12f;
        private const float SplashRadius = 0.4f;
        private const float SplashLifetime = 0.6f;

        // The shake: fine drops flung off all round the dog.
        private const int DropletCount = 40;
        private const float DropletSpeed = 3f;
        private const float DropletSize = 0.06f;
        private const float DropletRadius = 0.3f;
        private const float DropletLifetime = 0.7f;

        /// <summary>How strongly the drops fall back, as a share of gravity.</summary>
        private const float DropGravity = 1f;

        /// <summary>When in the effect its single burst goes off.</summary>
        private const float BurstTime = 0f;

        /// <summary>An unlit shader the project always ships (GraphicsSettings),
        /// so the drops draw in a player build too; Standard if it is missing.</summary>
        private const string DropShaderName = "Sprites/Default";
        private const string FallbackShaderName = "Standard";

        /// <summary>A splash at <paramref name="position"/> (the water
        /// surface), parented under <paramref name="parent"/>.</summary>
        public static ParticleSystem Splash(Vector3 position, Transform parent) =>
            Spawn(SplashName, position, parent, SplashCount, SplashSpeed, SplashSize, SplashRadius, SplashLifetime);

        /// <summary>Droplets flung off a shaking dog at <paramref name="position"/>.</summary>
        public static ParticleSystem Droplets(Vector3 position, Transform parent) =>
            Spawn(DropletsName, position, parent, DropletCount, DropletSpeed, DropletSize, DropletRadius,
                DropletLifetime);

        private static ParticleSystem Spawn(string name, Vector3 position, Transform parent, int count,
            float speed, float size, float radius, float lifetime)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            // The hemisphere throws along its local +Z: point that straight up.
            go.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);

            var particles = go.AddComponent<ParticleSystem>();
            // A new system starts playing; its duration can only be set stopped.
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = lifetime;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = size;
            main.startColor = CoreColors.FromHex(Palette.PoolWaterHex);
            main.gravityModifier = DropGravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(BurstTime, (short)count) });

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = radius;

            var shader = Shader.Find(DropShaderName) ?? Shader.Find(FallbackShaderName);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = new Material(shader);

            particles.Play();
            return particles;
        }
    }
}
