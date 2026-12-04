using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Doggiehood.Core.Art;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Economy;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>#928: a lost toy or ball shows its approved Blender model (toy
    /// #332, five designs; ball #333, six colours), and which design or colour
    /// is picked per dog: each dog has one toy design and one ball colour,
    /// kept for good (Derek, 2026-12-03, on #928). Every model is checked
    /// against the committed exports, so a re-export that renames a design or
    /// drops a texture fails here.</summary>
    public class PlayItemModelsTests
    {
        private static readonly string[] ToyDesigns = { "disc", "chew_cone", "hotdog", "rubber_chicken", "rope_knot" };
        private static readonly string[] BallColours = { "blue", "orange", "red", "magenta", "purple", "navy" };

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        private static JsonElement Gltf(string assetPath) =>
            JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), assetPath))).RootElement;

        private static IEnumerable<string> EveryDogName() =>
            NamePool.Names.Concat(EasterEggDogs.ReservedNames).Concat(DogRoster.CreateStartingDogs().Select(d => d.Name));

        [Test]
        public void ToyAndBall_AreCatalogItems_NamedByConstant()
        {
            Assert.That(ItemCatalog.ToyItemName, Is.EqualTo("toy"));
            Assert.That(ItemCatalog.BallItemName, Is.EqualTo("ball"));
            Assert.That(ItemCatalog.Get(ItemCatalog.ToyItemName).IsEligibleFor(ItemEligibility.Lost), Is.True);
            Assert.That(ItemCatalog.Get(ItemCatalog.BallItemName).IsEligibleFor(ItemEligibility.Lost), Is.True);
        }

        [Test]
        public void ToyAndBall_MapToTheirModels_ByItemCatalogName()
        {
            foreach (var dogName in EveryDogName())
            {
                Assert.That(PlayItemModels.ModelFor(ItemCatalog.ToyItemName, dogName),
                    Is.SameAs(PlayItemModels.ToyDesignOf(dogName)), dogName);
                Assert.That(PlayItemModels.ModelFor(ItemCatalog.BallItemName, dogName),
                    Is.SameAs(PlayItemModels.BallColourOf(dogName)), dogName);
                Assert.That(PlayItemModels.ToyDesigns, Does.Contain(PlayItemModels.ToyDesignOf(dogName)));
                Assert.That(PlayItemModels.BallColours, Does.Contain(PlayItemModels.BallColourOf(dogName)));
            }

            Assert.That(PlayItemModels.HasModel(ItemCatalog.ToyItemName), Is.True);
            Assert.That(PlayItemModels.HasModel(ItemCatalog.BallItemName), Is.True);
        }

        [Test]
        public void AnyOtherSubject_MapsToNone()
        {
            var others = ItemCatalog.Items.Select(i => i.Name)
                .Where(n => n != ItemCatalog.ToyItemName && n != ItemCatalog.BallItemName)
                .Concat(new[] { "not an item", "", null });
            foreach (var itemName in others)
            {
                Assert.That(PlayItemModels.HasModel(itemName), Is.False, itemName ?? "null");
                Assert.That(PlayItemModels.ModelFor(itemName, "Zeus"), Is.Null, itemName ?? "null");
            }

            Assert.That(PlayItemModels.ModelFor(ItemCatalog.PuppyItemName, "Zeus"), Is.Null,
                "the lost puppy is its breed's model (#922), not a play item");
        }

        [Test]
        public void TheDesignsAndColours_AreTheApprovedArt_InTheArtKitsOrder()
        {
            Assert.That(PlayItemModels.ToyDesigns.Select(v => v.Id), Is.EqualTo(ToyDesigns));
            Assert.That(PlayItemModels.ToyDesigns.Select(v => v.ResourcePath),
                Is.EqualTo(ToyDesigns.Select(d => "exports/toy_" + d)));
            Assert.That(PlayItemModels.BallColours.Select(v => v.Id), Is.EqualTo(BallColours));
            Assert.That(PlayItemModels.BallColours.Select(v => v.ResourcePath),
                Is.EqualTo(BallColours.Select(c => "exports/ball_" + c)));
        }

        [Test]
        public void EveryVariantsMaterial_IsItsOwn_SoTheShownModelIdentifiesIt()
        {
            // The game renames the imported node, so a shown model is told
            // apart by its material: no two designs or colours may share it.
            var variants = PlayItemModels.ToyDesigns.Concat(PlayItemModels.BallColours).ToList();
            Assert.That(variants.Select(v => v.MaterialName), Is.Unique);
            foreach (var variant in variants)
            {
                foreach (var other in variants.Where(o => o != variant))
                {
                    var materials = Gltf(other.AssetPath).GetProperty("materials").EnumerateArray()
                        .Select(m => m.GetProperty("name").GetString());
                    Assert.That(materials, Does.Not.Contain(variant.MaterialName),
                        variant.Id + "'s material is not in " + other.AssetPath);
                }
            }
        }

        [Test]
        public void EveryModel_IsCommitted_WithItsNamedNode_AndItsTexturesResolve()
        {
            foreach (var variant in PlayItemModels.ToyDesigns.Concat(PlayItemModels.BallColours))
            {
                Assert.That(variant.AssetPath, Is.EqualTo(
                    "Assets/Art/Items/" + variant.ItemName + "/Resources/" + variant.ResourcePath + ".gltf"));
                var path = Path.Combine(RepoRoot(), variant.AssetPath);
                Assert.That(File.Exists(path), Is.True, variant.AssetPath + " is committed");

                var gltf = Gltf(variant.AssetPath);
                var nodes = gltf.GetProperty("nodes").EnumerateArray().Select(n => n.GetProperty("name").GetString());
                Assert.That(nodes, Is.EqualTo(new[] { variant.NodeName }), variant.AssetPath);
                var materials = gltf.GetProperty("materials").EnumerateArray()
                    .Select(m => m.GetProperty("name").GetString());
                Assert.That(materials, Does.Contain(variant.MaterialName), variant.AssetPath);

                foreach (var uri in UrisOf(gltf, "images").Concat(UrisOf(gltf, "buffers")))
                {
                    var resolved = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path), uri));
                    Assert.That(File.Exists(resolved), Is.True, variant.AssetPath + " -> " + uri);
                }
            }
        }

        [Test]
        public void TheChewBone_IsItsOneApprovedModel_Committed_WithItsTexturesResolving()
        {
            // #929: the chew bone (#923) has one design, copied into its own
            // folder by the export command.
            var bone = PlayItemModels.ChewBone;
            Assert.That(bone.ItemName, Is.EqualTo(ItemCatalog.ChewBoneItemName));
            Assert.That(bone.NodeName, Is.EqualTo("chew_bone"));
            Assert.That(bone.MaterialName, Is.EqualTo("DH_Item_ChewBone"));
            Assert.That(bone.ResourcePath, Is.EqualTo("exports/chew_bone"));
            Assert.That(bone.AssetPath, Is.EqualTo("Assets/Art/Items/chew-bone/Resources/exports/chew_bone.gltf"));

            var path = Path.Combine(RepoRoot(), bone.AssetPath);
            Assert.That(File.Exists(path), Is.True, bone.AssetPath + " is committed");
            var gltf = Gltf(bone.AssetPath);
            Assert.That(gltf.GetProperty("nodes").EnumerateArray().Select(n => n.GetProperty("name").GetString()),
                Is.EqualTo(new[] { bone.NodeName }));
            foreach (var uri in UrisOf(gltf, "images").Concat(UrisOf(gltf, "buffers")))
            {
                Assert.That(File.Exists(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path), uri))), Is.True,
                    bone.AssetPath + " -> " + uri);
            }
        }

        [Test]
        public void ADeliveredToy_ShowsItsOwnersDesignOrColour_AndTheChewBoneItsOneDesign()
        {
            // #929: a delivered toy shows the pick of the dog that asked for it.
            foreach (var dogName in EveryDogName())
            {
                Assert.That(PlayItemModels.DeliveredModelFor(ItemCatalog.ToyItemName, dogName),
                    Is.SameAs(PlayItemModels.ToyDesignOf(dogName)), dogName);
                Assert.That(PlayItemModels.DeliveredModelFor(ItemCatalog.BallItemName, dogName),
                    Is.SameAs(PlayItemModels.BallColourOf(dogName)), dogName);
                Assert.That(PlayItemModels.DeliveredModelFor(ItemCatalog.ChewBoneItemName, dogName),
                    Is.SameAs(PlayItemModels.ChewBone), dogName);
            }

            Assert.That(PlayItemModels.DeliveredModelFor(ItemCatalog.PoolItemName, "Zeus"), Is.Null);
            Assert.That(PlayItemModels.HasModel(ItemCatalog.ChewBoneItemName), Is.False,
                "the chew bone is never lost, so the lost-item lookup is unchanged");
        }

        private static IEnumerable<string> UrisOf(JsonElement gltf, string property) =>
            gltf.TryGetProperty(property, out var list)
                ? list.EnumerateArray().Select(e => e.GetProperty("uri").GetString()).ToArray()
                : Array.Empty<string>();

        [Test]
        public void ADogsPick_IsTheSameEveryTime_AndAcrossVersions()
        {
            // Invariant (#928): a dog's toy design and ball colour never change.
            // They are derived from its name alone, so pinned values guard the
            // derivation itself: changing it would repaint every dog's toys.
            Assert.That(PlayItemModels.ToyDesignOf("Zeus").Id, Is.EqualTo(PlayItemModels.ToyDesignOf("Zeus").Id));
            Assert.That(PlayItemModels.ToyDesignOf("Zeus").Id, Is.EqualTo(PinnedToy("Zeus")));
            Assert.That(PlayItemModels.BallColourOf("Zeus").Id, Is.EqualTo(PinnedBall("Zeus")));
            Assert.That(PlayItemModels.ToyDesignOf("Biscuit").Id, Is.EqualTo(PinnedToy("Biscuit")));
            Assert.That(PlayItemModels.BallColourOf("Biscuit").Id, Is.EqualTo(PinnedBall("Biscuit")));
        }

        // The documented derivation (quest-content.md, How the item renders):
        // the 32-bit FNV-1a hash of the name's UTF-16 code units; the toy is
        // hash mod 5, the ball is (hash / 5) mod 6.
        private static uint Fnv1a(string name)
        {
            var hash = 2166136261u;
            foreach (var c in name)
            {
                hash = unchecked((hash ^ c) * 16777619u);
            }

            return hash;
        }

        private static string PinnedToy(string name) => ToyDesigns[Fnv1a(name) % 5];

        private static string PinnedBall(string name) => BallColours[Fnv1a(name) / 5 % 6];

        [Test]
        public void EveryDesignAndColour_IsSomeDogs()
        {
            var names = EveryDogName().ToList();
            Assert.That(names.Select(n => PlayItemModels.ToyDesignOf(n).Id).Distinct(), Is.EquivalentTo(ToyDesigns));
            Assert.That(names.Select(n => PlayItemModels.BallColourOf(n).Id).Distinct(), Is.EquivalentTo(BallColours));
        }

        [Test]
        public void ADogsPick_SurvivesSaveAndLoad()
        {
            var state = GameState.CreateNew();
            state.AddDog(new Dog("Pepper|Jr", Breed.Beagle, Personality.Excited, 1, false));
            var saved = SaveCodec.Save(state);

            var reloaded = SaveCodec.Load(saved);

            foreach (var dog in state.Dogs)
            {
                var again = reloaded.Dogs.Single(d => d.Name == dog.Name);
                Assert.That(PlayItemModels.ToyDesignOf(again.Name), Is.SameAs(PlayItemModels.ToyDesignOf(dog.Name)));
                Assert.That(PlayItemModels.BallColourOf(again.Name), Is.SameAs(PlayItemModels.BallColourOf(dog.Name)));
            }
        }
    }
}
