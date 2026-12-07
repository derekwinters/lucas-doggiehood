using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Art;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Onboarding;
using Doggiehood.Core.Quests;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Showcase
{
    /// <summary>
    /// #868, STORE-SHOT-016: the showcase save every store screenshot is staged
    /// from (docs/specs/store-listing.md). One fixed neighborhood holding what
    /// the six shots need: a grown street, finished houses in several colour
    /// schemes, a dog asking for help, a gift on its way, a level-4 patio with
    /// a delivered bed, a parent-and-puppy household that has just moved in,
    /// and an affordable empty zone still to unlock.
    ///
    /// <para>It is built through the game's own rules (unlock, build, upgrade,
    /// move in, quest, accept), never by writing fields directly, so a rule
    /// change that breaks a shot fails a Core test rather than rendering a
    /// wrong picture. <b>Invariant — a staged shot reads no clock and no
    /// unseeded randomness:</b> every random choice draws from one
    /// <see cref="Random"/> seeded with <see cref="Seed"/>, and every stored
    /// time is <see cref="FixedUtc"/>.</para>
    /// </summary>
    public static class ShowcaseSave
    {
        /// <summary>The one seed every random choice in the showcase draws from.</summary>
        public const int Seed = 868;

        /// <summary>The fixed moment the showcase is set at. Never a clock read.</summary>
        public static readonly DateTime FixedUtc = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);

        /// <summary>Coins the showcase starts with: enough for every unlock,
        /// build, upgrade and purchase below, with a gold (affordable) lock left
        /// over for STORE-SHOT-006.</summary>
        public const int StartingCoins = 20000;

        /// <summary>STORE-SHOT-001: finished houses in at least this many
        /// different colour schemes.</summary>
        public const int MinimumDistinctSchemes = 3;

        /// <summary>The dog with the speech bubble (STORE-SHOT-001) whose
        /// conversation is open in STORE-SHOT-002.</summary>
        public const string AskingDogName = "Pepper";

        /// <summary>The dog whose bought gift the truck delivers (STORE-SHOT-003).</summary>
        public const string DeliveryDogName = "Duke";

        /// <summary>The level-4 house whose patio holds the bed (STORE-SHOT-004).</summary>
        public const int PatioHouseId = 2;

        /// <summary>The dog lying on that bed (STORE-SHOT-004).</summary>
        public const string RestingDogName = "Sunny";

        /// <summary>The patio's level: the level that installs the patio.</summary>
        public const int PatioLevel = 4;

        /// <summary>The most quest completions rolled while waiting for the
        /// parent-and-puppy household; reaching it means the move-in rules no
        /// longer produce one from this seed, and the build throws.</summary>
        public const int MaxMoveInRolls = 500;

        /// <summary>A parent-and-puppy household: one adult and one puppy.</summary>
        public const int ParentAndPuppySize = 2;

        public static GameState Build(TileMap targetMap)
        {
            if (targetMap == null) throw new ArgumentNullException(nameof(targetMap));

            var rng = new Random(Seed);
            var state = GameState.CreateNew();
            state.SetTargetMap(targetMap);
            state.RestoreRewardChainStep(OnboardingRewardStep.Done);
            state.MarkOnboardingComplete();
            state.RecordRotationUtc(FixedUtc);
            state.RecordQuestRefreshTimerStart(FixedUtc);
            state.Wallet.Deposit(StartingCoins);

            GrowTheStreet(state);
            BuildThePatio(state, rng);
            MoveInAParentAndPuppy(state, rng);
            GiveTheQuests(state, rng);
            return state;
        }

        /// <summary>The frontier zone STORE-SHOT-006's dialog offers: the first
        /// still-unlockable coordinate in column-then-row order.</summary>
        public static TileCoordinate UnlockOffer(GameState state) => FirstFrontier(state);

        /// <summary>STORE-SHOT-003: the coins completing the delivery dog's
        /// bought gift pays, as the quest-complete toast shows them.</summary>
        public static int DeliveryPayout(GameState state)
        {
            var gift = state.Quests.ActiveQuests.Single(q =>
                q.DogName == DeliveryDogName && q.Status == QuestStatus.Accepted);
            return Economy.EconomyNumbers.PaidQuestPayout(gift.Cost.Value);
        }

        /// <summary>The household that moved in last (STORE-SHOT-005).</summary>
        public static IReadOnlyList<Dog> NewestHousehold(GameState state)
        {
            var movedIn = state.MovedInDogs;
            if (movedIn.Count == 0)
            {
                return Array.Empty<Dog>();
            }

            var houseId = movedIn[movedIn.Count - 1].HouseId;
            return movedIn.Where(dog => dog.HouseId == houseId).ToList();
        }

        private static TileCoordinate FirstFrontier(GameState state) =>
            state.UnlockableFrontier().OrderBy(c => c.Col).ThenBy(c => c.Row).First();

        /// <summary>STORE-SHOT-001: unlock the street beside the starting
        /// intersection and build a house on every lot it brings.</summary>
        private static void GrowTheStreet(GameState state)
        {
            var tile = FirstFrontier(state);
            Require(state.TryUnlockTile(tile), $"unlock {tile}");
            foreach (var lot in state.LotsForUnlockedTile(tile))
            {
                Require(state.TryBuildHouse(lot.HouseId), $"build house {lot.HouseId}");
            }
        }

        /// <summary>STORE-SHOT-004: upgrade one house to its patio and deliver a bed.</summary>
        private static void BuildThePatio(GameState state, Random rng)
        {
            while (state.GetHouseLevel(PatioHouseId) < PatioLevel)
            {
                Require(state.TryUpgradeHouse(PatioHouseId), $"upgrade house {PatioHouseId}");
            }

            var colour = ComfortItemModels.PickColourId(ComfortItemModels.BedItemName, rng);
            Require(state.TryPlaceComfortItem(ComfortItemModels.BedItemName, PatioHouseId, colour), "place the bed");
        }

        /// <summary>STORE-SHOT-005: roll quest completions through the game's
        /// move-in rules until a parent and puppy move into a new house.</summary>
        private static void MoveInAParentAndPuppy(GameState state, Random rng)
        {
            for (var roll = 0; roll < MaxMoveInRolls; roll++)
            {
                var household = state.HandleQuestCompleted(rng);
                if (household.Count == ParentAndPuppySize && household.Count(d => d.IsPuppy) == 1)
                {
                    return;
                }
            }

            throw new InvalidOperationException(
                $"ShowcaseSave: no parent-and-puppy household moved in within {MaxMoveInRolls} rolls of seed {Seed}.");
        }

        /// <summary>STORE-SHOT-001/002: one dog asks for help. STORE-SHOT-003:
        /// another has bought a gift that is on its way.</summary>
        private static void GiveTheQuests(GameState state, Random rng)
        {
            var asking = state.Dogs.Single(d => d.Name == AskingDogName);
            Require(state.Quests.GiveQuestTo(asking, QuestType.LostItem, rng) != null, "give the asking dog a quest");

            var delivery = state.Dogs.Single(d => d.Name == DeliveryDogName);
            var gift = state.Quests.GiveQuestTo(delivery, QuestType.BuyGift, rng);
            Require(gift != null, "give the delivery dog a gift quest");
            Require(state.Quests.Accept(gift), "accept the gift quest");
        }

        private static void Require(bool ok, string step)
        {
            if (!ok)
            {
                throw new InvalidOperationException($"ShowcaseSave: could not {step}.");
            }
        }
    }
}
