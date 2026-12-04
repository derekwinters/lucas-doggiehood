using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.Quests;
using Doggiehood.Core.World;
using Doggiehood.Unity;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #407: upgrading a house must swap its model in the WORLD, not only in
    /// the profile panel. <see cref="HouseUpgradeDirector"/> re-renders the
    /// already-built <see cref="HouseView"/> after a successful
    /// <see cref="GameState.TryUpgradeHouse"/> — destroying the stale view and
    /// rebuilding it through <see cref="WorldBuilder.BuildHouse(Transform, House, HouseLot, GameState)"/>
    /// at the house's new level (mirroring how <see cref="ExpansionDirector"/>
    /// swaps an empty-lot marker for the real house on build) — and re-wires
    /// the fresh view's tap handlers so tap-to-open-profile (#208) and quest
    /// spray routing (#53) keep reaching the rebuilt object. Passing the same
    /// Core <see cref="House"/>/<see cref="HouseLot"/> back into BuildHouse
    /// preserves a house's stored base and scheme (#1110/#1111) and a vacant
    /// house's greyscale (#58) for free.
    /// </summary>
    public class HouseUpgradeDirectorTests
    {
        private const string BundledFontPath = "Assets/UI/Fonts/Resources/DejaVuSans.ttf";

        /// <summary>#1111: how far a drawn model's renderer bounds may sit from its
        /// site's outline (the glb extents equal bounds_finished to the centimetre).</summary>
        private const float DrawnBoundsTolerance = 0.05f;

        /// <summary>One 8-bit colour step, as HouseSchemePainterTests allows.</summary>
        private const float ColourTolerance = 1f / 255f;

        private GameState state;
        private GameObject worldRoot;
        private GameObject directorHost;
        private GameObject canvasHost;
        private HouseUpgradeDirector director;

        [SetUp]
        public void SetUp()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            state = GameState.CreateNew();
        }

        [TearDown]
        public void Cleanup()
        {
            WorldBuilder.ForcePrimitiveFallback = false;
            if (worldRoot != null)
            {
                Object.DestroyImmediate(worldRoot);
            }

            if (canvasHost != null)
            {
                Object.DestroyImmediate(canvasHost);
            }
        }

        private void BuildWorldAndDirector(System.Action<HouseView> onRebuilt = null)
        {
            worldRoot = WorldBuilder.Build(state);
            directorHost = new GameObject("house-upgrade-director-host");
            directorHost.transform.SetParent(worldRoot.transform);
            director = directorHost.AddComponent<HouseUpgradeDirector>();
            director.Init(state, worldRoot.transform, onRebuilt ?? (_ => { }));
        }

        private HouseView HouseViewFor(int houseId)
        {
            return worldRoot.GetComponentsInChildren<HouseView>().SingleOrDefault(h => h.HouseId == houseId);
        }

        private static void OpenProfileFor(HouseProfileOverlay overlay, GameState state, int houseId)
        {
            var house = state.Houses.FirstOrDefault(h => h.Id == houseId);
            if (house == null)
            {
                return;
            }

            var residents = state.Dogs.Where(d => d.HouseId == houseId).ToList();
            overlay.Open(house, residents);
        }

        [Test]
        public void SuccessfulUpgrade_DestroysTheStaleHouseView_AndRebuildsItThroughBuildHouse()
        {
            BuildWorldAndDirector();
            var houseId = state.Houses[0].Id;
            var original = HouseViewFor(houseId);
            Assert.That(original, Is.Not.Null, "the starter house has a HouseView at build time");

            state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(2));
            Assert.That(state.TryUpgradeHouse(houseId), Is.True, "the house upgrades one level in Core");

            var rebuilt = director.RefreshHouse(houseId);

            Assert.That(original == null, Is.True, "the stale HouseView is destroyed on rebuild");
            Assert.That(rebuilt, Is.Not.Null, "a fresh HouseView is built for the upgraded house");
            Assert.That(rebuilt.HouseId, Is.EqualTo(houseId));
            Assert.That(HouseViewFor(houseId), Is.SameAs(rebuilt),
                "exactly one fresh HouseView for that id remains, under the world root");
        }

        [Test]
        public void UpgradedStarterHouse_RebuildsWithItsSameBaseModel()
        {
            // #407 swapped in the next Kenney ladder rung. Since #1111 every level
            // draws the house's stored base (base-NN-level1); the pieces an upgrade
            // adds draw beside it (#783). The rebuild keeps the same base model.
            BuildWorldAndDirector();
            var house = state.Houses[0];

            state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(2));
            state.TryUpgradeHouse(house.Id); // level 1 -> 2

            var rebuilt = director.RefreshHouse(house.Id);

            var expectedModel = HouseBases.Get(house.BaseId).FinishedModelName;
            var sourceMeshes = Resources.Load<GameObject>(expectedModel)
                .GetComponentsInChildren<MeshFilter>().Select(mf => mf.sharedMesh)
                .Where(m => m != null).ToList();

            var model = rebuilt.transform.Find(WorldBuilder.HouseModelChildName);
            Assert.That(model, Is.Not.Null, "the rebuilt starter house renders its model");
            var houseMeshes = model.GetComponentsInChildren<MeshFilter>()
                .Select(mf => mf.sharedMesh).Where(m => m != null).ToList();
            Assert.That(houseMeshes, Is.Not.Empty, "the rebuilt house renders a mesh");
            Assert.That(houseMeshes, Is.SubsetOf(sourceMeshes),
                $"the rebuilt starter house still renders {expectedModel}");
        }

        [Test]
        public void AfterUpgrade_TheRebuiltHouse_AndItsWalkway_StayExactlyWhereTheyWere()
        {
            // #454 moved an upgraded Kenney mesh to its level's pivot and re-ran
            // the walkway to that level's door. Since #1111 nothing moves when a
            // level is added: the rebuilt house stands at its site's pivot and the
            // walkway still starts at the base's door, exactly as before.
            BuildWorldAndDirector();
            var house = state.Houses.Single(h => h.Id == 1);
            var lot = state.GetHouseLot(house.Id);
            var before = HouseViewFor(house.Id).transform.position;
            Assert.That(state.WalkNetwork.TryGetFrontWalkway(house.Id, out var walkwayBefore), Is.True);

            state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(2));
            Assert.That(state.TryUpgradeHouse(house.Id), Is.True);
            Assert.That(house.Level, Is.EqualTo(2));

            var rebuilt = director.RefreshHouse(house.Id);

            var site = HouseSite.For(lot, state);
            Assert.That(rebuilt.transform.position.x, Is.EqualTo(before.x).Within(0.001f), "the house did not move (X)");
            Assert.That(rebuilt.transform.position.z, Is.EqualTo(before.z).Within(0.001f), "the house did not move (Z)");
            Assert.That(rebuilt.transform.position.x, Is.EqualTo(site.Position.X).Within(0.001f), "at its site (X)");
            Assert.That(rebuilt.transform.position.z, Is.EqualTo(site.Position.Z).Within(0.001f), "at its site (Z)");

            Assert.That(state.WalkNetwork.TryGetFrontWalkway(house.Id, out var walkway), Is.True);
            Assert.That(walkway.A, Is.EqualTo(walkwayBefore.A), "the walkway still starts at the same door");
            Assert.That(walkway.A.X, Is.EqualTo(site.FrontDoor.X).Within(0.001f), "the door is the base's (X)");
            Assert.That(walkway.A.Z, Is.EqualTo(site.FrontDoor.Z).Within(0.001f), "the door is the base's (Z)");

            // The rebuilt walkway visual container exists for the house.
            Assert.That(worldRoot.transform.Find(WorldBuilder.WalkwayNamePrefix + house.Id), Is.Not.Null,
                "the walkway visual is re-rendered for the upgraded house");
        }

        [Test]
        public void AfterUpgrade_TheRebuiltHouse_IsDrawnOnItsSitesOutline_InsideItsQuadrant()
        {
            // #462 acceptance bar, verified end-to-end through the rebuild: after
            // RefreshHouse the rebuilt house — measured from its ACTUAL rendered
            // model — stays inside its lot's QuadrantBounds ("leveling never
            // resizes or moves the lot"). Since #1111 it is drawn on its site's
            // outline (the base's finished bounds) at every level, so an upgrade
            // leaves the drawn footprint unchanged.
            BuildWorldAndDirector();
            var house = state.Houses.Single(h => h.Id == 1);
            var lot = state.GetHouseLot(house.Id);

            state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(2));
            Assert.That(state.TryUpgradeHouse(house.Id), Is.True);
            Assert.That(house.Level, Is.EqualTo(2));

            var rebuilt = director.RefreshHouse(house.Id);

            var renderers = rebuilt.transform.Find(WorldBuilder.HouseModelChildName).GetComponentsInChildren<Renderer>();
            Assert.That(renderers, Is.Not.Empty, "the rebuilt house renders");
            var drawnBounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                drawnBounds.Encapsulate(renderer.bounds);
            }

            var drawn = new LotRect(drawnBounds.min.x, drawnBounds.max.x, drawnBounds.min.z, drawnBounds.max.z);
            var bounds = LotBounds.QuadrantBounds(lot);
            Assert.That(bounds.Contains(drawn), Is.True,
                $"the rebuilt house [{drawn.MinX}..{drawn.MaxX}]x[{drawn.MinZ}..{drawn.MaxZ}] " +
                $"must stay inside its lot quadrant bounds " +
                $"[{bounds.MinX}..{bounds.MaxX}]x[{bounds.MinZ}..{bounds.MaxZ}]");

            var outline = HouseSite.For(lot, state).DrawnOutline;
            Assert.That(drawn.MinX, Is.EqualTo(outline.MinX).Within(DrawnBoundsTolerance));
            Assert.That(drawn.MaxX, Is.EqualTo(outline.MaxX).Within(DrawnBoundsTolerance));
            Assert.That(drawn.MinZ, Is.EqualTo(outline.MinZ).Within(DrawnBoundsTolerance));
            Assert.That(drawn.MaxZ, Is.EqualTo(outline.MaxZ).Within(DrawnBoundsTolerance));
        }

        [Test]
        public void UpgradedZoneHouse_RebuildsWithItsStoredBase_AndKeepsItsScheme()
        {
            // An OCCUPIED zone-built house (RestoreBuiltHouse lets a test create
            // it occupied) so its colour scheme — not the vacancy grey — is the
            // thing that must survive the rebuild. #1111: its look is its stored
            // base and scheme (#1110), no longer the rolled ladder and palette tint.
            state.Wallet.Deposit(1000);
            state.SetTargetMap(FrontierEditModeWorld.LoadTargetMap());
            Assert.That(state.TryUnlockTile(FrontierEditModeWorld.FirstTile), Is.True);
            BuildWorldAndDirector();

            var zoneHouseId = worldRoot.GetComponentsInChildren<EmptyLotView>().First().HouseId;
            var design = HouseDesignAssignment.For(zoneHouseId);
            state.RestoreBuiltHouse(zoneHouseId, House.InitialLevel, isVacant: false,
                HouseVariantAssignment.ForHouse(zoneHouseId));
            state.RestoreHouseDesign(zoneHouseId, design.BaseId, design.SchemeId);
            var house = state.Houses.Single(h => h.Id == zoneHouseId);
            WorldBuilder.BuildHouse(worldRoot.transform, house, state.GetHouseLot(zoneHouseId), state);

            state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(2));
            Assert.That(state.TryUpgradeHouse(zoneHouseId), Is.True);

            var rebuilt = director.RefreshHouse(zoneHouseId);

            var expectedModel = HouseBases.Get(design.BaseId).FinishedModelName;
            var sourceMeshes = Resources.Load<GameObject>(expectedModel)
                .GetComponentsInChildren<MeshFilter>().Select(mf => mf.sharedMesh)
                .Where(m => m != null).ToList();

            var model = rebuilt.transform.Find(WorldBuilder.HouseModelChildName);
            Assert.That(model, Is.Not.Null, "the rebuilt zone house renders its base model");
            var houseMeshes = model.GetComponentsInChildren<MeshFilter>()
                .Select(mf => mf.sharedMesh).Where(m => m != null).ToList();
            Assert.That(houseMeshes, Is.SubsetOf(sourceMeshes),
                $"the rebuild keeps base {design.BaseId} ({expectedModel})");

            var scheme = HouseSchemePainter.Schemes.Get(design.SchemeId);
            var painted = 0;
            foreach (var material in model.GetComponentsInChildren<Renderer>()
                         .SelectMany(r => r.sharedMaterials).Where(m => m != null))
            {
                if (!scheme.TryGetMaterialHex(material.name, out var hex))
                {
                    continue;
                }

                var expected = CoreColors.FromHex(hex);
                foreach (var property in HouseSchemePainter.ColourProperties.Where(p => material.HasProperty(p)))
                {
                    var color = material.GetColor(property);
                    Assert.That(color.r, Is.EqualTo(expected.r).Within(ColourTolerance), $"{material.name} R keeps the scheme");
                    Assert.That(color.g, Is.EqualTo(expected.g).Within(ColourTolerance), $"{material.name} G keeps the scheme");
                    Assert.That(color.b, Is.EqualTo(expected.b).Within(ColourTolerance), $"{material.name} B keeps the scheme");
                    painted++;
                }
            }

            Assert.That(painted, Is.GreaterThan(0), "the rebuilt zone house is painted in its scheme");
        }

        [Test]
        public void UpgradedVacantZoneHouse_RebuildKeepsItsFraming()
        {
            state.Wallet.Deposit(1000);
            state.SetTargetMap(FrontierEditModeWorld.LoadTargetMap());
            Assert.That(state.TryUnlockTile(FrontierEditModeWorld.FirstTile), Is.True);
            BuildWorldAndDirector();

            var zoneHouseId = worldRoot.GetComponentsInChildren<EmptyLotView>().First().HouseId;
            var variant = HouseVariantAssignment.ForHouse(zoneHouseId);
            state.RestoreBuiltHouse(zoneHouseId, House.InitialLevel, isVacant: true, variant);
            var house = state.Houses.Single(h => h.Id == zoneHouseId);
            WorldBuilder.BuildHouse(worldRoot.transform, house, state.GetHouseLot(zoneHouseId), state);

            state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(2));
            Assert.That(state.TryUpgradeHouse(zoneHouseId), Is.True);

            var rebuilt = director.RefreshHouse(zoneHouseId);

            // #609: an upgrade does not move anyone in, so the rebuilt house is
            // still its base's framing model.
            var framing = Resources.Load<GameObject>(HouseBases.Get(house.BaseId).FramingModelName);
            Assert.That(framing, Is.Not.Null);
            var model = rebuilt.transform.Find(WorldBuilder.HouseModelChildName);
            Assert.That(model, Is.Not.Null);
            var drawnMeshes = model.GetComponentsInChildren<MeshFilter>()
                .Select(f => f.sharedMesh).Where(m => m != null).ToList();
            Assert.That(drawnMeshes, Is.Not.Empty, "the rebuilt vacant house draws a mesh");
            Assert.That(drawnMeshes, Is.SubsetOf(framing.GetComponentsInChildren<MeshFilter>()
                    .Select(f => f.sharedMesh).Where(m => m != null).ToList()),
                "the rebuilt vacant house still draws its framing");
        }

        [Test]
        public void InstallingAPiece_RebuildsThatHouseViewWithThePiece_WithoutAFullWorldRebuild()
        {
            // #783 (the #407 lesson): a Core upgrade does not redraw the world on its
            // own. RefreshHouse redraws the upgraded house with its new garage, and
            // leaves the rest of the world (every other house, the roads) as it was.
            BuildWorldAndDirector();
            var house = state.Houses[0];
            var others = worldRoot.GetComponentsInChildren<HouseView>().Where(v => v.HouseId != house.Id).ToList();
            Assert.That(others, Is.Not.Empty, "sanity: the world holds other houses");
            var otherChildren = worldRoot.transform.Cast<Transform>()
                .Where(t => t.GetComponent<HouseView>() == null || t.GetComponent<HouseView>().HouseId != house.Id)
                .Where(t => !t.name.StartsWith(WorldBuilder.WalkwayNamePrefix + house.Id)
                    && !t.name.StartsWith(WorldBuilder.FenceNamePrefix))
                .ToList();

            state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(2));
            Assert.That(state.TryUpgradeHouse(house.Id), Is.True, "the garage is installed in Core");
            var rebuilt = director.RefreshHouse(house.Id);

            var garageName = HousePieces.Get(house.BaseId, HousePieceType.Garage).ModelName;
            var pieces = rebuilt.transform.Find(WorldBuilder.HousePiecesChildName);
            Assert.That(pieces, Is.Not.Null, "the rebuilt house draws its pieces");
            Assert.That(pieces.Find(garageName), Is.Not.Null, $"the rebuilt house draws {garageName}");
            foreach (var other in others)
            {
                Assert.That(other != null, Is.True, $"house {other.HouseId}'s view is not rebuilt");
                Assert.That(other.transform.Find(WorldBuilder.HousePiecesChildName), Is.Null,
                    $"house {other.HouseId} gains no piece");
            }

            foreach (var child in otherChildren)
            {
                Assert.That(child != null, Is.True, "the rest of the world is not rebuilt");
            }
        }

        [Test]
        public void SuccessfulUpgrade_RebuildsTheFenceContainer_SoTerminationPointsRenderImmediately()
        {
            // #460: the backyard fence connectors are sized to the house's
            // CURRENT level's footprint, so after an upgrade the fence must be
            // rebuilt for the corrected termination points to render immediately
            // rather than only at the next full world build. Force fences visible
            // (they are hidden by default) so a container exists to observe, and
            // upgrade house 1.
            // #907: a fence only shows on a house with a garage, so house 1 starts
            // at the garage level and the observed upgrade is the next rung.
            var original = WorldBuilder.ForceFencesVisible;
            try
            {
                WorldBuilder.ForceFencesVisible = true;
                const int houseId = 1;
                var garageLevel = HousePieces.LevelAddingPiece(HousePieceType.Garage);
                state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(garageLevel));
                Assert.That(state.TryUpgradeHouse(houseId), Is.True, "house 1 gets its garage");
                BuildWorldAndDirector();

                var staleFence = worldRoot.transform.Find(WorldBuilder.FenceNamePrefix + houseId);
                Assert.That(staleFence, Is.Not.Null,
                    "the forced-visible fence container renders at world-build time");

                state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(garageLevel + 1));
                Assert.That(state.TryUpgradeHouse(houseId), Is.True, "house 1 upgrades one level");

                director.RefreshHouse(houseId);

                Assert.That(staleFence == null, Is.True,
                    "the stale fence container is destroyed as part of the upgrade rebuild");
                var rebuiltFence = worldRoot.transform.Find(WorldBuilder.FenceNamePrefix + houseId);
                Assert.That(rebuiltFence, Is.Not.Null,
                    "a fresh fence container is rebuilt after the upgrade so termination points move");
            }
            finally
            {
                WorldBuilder.ForceFencesVisible = original;
            }
        }

        [Test]
        public void AfterUpgrade_TheRebuiltHouseTap_StillOpensTheProfile_AndStillReachesQuestSpray()
        {
            // The re-wiring guarantee (triage's core wrinkle): a HouseView's two
            // tap outcomes are subscribed by two independent one-time loops —
            // WorldBootstrap's profile-open loop and QuestDirector's spray loop.
            // A naive destroy-and-rebuild would produce a fresh view neither
            // loop has seen, silently breaking both on that house after an
            // upgrade. The fix re-subscribes both.
            //
            // #670: the two are now mutually exclusive per tap — while a house
            // has bugs, tapping it sprays and its profile is unreachable. So the
            // re-wiring is proved across two taps rather than one: the first
            // sprays the rebuilt house, and only once it's clear does the next
            // tap open its profile.
            AssetDatabase.ImportAsset(BundledFontPath, ImportAssetOptions.ForceSynchronousImport);

            worldRoot = WorldBuilder.Build(state);
            DogSpawner.SpawnDogs(state, worldRoot.transform);

            var questHost = new GameObject("quest-director");
            questHost.transform.SetParent(worldRoot.transform);
            var questDirector = questHost.AddComponent<QuestDirector>();
            questDirector.Init(state, worldRoot.transform);

            canvasHost = new GameObject("ui-canvas", typeof(Canvas));
            canvasHost.AddComponent<UiCanvas>().Configure();
            var overlayHost = new GameObject("house-profile-overlay");
            overlayHost.transform.SetParent(canvasHost.transform, false);
            var overlay = overlayHost.AddComponent<HouseProfileOverlay>();
            overlay.Init();

            directorHost = new GameObject("house-upgrade-director");
            directorHost.transform.SetParent(worldRoot.transform);
            director = directorHost.AddComponent<HouseUpgradeDirector>();
            director.Init(state, worldRoot.transform, view =>
            {
                var rewiredId = view.HouseId;
                view.ProfileRequested += () => OpenProfileFor(overlay, state, rewiredId);
                questDirector.WireHouses();
            });

            // Initial profile-tap subscription — mirrors WorldBootstrap's loop.
            foreach (var view in worldRoot.GetComponentsInChildren<HouseView>())
            {
                var initialId = view.HouseId;
                view.ProfileRequested += () => OpenProfileFor(overlay, state, initialId);
            }

            overlay.ConfigureUpgrade(
                () => state.Wallet.Coins,
                houseId =>
                {
                    if (!state.TryUpgradeHouse(houseId))
                    {
                        return false;
                    }

                    director.RefreshHouse(houseId);
                    return true;
                });

            // A bug quest on the house makes the spray observable.
            var dog = state.Dogs.First();
            var targetHouseId = dog.HouseId;
            var house = state.Houses.Single(h => h.Id == targetHouseId);
            var quest = state.Quests.GiveQuestTo(dog, QuestType.PestControl, new System.Random(5));
            Assert.That(state.Quests.Accept(quest), Is.True);
            questDirector.OnQuestAccepted(quest);
            Assert.That(Object.FindObjectsByType<BugSwarmView>(FindObjectsSortMode.None).Any(s => s.HouseId == targetHouseId),
                Is.True, "the bugged house shows a swarm");

            // Upgrade through the overlay: direct spend + world re-render + re-wire.
            state.Wallet.Deposit(HouseUpgradeNumbers.CostToReach(2));
            overlay.Open(house, state.Dogs.Where(d => d.HouseId == targetHouseId).ToList());
            overlay.UpgradeButton.onClick.Invoke();
            Assert.That(house.Level, Is.EqualTo(2), "the house upgraded one level via the overlay");

            overlay.Close();
            Assert.That(overlay.IsOpen, Is.False);

            // Tap 1 on the REBUILT house: it still has bugs, so it sprays — and
            // #670 says it must NOT also open the profile.
            var rebuilt = worldRoot.GetComponentsInChildren<HouseView>().Single(h => h.HouseId == targetHouseId);
            var payoutBefore = state.Wallet.Coins;
            rebuilt.OnTapped();

            Assert.That(quest.Status, Is.EqualTo(QuestStatus.Completed),
                "quest spray still reaches the rebuilt HouseView after an upgrade (#53)");
            Assert.That(state.Wallet.Coins, Is.EqualTo(payoutBefore + Doggiehood.Core.Economy.EconomyNumbers.QuestPayout),
                "the spray completion pays the flat quest payout");
            Assert.That(Object.FindObjectsByType<BugSwarmView>(FindObjectsSortMode.None).Any(s => s.HouseId == targetHouseId),
                Is.False, "the swarm is cleared once the rebuilt house is sprayed");
            Assert.That(overlay.IsOpen, Is.False,
                "#670: the spraying tap does not also open the profile over the top of it");

            // Tap 2, now that the house is clear: the profile subscriber is
            // re-wired too and opens the right house.
            rebuilt.OnTapped();

            Assert.That(overlay.IsOpen, Is.True,
                "tap-to-open-profile still reaches the rebuilt HouseView after an upgrade (#208)");
            Assert.That(overlay.CurrentHouse, Is.SameAs(house), "and it opens the right house");
        }
    }
}
