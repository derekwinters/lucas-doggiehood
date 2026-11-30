using System.Linq;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#777: the 10-base part catalog, numbers from the "10 bases"
    /// table in docs/specs/world/house-design.md and the attach points in
    /// art-source/blender/bases_stats.json.</summary>
    public class HouseBaseCatalogTests
    {
        private const float Tolerance = 0.001f;

        // baseId -> (width X, depth Y, FRONT_Y)
        private static readonly float[][] SpecTable =
        {
            new[] { 7.5f, 7.0f, -3.5f },
            new[] { 11.4f, 7.2f, -3.6f },
            new[] { 8.4f, 7.0f, -5.3f },
            new[] { 8.6f, 10.0f, -5.0f },
            new[] { 8.4f, 8.0f, -4.0f },
            new[] { 11.0f, 7.8f, -3.9f },
            new[] { 7.2f, 9.0f, -6.5f },
            new[] { 9.6f, 7.6f, -5.2f },
            new[] { 10.4f, 7.4f, -5.7f },
            new[] { 8.0f, 8.6f, -6.3f },
        };

        // baseId -> side (x, y), back (x, y)
        private static readonly float[][] SpecAttach =
        {
            new[] { 3.75f, -0.25f, 0f, 3.5f },
            new[] { 5.7f, -0.15f, 1.95f, 3.6f },
            new[] { 4.2f, -0.25f, 0.45f, 3.5f },
            new[] { 4.3f, 1.25f, 0.55f, 5.0f },
            new[] { 4.2f, 0.25f, 0.45f, 4.0f },
            new[] { 5.5f, 0.15f, 1.75f, 3.9f },
            new[] { 3.6f, 0.75f, -0.15f, 4.5f },
            new[] { 4.8f, 0.05f, 1.05f, 3.8f },
            new[] { 5.2f, -0.05f, 1.45f, 3.7f },
            new[] { 4.0f, 0.55f, 0.25f, 4.3f },
        };

        [Test]
        public void CatalogHasTenBases()
        {
            Assert.AreEqual(10, HouseBases.Count);
            Assert.AreEqual(10, HouseBases.All.Count);
        }

        [Test]
        public void EveryBaseDeclaresFramingAndFinishedModelNames()
        {
            for (int id = 1; id <= HouseBases.Count; id++)
            {
                var part = HouseBases.Get(id);
                Assert.AreEqual(id, part.Id);
                Assert.AreEqual($"base-{id:00}-framing", part.FramingModelName);
                Assert.AreEqual($"base-{id:00}-level1", part.FinishedModelName);
            }
        }

        [Test]
        public void EveryBaseDeclaresItsWallRectangleAndFrontLine()
        {
            for (int id = 1; id <= HouseBases.Count; id++)
            {
                var part = HouseBases.Get(id);
                var row = SpecTable[id - 1];
                Assert.AreEqual(row[0], part.FootprintWidth, Tolerance, $"base {id} width");
                Assert.AreEqual(row[1], part.FootprintDepth, Tolerance, $"base {id} depth");
                Assert.AreEqual(row[2], part.FrontLineY, Tolerance, $"base {id} front line");
            }
        }

        [Test]
        public void EveryBaseDeclaresSideAndBackAttachPoints()
        {
            for (int id = 1; id <= HouseBases.Count; id++)
            {
                var part = HouseBases.Get(id);
                var row = SpecAttach[id - 1];
                Assert.AreEqual(row[0], part.Side.X, Tolerance, $"base {id} side x");
                Assert.AreEqual(row[1], part.Side.Y, Tolerance, $"base {id} side y");
                Assert.AreEqual(row[2], part.Back.X, Tolerance, $"base {id} back x");
                Assert.AreEqual(row[3], part.Back.Y, Tolerance, $"base {id} back y");
            }
        }

        [Test]
        public void AllListsBasesInIdOrder()
        {
            CollectionAssert.AreEqual(Enumerable.Range(1, 10), HouseBases.All.Select(b => b.Id));
        }

        [Test]
        public void UnknownBaseIdIsRejected()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => HouseBases.Get(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => HouseBases.Get(11));
        }
    }
}
