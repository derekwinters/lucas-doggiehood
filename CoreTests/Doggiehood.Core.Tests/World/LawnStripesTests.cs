using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>
    /// #808: the lawn's mow-stripe settings, one per lot (dh_mow_stripes.py). The lawn shader
    /// draws them from each lot's lawn rectangle, stripe direction, width and strength. The
    /// mowing chore (#820) is what turns them on: until then every lot is exactly unmowed.
    /// </summary>
    public class LawnStripesTests
    {
        private const double Tolerance = 1e-9;
        private const double DiagonalComponent = 0.7071067811865476;

        /// <summary>A lot's lawn rectangle, [0, 20] x [0, 30], whose house faces the street at
        /// -Z: the back of the lot is +Z and, seen from the street, +X is to the right. That is
        /// dh_mow_stripes.LotFrame.from_rect(0, 20, 0, 30), so its numbers match the Python's.</summary>
        private static readonly LotRect Lawn = new LotRect(0f, 20f, 0f, 30f);
        private static readonly GridPoint FacingSouth = new GridPoint(0f, -1f);

        private static IEnumerable<HouseLot> AllLots(GameState state) =>
            state.Map.Tiles.Select(t => t.Key).SelectMany(c => LawnStripes.LotsOn(state, c));

        [Test]
        public void EveryLotsStripeStrength_IsZeroByDefault()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked();
            var lots = AllLots(state).ToList();
            Assert.That(lots.Count, Is.GreaterThan(NeighborhoodLayout.HouseLots.Count), "the unlocked tile's lots too");
            foreach (var lot in lots)
            {
                Assert.That(state.MowStripesFor(lot.HouseId).Strength, Is.EqualTo(0.0), $"lot {lot.HouseId}");
            }

            foreach (var tile in state.Map.Tiles.Select(t => t.Key))
            {
                foreach (var stripes in LawnStripes.ForTile(state, tile))
                {
                    Assert.That(stripes.Strength, Is.EqualTo(0.0), $"tile {tile}");
                }
            }
        }

        [Test]
        public void AnUnmowedLot_LeavesTheLawnExactlyAsItIs()
        {
            foreach (MowPattern pattern in Enum.GetValues(typeof(MowPattern)))
            {
                var stripes = LawnStripeLot.For(Lawn, FacingSouth, new LotMowStripes(0.0, pattern));
                for (var x = -2.0; x <= 22.0; x += 0.37)
                {
                    for (var z = -2.0; z <= 32.0; z += 0.41)
                    {
                        Assert.That(stripes.Multiplier(x, z), Is.EqualTo((1.0, 1.0, 1.0)), $"{pattern} at {x},{z}");
                    }
                }
            }
        }

        [Test]
        public void EachPattern_RunsTheGroundSetsStripeDirection()
        {
            // dh_mow_stripes.stripe_normal(LotFrame.from_rect(0, 20, 0, 30), pattern).
            var expected = new Dictionary<MowPattern, (double X, double Z)>
            {
                [MowPattern.FrontToBack] = (1.0, 0.0),
                [MowPattern.SideToSide] = (0.0, 1.0),
                [MowPattern.DiagonalLeft] = (DiagonalComponent, DiagonalComponent),
                [MowPattern.DiagonalRight] = (DiagonalComponent, -DiagonalComponent),
            };
            foreach (var pair in expected)
            {
                var stripes = LawnStripeLot.For(Lawn, FacingSouth, new LotMowStripes(1.0, pair.Key));
                Assert.That(stripes.NormalX, Is.EqualTo(pair.Value.X).Within(Tolerance), pair.Key.ToString());
                Assert.That(stripes.NormalZ, Is.EqualTo(pair.Value.Z).Within(Tolerance), pair.Key.ToString());
            }
        }

        [Test]
        public void TheStripeDirection_TurnsWithTheHousesFacing()
        {
            // Facing east (+X): the back of the lot is -X and, seen from the street, +Z is right.
            var stripes = LawnStripeLot.For(Lawn, new GridPoint(1f, 0f), new LotMowStripes(1.0, MowPattern.FrontToBack));
            Assert.That(stripes.NormalX, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(stripes.NormalZ, Is.EqualTo(1.0).Within(Tolerance), "front-to-back stripes still run street to back");
        }

        [Test]
        public void AFullStrengthLot_MatchesTheGroundSetsMultiplier()
        {
            // dh_mow_stripes.multiplier(frame, 3.3, 7.1, 1.0, pattern): a dark stripe, except
            // diagonal-left, which puts a light one there.
            var dark = (0.8875, 0.9025, 0.835);
            var light = (1.1125, 1.0975, 1.165);
            var expected = new Dictionary<MowPattern, (double, double, double)>
            {
                [MowPattern.FrontToBack] = dark,
                [MowPattern.SideToSide] = dark,
                [MowPattern.DiagonalLeft] = light,
                [MowPattern.DiagonalRight] = dark,
            };
            foreach (var pair in expected)
            {
                var stripes = LawnStripeLot.For(Lawn, FacingSouth, new LotMowStripes(1.0, pair.Key));
                var (r, g, b) = stripes.Multiplier(3.3, 7.1);
                Assert.That(r, Is.EqualTo(pair.Value.Item1).Within(Tolerance), pair.Key.ToString());
                Assert.That(g, Is.EqualTo(pair.Value.Item2).Within(Tolerance), pair.Key.ToString());
                Assert.That(b, Is.EqualTo(pair.Value.Item3).Within(Tolerance), pair.Key.ToString());
            }
        }

        [Test]
        public void Stripes_NeverReachPastTheLotsLawn()
        {
            var stripes = LawnStripeLot.For(Lawn, FacingSouth, new LotMowStripes(1.0, MowPattern.DiagonalLeft));
            foreach (var (x, z) in new[] { (-0.01, 15.0), (20.01, 15.0), (10.0, -0.01), (10.0, 30.01), (-5.0, -5.0) })
            {
                Assert.That(stripes.Multiplier(x, z), Is.EqualTo((1.0, 1.0, 1.0)), $"outside at {x},{z}");
            }
        }

        [Test]
        public void TheStrength_StaysBetweenZeroAndOne()
        {
            Assert.That(new LotMowStripes(-0.5, MowPattern.FrontToBack).Strength, Is.EqualTo(0.0));
            Assert.That(new LotMowStripes(1.5, MowPattern.FrontToBack).Strength, Is.EqualTo(1.0));
            Assert.That(LotMowStripes.Unmowed.Strength, Is.EqualTo(0.0));
        }

        [Test]
        public void ATile_CarriesOneStripeSettingPerLot_OnItsLawnRectangle()
        {
            var state = FrontierTestWorld.WithFirstTileUnlocked();
            foreach (var tile in state.Map.Tiles.Select(t => t.Key))
            {
                var lots = LawnStripes.LotsOn(state, tile);
                var stripes = LawnStripes.ForTile(state, tile);
                Assert.That(stripes, Has.Count.EqualTo(lots.Count), $"tile {tile}");
                Assert.That(stripes.Count, Is.LessThanOrEqualTo(LawnStripes.MaxLotsPerTile));
                foreach (var (lot, setting) in lots.Zip(stripes, (l, s) => (l, s)))
                {
                    var lawn = LotBounds.ClearRoadCorridors(LotBounds.QuadrantBounds(lot),
                        LotBounds.RoadsFor(lot, state.Map.GetTileAt(tile)));
                    Assert.That(setting.CentreX, Is.EqualTo(lawn.Center.X).Within(Tolerance));
                    Assert.That(setting.CentreZ, Is.EqualTo(lawn.Center.Z).Within(Tolerance));
                    Assert.That(setting.HalfX, Is.EqualTo(lawn.Width / 2.0).Within(Tolerance));
                    Assert.That(setting.HalfZ, Is.EqualTo(lawn.Depth / 2.0).Within(Tolerance));
                    Assert.That(setting.Width, Is.EqualTo(LawnNumbers.StripeWidth));
                }
            }

            Assert.That(LawnStripes.LotsOn(state, new TileCoordinate(0, 0)), Has.Count.EqualTo(NeighborhoodLayout.HouseLots.Count));
            Assert.That(LawnStripes.LotsOn(state, FrontierTestWorld.FirstTile).Select(l => l.HouseId),
                Is.EquivalentTo(FrontierTestWorld.FirstTileLots().Select(l => l.HouseId)));
        }
    }

    /// <summary>#808: the lawn's textures come from the staged ground export and resolve beside it.</summary>
    public class LawnArtTests
    {
        private const string Resources = "Assets/Art/World/ground/Resources";

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets")))
            {
                dir = dir.Parent;
            }

            Assert.IsNotNull(dir, "Assets/ not found above the test binaries");
            return dir.FullName;
        }

        [Test]
        public void TheMaterialModel_IsTheStagedGroundExport_WithTheLawnAtlas()
        {
            var path = Path.Combine(RepoRoot(), Resources, LawnArt.MaterialModelResource + ".gltf");
            Assert.That(File.Exists(path), Is.True, path);
            var gltf = JsonDocument.Parse(File.ReadAllText(path)).RootElement;
            var materials = gltf.GetProperty("materials");
            Assert.That(materials.GetArrayLength(), Is.EqualTo(1));
            Assert.That(materials[0].GetProperty("name").GetString(), Is.EqualTo(LawnArt.MaterialName));
            var names = new List<string>();
            foreach (var image in gltf.GetProperty("images").EnumerateArray())
            {
                var texture = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path), image.GetProperty("uri").GetString()));
                Assert.That(File.Exists(texture), Is.True, texture);
                names.Add(Path.GetFileNameWithoutExtension(texture));
            }

            Assert.That(names, Is.EquivalentTo(new[] { LawnArt.ColorTextureName, LawnArt.NormalTextureName }));
        }

        [Test]
        public void TheMacroTint_IsStagedBesideIt()
        {
            var path = Path.Combine(RepoRoot(), Resources, LawnArt.MacroTextureResource + ".png");
            Assert.That(File.Exists(path), Is.True, path);
        }

        [Test]
        public void TheLawnShader_IsInAResourcesFolder()
        {
            var shaders = Directory.GetFiles(Path.Combine(RepoRoot(), "Assets"), LawnArt.ShaderResource + ".shader",
                SearchOption.AllDirectories);
            Assert.That(shaders, Has.Length.EqualTo(1));
            Assert.That(Path.GetFileName(Path.GetDirectoryName(shaders[0])), Is.EqualTo("Resources"),
                "the build includes it and the world loads it by name");
            Assert.That(File.ReadAllText(shaders[0]), Does.StartWith("Shader \"" + LawnArt.ShaderName + "\""));
        }
    }
}
