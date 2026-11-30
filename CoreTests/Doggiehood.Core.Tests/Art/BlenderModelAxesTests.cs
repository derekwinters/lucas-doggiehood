using Doggiehood.Core.Art;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>The axis convention for Blender-made houses (#776): glTFast
    /// imports a glTF asset's front (+Z) as Unity +Z, and Blender's front
    /// (-Y) exports as glTF +Z, so a Blender house faces model-local +Z and
    /// needs no yaw correction, unlike the Kenney kit (faces -Z, 180).</summary>
    public class BlenderModelAxesTests
    {
        private static readonly GridPoint[] Facings =
        {
            new GridPoint(0f, 1f), new GridPoint(0f, -1f), new GridPoint(1f, 0f), new GridPoint(-1f, 0f),
        };

        private static GridPoint Rotate(GridPoint local, float yawDegrees)
        {
            var r = yawDegrees * (float)System.Math.PI / 180f;
            var sin = (float)System.Math.Sin(r);
            var cos = (float)System.Math.Cos(r);
            // Unity yaw is clockwise from above: local +Z maps to (sin, cos).
            return new GridPoint(local.X * cos + local.Z * sin, -local.X * sin + local.Z * cos);
        }

        private static void AssertSame(GridPoint expected, GridPoint actual)
        {
            Assert.AreEqual(expected.X, actual.X, 0.001f);
            Assert.AreEqual(expected.Z, actual.Z, 0.001f);
        }

        [Test]
        public void BlenderFrontIsModelLocalPlusZ()
        {
            var front = BlenderModelAxes.BlenderToModelLocal(new HouseAttachPoint(0f, -1f));
            AssertSame(new GridPoint(0f, 1f), front);
        }

        [Test]
        public void BlenderPlusXIsModelLocalMinusX()
        {
            AssertSame(new GridPoint(-2f, 0f), BlenderModelAxes.BlenderToModelLocal(new HouseAttachPoint(2f, 0f)));
        }

        [Test]
        public void BlenderHousesNeedNoYawCorrection()
        {
            Assert.AreEqual(0f, BlenderModelAxes.YawOffsetDegrees);
        }

        [Test]
        public void KenneyFrontFacesTheStreetAtItsYaw()
        {
            foreach (var facing in Facings)
                AssertSame(facing, Rotate(new GridPoint(0f, -1f), HousePlacement.ModelYawDegrees(facing)));
        }

        [Test]
        public void EveryBaseFrontFacesTheStreetAtItsYaw()
        {
            foreach (var part in HouseBases.All)
            {
                var front = BlenderModelAxes.BlenderToModelLocal(new HouseAttachPoint(0f, part.FrontLineY));
                Assert.Greater(front.Z, 0f, "base " + part.Id + " front line must be on the model-local +Z side");
                var frontDir = new GridPoint(0f, 1f);
                foreach (var facing in Facings)
                    AssertSame(facing, Rotate(frontDir, HousePlacement.ModelYawDegrees(facing, BlenderModelAxes.YawOffsetDegrees)));
            }
        }
    }
}
