using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Doggiehood.Core.Art;
using Doggiehood.Core.Dogs;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Dogs
{
    /// <summary>
    /// #921: the per-breed body figures a swimming dog needs — the kit's Swim
    /// water line, and how far the breed's model reaches forward to its nose
    /// and back to its tail tip from its pivot. Mirrored from the breed's own
    /// exports, so Core and the kit cannot drift.
    /// </summary>
    public class DogSwimBodiesTests
    {
        private const float Tolerance = 0.001f;

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        private static string DogsFolder(Breed breed) =>
            Path.Combine(RepoRoot(), "art-source", "blender", "dogs", DogModelCatalog.Folder(breed));

        private static Breed[] AllBreeds => (Breed[])Enum.GetValues(typeof(Breed));

        [TestCaseSource(nameof(AllBreeds))]
        public void WaterLine_MatchesTheKitsSwimClip(Breed breed)
        {
            var path = Path.Combine(DogsFolder(breed), "motion", "exports",
                DogModelCatalog.FileStem(breed) + "_anim_clips.json");
            var swim = JsonDocument.Parse(File.ReadAllText(path)).RootElement
                .GetProperty("clips").GetProperty("Swim");

            Assert.That(DogSwimBodies.BuiltWaterLine(breed),
                Is.EqualTo(swim.GetProperty("water_line_m").GetSingle()).Within(Tolerance));

            var shake = JsonDocument.Parse(File.ReadAllText(path)).RootElement
                .GetProperty("clips").GetProperty("Shake");
            Assert.That(PoolSwim.ShakeSeconds, Is.EqualTo(shake.GetProperty("duration_s").GetSingle()).Within(Tolerance),
                "the shake lasts as long as the kit's Shake clip");
        }

        [TestCaseSource(nameof(AllBreeds))]
        public void NoseAndTailReach_MatchTheBreedsModel(Breed breed)
        {
            var path = Path.Combine(DogsFolder(breed), "exports",
                DogModelCatalog.FileStem(breed) + "_" + DogModelCatalog.KitCoat(breed, CoatColor.Default) + ".gltf");
            var gltf = JsonDocument.Parse(File.ReadAllText(path)).RootElement;

            // glTF is Y-up with the dog facing +Z: the nose is the largest Z of
            // any vertex, the tail tip the smallest.
            var front = float.MinValue;
            var back = float.MaxValue;
            var accessors = gltf.GetProperty("accessors");
            foreach (var mesh in gltf.GetProperty("meshes").EnumerateArray())
            {
                foreach (var primitive in mesh.GetProperty("primitives").EnumerateArray())
                {
                    var accessor = accessors[primitive.GetProperty("attributes").GetProperty("POSITION").GetInt32()];
                    front = Math.Max(front, accessor.GetProperty("max")[2].GetSingle());
                    back = Math.Min(back, accessor.GetProperty("min")[2].GetSingle());
                }
            }

            Assert.That(DogSwimBodies.BuiltNoseReach(breed), Is.EqualTo(front).Within(Tolerance));
            Assert.That(DogSwimBodies.BuiltTailReach(breed), Is.EqualTo(-back).Within(Tolerance));
        }

        [TestCaseSource(nameof(AllBreeds))]
        public void InTheGame_TheFiguresScaleWithTheAdultDog(Breed breed)
        {
            var scale = DogSizes.Scale(breed, isPuppy: false);
            Assert.That(DogSwimBodies.WaterLine(breed), Is.EqualTo(DogSwimBodies.BuiltWaterLine(breed) * scale).Within(1e-5f));
            Assert.That(DogSwimBodies.NoseReach(breed), Is.EqualTo(DogSwimBodies.BuiltNoseReach(breed) * scale).Within(1e-5f));
            Assert.That(DogSwimBodies.TailReach(breed), Is.EqualTo(DogSwimBodies.BuiltTailReach(breed) * scale).Within(1e-5f));
        }
    }
}
