using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Doggiehood.Core.Art;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>#930: the names and figures the game uses to drive the
    /// Blender delivery truck (#924) and package (#410) are checked against the
    /// committed exports themselves, so a re-export that renames a wheel or
    /// moves the door fails here rather than leaving a wheel that never turns.</summary>
    public class DeliveryModelCatalogTests
    {
        private const float Tolerance = 0.001f;

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        private static JsonElement GltfJson(string assetPath)
        {
            var bytes = File.ReadAllBytes(Path.Combine(RepoRoot(), assetPath));
            var jsonLength = BitConverter.ToInt32(bytes, 12);
            var json = Encoding.UTF8.GetString(bytes, 20, jsonLength);
            return JsonDocument.Parse(json).RootElement;
        }

        private static JsonElement Node(JsonElement gltf, string name) =>
            gltf.GetProperty("nodes").EnumerateArray().Single(n => n.GetProperty("name").GetString() == name);

        private static string[] MaterialNames(JsonElement gltf) =>
            gltf.GetProperty("materials").EnumerateArray().Select(m => m.GetProperty("name").GetString()).ToArray();

        [Test]
        public void TheTruckHasFourWheelsAndARearDoor_ByTheNamesTheGameTurns()
        {
            var gltf = GltfJson(DeliveryTruckModel.AssetPath);

            Assert.That(DeliveryTruckModel.WheelNodeNames, Has.Length.EqualTo(4));
            foreach (var wheel in DeliveryTruckModel.WheelNodeNames)
            {
                var translation = Node(gltf, wheel).GetProperty("translation");
                Assert.That(translation[1].GetSingle(), Is.EqualTo(DeliveryTruckModel.WheelRadius).Within(Tolerance),
                    wheel + " sits on its axle one wheel radius above the ground");
            }

            Assert.That(() => Node(gltf, DeliveryTruckModel.DoorNodeName), Throws.Nothing);
            Assert.That(gltf.TryGetProperty("animations", out _), Is.False,
                "the truck's wheels and door are turned by the game, not by clips");
        }

        [Test]
        public void OnlyTheBodyMaterialTakesTheCarColour()
        {
            var materials = MaterialNames(GltfJson(DeliveryTruckModel.AssetPath));

            Assert.That(materials, Does.Contain(DeliveryTruckModel.BodyMaterialName));
            Assert.That(DeliveryTruckModel.TakesCarColour(DeliveryTruckModel.BodyMaterialName), Is.True);
            foreach (var other in materials.Where(m => m != DeliveryTruckModel.BodyMaterialName))
            {
                Assert.That(DeliveryTruckModel.TakesCarColour(other), Is.False,
                    other + " keeps its own colour: the lettering, glass, tyres and trim are never tinted");
            }
        }

        [Test]
        public void TheCargoSillIsTheBottomOfTheRearDoorOpening()
        {
            // The package starts its hop from the floor of the cargo hold, just
            // inside the rear door. The door's pivot is the bottom of its hinge
            // line on the rear face; glTFast mirrors glTF X into Unity, but the
            // sill is on the centreline so only its height and depth matter.
            var door = Node(GltfJson(DeliveryTruckModel.AssetPath), DeliveryTruckModel.DoorNodeName)
                .GetProperty("translation");

            Assert.That(DeliveryTruckModel.CargoSillHeight, Is.EqualTo(door[1].GetSingle()).Within(Tolerance));
            Assert.That(DeliveryTruckModel.CargoSillDepth, Is.EqualTo(door[2].GetSingle()).Within(Tolerance));
            Assert.That(DeliveryTruckModel.CargoSillDepth, Is.LessThan(0f), "the sill is at the back of the truck");
        }

        [Test]
        public void TheTruckIsAuthoredAtTheFootprintsSize_SoItIsPlacedUnscaled()
        {
            Assert.That(DeliveryTruckModel.ModelScale, Is.EqualTo(1f));
            var gltf = GltfJson(DeliveryTruckModel.AssetPath);
            var stats = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(),
                "art-source/blender/vehicles/delivery-truck/exports/delivery_truck_stats.json"))).RootElement;
            var size = stats.GetProperty("size_gltf_xyz_m");

            Assert.That(size[0].GetSingle() * DeliveryTruckModel.ModelScale,
                Is.EqualTo(DeliveryTruckFootprint.NominalBodyWidth).Within(Tolerance));
            Assert.That(size[2].GetSingle() * DeliveryTruckModel.ModelScale,
                Is.EqualTo(DeliveryTruckFootprint.NominalBodyLength).Within(Tolerance));
            Assert.That(gltf.GetProperty("nodes").GetArrayLength(), Is.GreaterThan(0));
        }

        [Test]
        public void ThePackageIsOneMeshWithItsPivotOnTheGround_AndItsColliderMatchesItsSize()
        {
            var gltf = GltfJson(DeliveryPackageModel.AssetPath);
            Assert.That(() => Node(gltf, DeliveryPackageModel.ResourcePath), Throws.Nothing);

            // The box, its tape and its label are separate primitives: the
            // package's size is the bounds of all of them together.
            var min = new[] { float.MaxValue, float.MaxValue, float.MaxValue };
            var max = new[] { float.MinValue, float.MinValue, float.MinValue };
            foreach (var primitive in gltf.GetProperty("meshes")[0].GetProperty("primitives").EnumerateArray())
            {
                var accessor = gltf.GetProperty("accessors")[
                    primitive.GetProperty("attributes").GetProperty("POSITION").GetInt32()];
                for (var axis = 0; axis < 3; axis++)
                {
                    min[axis] = Math.Min(min[axis], accessor.GetProperty("min")[axis].GetSingle());
                    max[axis] = Math.Max(max[axis], accessor.GetProperty("max")[axis].GetSingle());
                }
            }

            // glTF axes: X across, Y up, Z front to back (Unity keeps Y and Z).
            Assert.That(min[1], Is.EqualTo(0f).Within(Tolerance), "the pivot is on the ground");
            Assert.That(DeliveryPackageModel.SizeX, Is.EqualTo(max[0] - min[0]).Within(Tolerance));
            Assert.That(DeliveryPackageModel.SizeY, Is.EqualTo(max[1] - min[1]).Within(Tolerance));
            Assert.That(DeliveryPackageModel.SizeZ, Is.EqualTo(max[2] - min[2]).Within(Tolerance));
        }
    }
}
