using System;
using System.Collections.Generic;
using System.Linq;
using Doggiehood.Core.Dogs;
using Doggiehood.Core.Economy;
using Doggiehood.Core.Onboarding;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Quests
{
    /// <summary>
    /// Owns quest instances and the daily rotation (#23, #26). The sole
    /// place coins are deposited — completion pays the flat payout (#24) —
    /// and the arbiter of each quest type's completion rule: tap the hidden
    /// item (#31), delivery after the dog sits waiting (#30), spray the
    /// right house (#53). Quests never expire (#28).
    /// </summary>
    public sealed class QuestManager
    {
        private const float LostItemTapRadius = 1.5f;

        /// <summary>#290: minimum clearance a lost toy keeps from the quest
        /// dog's house footprint, so the house geometry/collider never
        /// occludes the tap. Tunable placeholder (no spec pins a number):
        /// 2.0m clears the full <see cref="LostItemTapRadius"/> (1.5m) with
        /// margin, so the entire tap hit-radius lands off the footprint — not
        /// just the point. Named Core constant per #161.</summary>
        public const float HouseClearanceBuffer = 2f;

        /// <summary>#290: rejection-sampling attempt budget when placing a
        /// lost item clear of the quest dog's house footprint. The clear area
        /// is the overwhelming majority of that lot's quadrant bounds, so a
        /// valid point is found almost immediately; this cap only guarantees
        /// the loop always terminates.</summary>
        private const int MaxHiddenItemPlacementAttempts = 64;

        private static readonly QuestType[] RotationTypes =
        {
            QuestType.LostItem,
            QuestType.BuyGift,
            QuestType.PestControl,
        };

        /// <summary>#310: the no-cost quest types — accepting them never
        /// spends coins. The always-one-free-quest invariant draws from these
        /// so the player is never dead-ended at 0 coins. Confirmed against
        /// <see cref="Quest"/> (cost is carried only by BuyGift /
        /// DecorationRequest).</summary>
        private static readonly QuestType[] FreeQuestTypes =
        {
            QuestType.LostItem,
            QuestType.PestControl,
        };

        /// <summary>#436: raised from the single <see cref="Complete"/> funnel
        /// whenever a completed quest's move-in roll actually fills a vacant
        /// house — carrying the newly moved-in household (never empty). The
        /// Unity layer subscribes to reflect the move-in on screen the moment it
        /// happens (spawn the new dog(s), drop the filled house's vacancy tint);
        /// Core has already added the household to the roster and flipped the
        /// house occupied by the time this fires. All three completion paths
        /// (delivery, lost-item find, spray) route through <see cref="Complete"/>,
        /// so every one is covered.</summary>
        public event Action<IReadOnlyList<Dog>> MoveInOccurred;

        /// <summary>#541: raised from the single <see cref="Complete"/> funnel
        /// exactly once each time a quest completes — carrying the just-completed
        /// <see cref="Quest"/> and the flat payout deposited
        /// (<see cref="EconomyNumbers.QuestPayout"/>). Every completion path
        /// (delivery, lost-item find, spray) routes through <see cref="Complete"/>,
        /// so every one is covered. The thin Unity layer subscribes to raise the
        /// completion toast ("Quest complete! +N coins"); Core still owns the
        /// payout and never re-pays. No copy is carried here (engine-free Core):
        /// the event names only the quest + amount, and the Unity layer owns the
        /// message assembly.</summary>
        public event Action<Quest, int> QuestCompleted;

        private readonly GameState state;
        private readonly Random moveInRng;
        private readonly QuestPacingPolicy pacing = new QuestPacingPolicy();
        private readonly List<Quest> quests = new List<Quest>();
        private int nextQuestId = 1;

        public QuestManager(GameState state)
            : this(state, new Random())
        {
        }

        /// <summary>#58: the move-in pity-counter roll (docs/specs/expansion.md
        /// "RNG injectable for deterministic tests") needs a Random on
        /// every quest completion, but Complete() has no caller-supplied
        /// one to thread through (unlike StartNewDay's explicit parameter)
        /// — QuestManager owns it instead, defaulting to a real Random so
        /// production callers need no changes, with this overload for
        /// deterministic tests.</summary>
        public QuestManager(GameState state, Random moveInRng)
        {
            this.state = state;
            this.moveInRng = moveInRng;
        }

        public IEnumerable<Quest> ActiveQuests
        {
            get { return quests.Where(q => q.Status != QuestStatus.Completed); }
        }

        /// <summary>#312: first-launch quest seeding. Until onboarding
        /// completes, exactly one quest-free dog is seeded with a single easy
        /// <see cref="QuestType.LostItem"/> quest and the hourly trickle rotation
        /// is suppressed, so the tutorial has one gentle tap-to-find target
        /// and nothing else competes. Once onboarding is complete this is just
        /// the normal <see cref="StartNewDay"/> rotation. RNG is injectable
        /// for deterministic tests, matching <see cref="StartNewDay"/>.</summary>
        public void BeginInitialQuests(Random rng)
        {
            if (state.OnboardingComplete)
            {
                StartNewDay(rng);
                return;
            }

            var freeDogs = state.Dogs.Where(d => !d.HasActiveQuest).ToList();
            if (freeDogs.Count == 0)
            {
                return;
            }

            var dog = freeDogs[rng.Next(freeDogs.Count)];
            GiveQuestTo(dog, QuestType.LostItem, rng);
        }

        /// <summary>#316: the single launch-time quest-seeding decision the
        /// thin Unity bootstrap defers to, so no phase logic lives in the
        /// MonoBehaviour. Pre-chain (still on the first guided step, with no
        /// active quests) seeds the one tutorial quest; mid-chain (the guided
        /// upgrade/expand/build steps) stays suppressed; post-chain runs the
        /// #310/#543 recurring hourly trickle refresh. <paramref name="nowUtc"/> is a UTC instant
        /// (<c>DateTime.UtcNow</c> in production).</summary>
        public void EnsureQuestsForLaunch(DateTime nowUtc, Random rng)
        {
            if (state.RewardChain.IsComplete)
            {
                TickPacing(nowUtc, rng);
                return;
            }

            if (state.RewardChain.CurrentStep == OnboardingRewardStep.FirstQuest
                && !ActiveQuests.Any())
            {
                BeginInitialQuests(rng);
            }

            // Mid-chain (steps 2-4): the guided upgrade/expand/build actions are
            // not quests, so the rotation stays suppressed until the chain
            // completes at the build step and releases it.
        }

        /// <summary>#704: the recurring counterpart to
        /// <see cref="EnsureQuestsForLaunch"/> — the seam the app polls on a
        /// timer while it is open, so the hourly cadence is measured in hours
        /// rather than in app launches (before this, the boundary was checked
        /// only from the scene bootstrap, and a long session received no new
        /// quests at all). Honours the same onboarding gate the launch path
        /// does: the rotation stays suppressed until the guided reward chain
        /// completes, and — unlike the launch path — this never seeds the
        /// tutorial quest, which is a launch-time decision. Returns whether
        /// anything changed, so the caller saves only when it did.
        /// <paramref name="nowUtc"/> is a UTC instant.</summary>
        public bool TickQuests(DateTime nowUtc, Random rng)
        {
            if (!state.RewardChain.IsComplete)
            {
                return false;
            }

            return TickPacing(nowUtc, rng);
        }

        /// <summary>#316/#579: releases the onboarding reward-chain rotation
        /// suppression by seeding the first batch exactly once, when the 4-step
        /// chain completes at the build step. Unlike the recurring hourly
        /// trickle, this seeds an IMMEDIATE batch up to
        /// <see cref="QuestPacingPolicy.TargetActiveCount"/> — skipping the
        /// per-hour accumulator throttle for this one release event — so the
        /// player finishes onboarding to a populated board (2-3 ready dogs) and
        /// never an empty one that trickles up "over the following hours" (#579).
        /// The headroom cap, free-dog cap, and always-one-free-quest invariant
        /// still apply, so the seed can't exceed the target, double-book a dog,
        /// or leave an all-paid set. The pacing accumulator and
        /// <see cref="GameState.LastRotationUtc"/> are left untouched here, so the
        /// next hourly boundary continues the normal #310/#543 trickle cleanly
        /// from the now-populated set (headroom is already met, so it adds
        /// nothing extra). Uses the manager's own RNG since the build entry point
        /// has no caller-supplied one.</summary>
        public void ReleaseInitialRotation()
        {
            SeedBatch(pacing.TargetActiveCount(state), moveInRng);
        }

        /// <summary>#743: how long until the next quest actually lands, or null
        /// when the board is at target and nothing is pending — the pacing
        /// seam's <see cref="QuestPacingPolicy.TimeUntilNextQuest"/>, surfaced
        /// here so the HUD countdown (#683) is pure view work with no Core
        /// arithmetic of its own.</summary>
        public TimeSpan? TimeUntilNextQuest => pacing.TimeUntilNextQuest(state);

        /// <summary>#683: the HUD countdown — time from
        /// <paramref name="nowUtc"/> until the next quest lands, or null when
        /// the readout is hidden (full board, or onboarding still running). The
        /// pacing seam's
        /// <see cref="QuestPacingPolicy.TimeUntilNextQuest(DateTime, GameState)"/>,
        /// surfaced here so the HUD does no arithmetic of its own.</summary>
        public TimeSpan? TimeUntilNextQuestAt(DateTime nowUtc) => pacing.TimeUntilNextQuest(nowUtc, state);

        /// <summary>#310/#543/#704: the recurring refresh boundary, and the
        /// only place the refresh clock is maintained. Three things happen
        /// here, in order:
        /// <list type="number">
        /// <item>a board at <see cref="QuestPacingPolicy.TargetActiveCount"/>
        /// stops (clears) the clock — it is waiting for nothing;</item>
        /// <item>a board that has just dropped below target starts the clock at
        /// <paramref name="nowUtc"/> — that drop, not the last rotation, is what
        /// begins the hour (#704);</item>
        /// <item>a clock that has run at least one
        /// <see cref="EconomyNumbers.RefreshInterval"/> pays out <em>every</em>
        /// interval that elapsed (<see cref="StartNewDay(long, Random)"/>),
        /// records the instant, and re-anchors the clock to the last
        /// fully-consumed boundary if the board is still short.</item>
        /// </list>
        ///
        /// <para>Purely a boundary <em>check</em> — nothing is removed and no
        /// quest can fail (economy.md #28).</para>
        ///
        /// <para>#743: <b>time spent away counts.</b> Every refresh interval
        /// that elapsed since the clock started pays out exactly once, whether
        /// the app was open for it or closed — away four hours is four
        /// intervals, not one. (This reverses #704's "away 1 hour or 4 days is
        /// one top-up" rule, on Derek's ruling.) The intervals are advanced in
        /// ONE accumulator step rather than a loop, which is provably the same
        /// number and costs the same for a four-month absence as a four-hour
        /// one. There is still no catch-up flood and relaunching is still never
        /// a shortcut: one pacing window's worth of refreshes accrues exactly
        /// <see cref="QuestPacingPolicy.TargetActiveCount"/>, so a long absence
        /// lands on a full board and stops — no max-offline constant needed.</para>
        ///
        /// <para>The clock re-anchors to <c>timerStart + intervals × interval</c>,
        /// not to <paramref name="nowUtc"/>, so the partial interval the player
        /// returned in the middle of is neither swallowed here nor paid twice on
        /// the next tick.</para>
        ///
        /// <para>#704: this is also the seam the Unity layer polls on a timer
        /// while the app is open, not only at launch — before that the refresh
        /// cadence was effectively "per app launch", and a long session
        /// received no new quests at all. Returns whether anything changed, so
        /// the caller saves only when it did. <paramref name="nowUtc"/> is a UTC
        /// instant (<c>DateTime.UtcNow</c> in production).</para></summary>
        public bool TickPacing(DateTime nowUtc, Random rng)
        {
            if (!pacing.IsBoardBelowTarget(state))
            {
                if (!state.QuestRefreshTimerStartedUtc.HasValue)
                {
                    return false;
                }

                state.RecordQuestRefreshTimerStart(null);
                return true;
            }

            if (!state.QuestRefreshTimerStartedUtc.HasValue)
            {
                state.RecordQuestRefreshTimerStart(nowUtc);
                return true;
            }

            var timerStartedUtc = state.QuestRefreshTimerStartedUtc.Value;
            var elapsedIntervals = pacing.ElapsedRefreshIntervals(nowUtc, state);
            if (elapsedIntervals <= 0L)
            {
                return false;
            }

            StartNewDay(elapsedIntervals, rng);
            state.RecordRotationUtc(nowUtc);
            // Re-anchor to the last boundary this top-up actually consumed, so
            // the remainder of the current interval carries: a board that is
            // still short waits out only what is left of it, and a board that
            // filled up stops waiting entirely.
            var consumedThroughUtc = timerStartedUtc
                + TimeSpan.FromTicks(EconomyNumbers.RefreshInterval.Ticks * elapsedIntervals);
            state.RecordQuestRefreshTimerStart(
                pacing.IsBoardBelowTarget(state) ? consumedThroughUtc : (DateTime?)null);
            return true;
        }

        /// <summary>#457/#743: the Debug-tab "Refresh quests now" seam — one
        /// press <b>fills the board</b>. It advances the pacing accumulator by a
        /// whole pacing window's worth of refreshes
        /// (<see cref="EconomyNumbers.RefreshesPerPacingWindow"/>) through
        /// <see cref="StartNewDay(long, Random)"/>, <em>unconditionally</em> —
        /// skipping the <see cref="QuestPacingPolicy.ShouldRefresh"/> cadence
        /// gate — so a tester gets the new-quest randomization immediately
        /// rather than waiting the window out.
        ///
        /// <para><b>Why a window and not one refresh (#743).</b> This used to run
        /// a single <see cref="StartNewDay(Random)"/> top-up, and its contract
        /// read "a forced refresh matches a natural one exactly except for
        /// <em>when</em> it is allowed to fire." That held only while a natural
        /// refresh reliably delivered a whole quest. At the 15-minute cadence
        /// the per-refresh amount is below one quest at <em>every</em> shipping
        /// target (a sixteenth of 5..12), so a single forced refresh added
        /// nothing on the first press and the button looked broken. It now
        /// differs from a natural refresh in <em>how much</em> as well as
        /// <em>when</em>: it delivers what waiting out a full pacing window
        /// would have — which, by the window-is-the-ceiling rule, is a board at
        /// <see cref="QuestPacingPolicy.TargetActiveCount"/>. Derek's call,
        /// 2026-08-26.</para>
        ///
        /// <para>Still purely additive and still bounded by
        /// <see cref="SeedBatch"/>'s <c>min(requested, target − activeCount,
        /// freeDogs)</c> clamp, so it fills <em>up to</em> the target and stops:
        /// it can never exceed the cap, double-book a dog, leave an all-paid
        /// active set, or remove/fail a quest (economy.md #28). A second
        /// consecutive press on a full board is a no-op.</para>
        ///
        /// <para>Recording <paramref name="nowUtc"/> restarts the wait from this
        /// forced refresh exactly as <see cref="TickPacing"/> does after a
        /// natural one — and since a filled board is waiting for nothing, the
        /// usual #704 rule applies and the clock stops outright.
        /// <paramref name="nowUtc"/> is a UTC instant (<c>DateTime.UtcNow</c> in
        /// production).</para></summary>
        public void ForceRefresh(DateTime nowUtc, Random rng)
        {
            StartNewDay(EconomyNumbers.RefreshesPerPacingWindow, rng);
            state.RecordRotationUtc(nowUtc);
            // #704: restart the wait from this forced refresh exactly as
            // TickPacing does after a natural one, so the debug button can't
            // leave a stale clock that fires again a moment later.
            state.RecordQuestRefreshTimerStart(
                pacing.IsBoardBelowTarget(state) ? nowUtc : (DateTime?)null);
        }

        /// <summary>Hourly trickle top-up (#26, #310, #543): tops up toward the
        /// pacing policy's population-scaled
        /// <see cref="QuestPacingPolicy.TargetActiveCount"/> by the per-hour
        /// error-diffusion amount — adds <c>min(wholeThisHour, target −
        /// activeCount, freeDogs)</c>, floored at 0, where
        /// <c>wholeThisHour = floor(accumulator + perHourRate)</c>
        /// (<see cref="QuestPacingPolicy.AdvanceAccumulator"/>). The leftover
        /// fraction is persisted on <see cref="GameState"/> <em>immediately</em> —
        /// regardless of the downstream headroom/free-dog clamp — so fractional
        /// progress is never lost and a quiet hour at the cap can never bank a
        /// flood. Once the neighborhood already holds the target number of
        /// uncompleted quests a top-up adds nothing. Dogs holding an uncompleted
        /// quest are never overwritten. Enforces the always-one-free-quest
        /// invariant (#310): if the top-up would leave an all-paid active set,
        /// one added quest is forced to a free type.</summary>
        public void StartNewDay(Random rng)
        {
            StartNewDay(1L, rng);
        }

        /// <summary>#743: the same trickle top-up as
        /// <see cref="StartNewDay(Random)"/>, for
        /// <paramref name="intervals"/> refresh intervals at once — the shape a
        /// return from an absence takes. The accumulator is advanced by all of
        /// them in a single floored step (provably the same total as
        /// <paramref name="intervals"/> separate steps, and O(1) however long
        /// the absence), and the resulting whole quests go through the same
        /// headroom/free-dog/one-free-quest caps, so catching up fills the board
        /// <em>up to</em> <see cref="QuestPacingPolicy.TargetActiveCount"/> and
        /// stops.</summary>
        public void StartNewDay(long intervals, Random rng)
        {
            var wholeThisRefresh = pacing.AdvanceAccumulator(
                state.QuestPacingAccumulator, intervals, state, out var remainder);
            // Persist the carried fraction up front so it survives even when the
            // clamp below reduces the actual add (the accumulator never banks a
            // flood — the remainder is always < 1).
            state.RecordQuestPacingAccumulator(remainder);
            SeedBatch(wholeThisRefresh, rng);
        }

        /// <summary>#579: the shared batch-assignment step behind both the
        /// recurring hourly trickle (<see cref="StartNewDay"/>, which requests the
        /// accumulator's <c>wholeThisHour</c>) and the one-time onboarding release
        /// (<see cref="ReleaseInitialRotation"/>, which requests
        /// <see cref="QuestPacingPolicy.TargetActiveCount"/> directly). Adds up to
        /// <c>min(requested, target − activeCount, freeDogs)</c> quests, floored at
        /// 0: the population/headroom cap and free-dog cap are enforced here — not
        /// in the caller — so no path can exceed the target or double-book a dog.
        /// Dogs holding an uncompleted quest are never overwritten. Enforces the
        /// always-one-free-quest invariant (#310): if the batch would leave an
        /// all-paid active set, one added quest is forced to a free type. Owns no
        /// pacing state (no accumulator advance, no rotation-clock stamp) — the
        /// callers own that — so the release can seed without disturbing the
        /// recurring trickle's handoff.</summary>
        private void SeedBatch(int requested, Random rng)
        {
            var freeDogs = state.Dogs.Where(d => !d.HasActiveQuest).ToList();
            var headroom = pacing.TargetActiveCount(state) - ActiveQuests.Count();
            var toAdd = Math.Max(0, Math.Min(requested, Math.Min(headroom, freeDogs.Count)));

            // Decide every (dog, type) up front so the free-quest invariant can
            // inspect the whole would-be active set before any quest is created.
            var assignments = new List<(Dog Dog, QuestType Type)>();
            for (var i = 0; i < toAdd; i++)
            {
                var dog = freeDogs[rng.Next(freeDogs.Count)];
                freeDogs.Remove(dog);
                assignments.Add((dog, RotationTypes[rng.Next(RotationTypes.Length)]));
            }

            EnsureOneFreeQuest(assignments, rng);

            foreach (var assignment in assignments)
            {
                // #742/#949: a dog whose house can take no more gifts is given no
                // gift, and nothing takes its place: GiveQuestTo declines it, the
                // dog stays free, and no other type is boosted, so a full house is
                // not pushed toward bug removal. Resolved at the moment the quest
                // is created, so a housemate assigned earlier in this same batch is
                // already accounted for.
                GiveQuestTo(assignment.Dog, assignment.Type, rng);
            }
        }

        /// <summary>#310 always-one-free-quest invariant (boundary-only, never
        /// on completion): if neither an existing active quest nor any quest
        /// this batch would add is a free type, the post-refresh set would be
        /// all-paid — a soft-lock at 0 coins. In that case force the first
        /// added quest to a free type. A no-op when the batch is empty (a
        /// temporary "no free quest" window of up to one interval is
        /// acceptable) or a free quest is already present/queued.</summary>
        private void EnsureOneFreeQuest(List<(Dog Dog, QuestType Type)> assignments, Random rng)
        {
            if (assignments.Count == 0)
            {
                return;
            }

            var existingHasFree = ActiveQuests.Any(q => IsFreeType(q.Type));
            var batchHasFree = assignments.Any(a => IsFreeType(a.Type));
            if (existingHasFree || batchHasFree)
            {
                return;
            }

            var freeType = FreeQuestTypes[rng.Next(FreeQuestTypes.Length)];
            assignments[0] = (assignments[0].Dog, freeType);
        }

        private static bool IsFreeType(QuestType type)
        {
            return Array.IndexOf(FreeQuestTypes, type) >= 0;
        }

        /// <summary>#704: rebuilds a persisted active quest on load — the
        /// parallel of <see cref="GameState.RestoreBuiltHouse"/>. Nothing is
        /// rolled (the subject, dialogue, hidden-item position and cost all
        /// come from the save), nothing is charged (an accepted quest's cost
        /// was already spent in the session that accepted it), and the dog is
        /// booked exactly once so the rotation can't hand it a second quest.
        /// The id counter resumes past every restored quest, so a quest added
        /// after the relaunch can never collide with one on the board.
        ///
        /// <para><b>Invariant — a restored quest is always something the game
        /// can still finish.</b> <see cref="DeliveryPhase.WaitingForDelivery"/>
        /// means "a truck is on its way", and a truck is an in-flight view
        /// object that does not survive a relaunch — restoring that phase
        /// verbatim would leave the player having paid for an item that could
        /// never arrive. It is resumed at
        /// <see cref="DeliveryPhase.HeadingHome"/> instead: the same accepted,
        /// already-paid job, rejoined at the last step something still drives
        /// (the walk home, which QuestDirector ticks). Nothing is re-rolled and
        /// nothing is re-charged — only the presentation leg restarts.</para>
        ///
        /// <para>Returns null (and restores nothing) when no dog on the roster
        /// answers to <paramref name="dogName"/> — a quest with no dog can
        /// never be completed, so it is dropped rather than crashing the
        /// load.</para></summary>
        public Quest RestoreQuest(
            int id, QuestType type, string dogName, string itemName,
            IReadOnlyList<string> dialogueLines, GridPoint? hiddenItemPosition,
            int? cost, int? targetHouseId, IReadOnlyList<string> options,
            QuestStatus status, DeliveryPhase deliveryPhase)
        {
            var dog = state.Dogs.FirstOrDefault(d => d.Name == dogName);
            if (dog == null)
            {
                return null;
            }

            var quest = new Quest(id, type, dogName, itemName, dialogueLines,
                hiddenItemPosition, cost, targetHouseId, options)
            {
                Status = status,
                DeliveryPhase = deliveryPhase == DeliveryPhase.WaitingForDelivery
                    ? DeliveryPhase.HeadingHome
                    : deliveryPhase,
            };

            quests.Add(quest);
            dog.GiveQuest();
            if (quest.DeliveryPhase == DeliveryPhase.HeadingHome)
            {
                // #470: the walk home resumes under the director's control, so
                // the dog must not also be wandering.
                dog.BeginDelivery();
            }

            if (id >= nextQuestId)
            {
                nextQuestId = id + 1;
            }

            return quest;
        }

        /// <summary>Creates one quest of <paramref name="type"/> for
        /// <paramref name="dog"/>. #742: returns null — creating nothing and
        /// leaving the dog free — for a <see cref="QuestType.BuyGift"/> whose
        /// per-house subject pool is empty, i.e. when the only way to satisfy the
        /// request would be to offer the house something it already has.</summary>
        public Quest GiveQuestTo(Dog dog, QuestType type, Random rng)
        {
            string item;
            GridPoint? hidden = null;
            int? cost = null;
            int? targetHouse = null;

            switch (type)
            {
                case QuestType.LostItem:
                    // #463: a puppy dog can't lose its own puppy — exclude the
                    // puppy subject from the Lost pool for a puppy receiver.
                    // toy/ball remain, so the pool never empties.
                    var lostItems = ItemCatalog.NamesEligibleFor(ItemEligibility.Lost);
                    if (dog.IsPuppy)
                    {
                        lostItems = lostItems
                            .Where(name => name != ItemCatalog.PuppyItemName)
                            .ToList();
                    }
                    item = lostItems[rng.Next(lostItems.Count)];
                    // #520: hide the item on the quest dog's OWN home tile
                    // (keyed off dog.HouseId), so it is always findable near
                    // that dog's house at any map size — not in a fixed
                    // origin-centered square that drifts off a bigger map.
                    var lostLot = state.GetHouseLot(dog.HouseId);
                    // #606: resolve the lot's live tile type from the map so the
                    // road-corridor exclusion is tile-aware (#455) — a zone lot
                    // borders its own tile's road, not only the origin streets.
                    var lostTileType = state.Map.GetTileAt(
                        LotBounds.NearestTileCoordinate(lostLot.Position));
                    // #1111: the house it keeps clear of is the drawn base's
                    // level-4 outline on its real lot.
                    hidden = GenerateHiddenItemPosition(rng, lostLot, lostTileType,
                        HouseSite.For(lostLot, state).Level4Parts);
                    break;
                case QuestType.BuyGift:
                    // #317: the purchasable subject pool is population-gated
                    // through the pacing seam — pricier gift entries only enter
                    // the candidate set as the neighborhood grows.
                    // #742: narrowed to what THIS dog's house may still be
                    // offered, so nobody is handed a second one of something
                    // that house already owns.
                    var giftItems = OfferableGiftSubjectsFor(dog);
                    if (giftItems.Count == 0)
                    {
                        // #742: this house already has (or has coming) every gift
                        // it could be offered. Nothing may be handed out twice, so
                        // no quest is created at all and the dog stays free for one
                        // it can actually be given. The rotation never reaches this
                        // — SeedBatch substitutes a free type first — so it only
                        // answers a direct request for the impossible.
                        return null;
                    }

                    item = giftItems[rng.Next(giftItems.Count)];
                    cost = ItemCatalog.Get(item).Cost;
                    break;
                case QuestType.DecorationRequest:
                    // #968: a house with its comfort item, or one on the way, is
                    // never offered another. Nothing is substituted or boosted.
                    if (!HouseMayBeOfferedComfortItem(dog.HouseId))
                    {
                        return null;
                    }

                    // Generic request (#50): no pre-named item — the player
                    // chooses from the comfort options at acceptance. #317: the
                    // offered options are population-gated through the same seam.
                    var decoQuest = new Quest(nextQuestId++, type, dog.Name, null,
                        QuestTemplates.For(type).Render(dog, "something comfy", rng),
                        null, null, null, pacing.EligibleSubjectPool(ItemEligibility.Decoration, state));
                    quests.Add(decoQuest);
                    dog.GiveQuest();
                    return decoQuest;
                default:
                    item = "bug spray";
                    targetHouse = dog.HouseId;
                    break;
            }

            // #701: dialogue is selected by type AND subject, so a subject whose
            // resolution mechanic differs from its type's default (the fence,
            // which installs in place with no delivery leg) never inherits the
            // type's default promise.
            var quest = new Quest(nextQuestId++, type, dog.Name, item,
                QuestTemplates.For(type, item).Render(dog, item, rng), hidden, cost, targetHouse);
            quests.Add(quest);
            dog.GiveQuest();
            return quest;
        }

        /// <summary>Accepts a quest. Buy-type quests deduct their cost here
        /// (docs/specs/quests/quest-content.md) and are rejected — spend
        /// untouched — when unaffordable (#25).</summary>
        public bool Accept(Quest quest)
        {
            if (quest.Status != QuestStatus.Available)
            {
                return false;
            }

            if (quest.Type == QuestType.DecorationRequest)
            {
                // Generic requests need a chosen option (#50).
                return false;
            }

            if (quest.Cost.HasValue && !state.Wallet.TrySpend(quest.Cost.Value))
            {
                return false;
            }

            quest.Status = QuestStatus.Accepted;
            if (quest.Type == QuestType.BuyGift)
            {
                if (quest.ItemName == ItemCatalog.FenceItemName)
                {
                    // #318: the fence has no delivery-truck flow — the cost is
                    // already deducted above, so record the permanent placed
                    // fence and complete immediately, skipping the HeadingHome /
                    // WaitingForDelivery legs entirely ("no delivery, no
                    // animation"). Fence visibility then derives from this
                    // PlacedItem (LotFence.IsFenced).
                    var dog = FindDog(quest);
                    state.AddPlacedItem(dog.HouseId, quest.ItemName, dog.Name);
                    Complete(quest);
                }
                else
                {
                    quest.DeliveryPhase = DeliveryPhase.HeadingHome;
                    // #470: the dog now walks home under the QuestDirector's
                    // control — stop it wandering for the whole delivery leg.
                    FindDog(quest).BeginDelivery();
                }
            }

            return true;
        }

        /// <summary>#50: accept a generic decoration request with the
        /// player's chosen option — that item's specific cost is deducted
        /// and that item is what the truck will deliver.</summary>
        public bool AcceptWithChoice(Quest quest, string chosenItem)
        {
            if (quest.Status != QuestStatus.Available
                || quest.Type != QuestType.DecorationRequest
                || !quest.Options.Contains(chosenItem))
            {
                return false;
            }

            var cost = ItemCatalog.Get(chosenItem).Cost.Value;
            if (!state.Wallet.TrySpend(cost))
            {
                return false;
            }

            quest.ItemName = chosenItem;
            quest.Cost = cost;
            quest.Status = QuestStatus.Accepted;
            quest.DeliveryPhase = DeliveryPhase.HeadingHome;
            // #470: same delivery leg as a named buy-gift — gate wander off
            // while the dog walks home.
            FindDog(quest).BeginDelivery();
            return true;
        }

        /// <summary>#30: the dog reaches home and sits waiting for the truck.</summary>
        public void NotifyDogArrivedHome(Quest quest)
        {
            if (quest.DeliveryPhase != DeliveryPhase.HeadingHome)
            {
                return;
            }

            quest.DeliveryPhase = DeliveryPhase.WaitingForDelivery;
            FindDog(quest).TrySit(buyQuestAccepted: true, isAtHome: true);
        }

        /// <summary>
        /// #677: the delivery leg could not be carried out — the walk home could
        /// not be planned, or no road route to the door exists for the truck. The
        /// player has already been charged, so the safe outcome is the one they
        /// paid for: the item still lands, the dog is handed straight back to
        /// wander, and the quest completes. Crucially it does NOT sit the dog: a
        /// dog only ever enters the waiting pose at its own front door, and this
        /// is precisely the path that must not leave one stranded in that pose with
        /// no truck ever coming. A no-op for a quest with no delivery leg in
        /// flight (the fence purchase, an already-delivered quest).
        /// </summary>
        public void FailDelivery(Quest quest)
        {
            if (quest.DeliveryPhase != DeliveryPhase.HeadingHome
                && quest.DeliveryPhase != DeliveryPhase.WaitingForDelivery)
            {
                return;
            }

            quest.DeliveryPhase = DeliveryPhase.WaitingForDelivery;
            DeliverPackage(quest);
        }

        /// <summary>#30: the truck delivers — the item appears at the house
        /// permanently (#27) and only now does the quest complete and pay.</summary>
        public void DeliverPackage(Quest quest)
        {
            if (quest.DeliveryPhase != DeliveryPhase.WaitingForDelivery)
            {
                return;
            }

            quest.DeliveryPhase = DeliveryPhase.Delivered;
            var dog = FindDog(quest);

            if (quest.Type == QuestType.DecorationRequest)
            {
                // Automatic yard placement (#48); decorations raise the
                // requesting dog's happiness (#47) — flavor only. #932: a
                // comfort item picks its colour at random now, once, from the
                // injectable Random, and keeps it from then on. #1115: the spot
                // stays clear of the house's real lot's reserved pool slot.
                var slot = state.Decorations.Count(d => d.HouseId == dog.HouseId);
                var placed = state.TryAddDecoration(new Decorations.Decoration(
                    quest.ItemName, dog.HouseId,
                    Decorations.YardPlacement.PositionFor(state, dog.HouseId, slot, quest.ItemName),
                    Art.ComfortItemModels.PickColourId(quest.ItemName, moveInRng)));
                if (placed)
                {
                    dog.IncreaseHappiness(1);
                }
                else if (quest.Cost.HasValue)
                {
                    // #968: the house already has its comfort item (a request
                    // accepted before the rule) — refund what was fronted.
                    state.Wallet.Deposit(quest.Cost.Value);
                }
            }
            else
            {
                // #929: saved with the dog that asked, whose toy design shows.
                state.AddPlacedItem(dog.HouseId, quest.ItemName, dog.Name);
            }

            dog.PlaceOnStreet();
            Complete(quest);
        }

        /// <summary>#31: hidden-object search — tapping the hidden spot of an
        /// accepted LostItem quest completes it; anywhere else, nothing.</summary>
        public bool TapWorldPosition(GridPoint tap)
        {
            var hit = quests.FirstOrDefault(q =>
                q.Type == QuestType.LostItem
                && q.Status == QuestStatus.Accepted
                && q.HiddenItemPosition.HasValue
                && TapResolver.IsHit(q.HiddenItemPosition.Value, tap, LostItemTapRadius));

            if (hit == null)
            {
                return false;
            }

            Complete(hit);
            return true;
        }

        /// <summary>#53/#157: houses currently showing a bug problem — those
        /// holding an accepted, not-yet-sprayed PestControl quest. The Unity
        /// layer asks Core this to decide where a bug swarm is visible; a
        /// house drops off the list the moment its quest completes.</summary>
        public IReadOnlyList<int> HousesAwaitingSpray()
        {
            return quests
                .Where(q => q.Type == QuestType.PestControl
                    && q.Status == QuestStatus.Accepted
                    && q.TargetHouseId.HasValue)
                .Select(q => q.TargetHouseId.Value)
                .Distinct()
                .ToList();
        }

        /// <summary>#670: does this one house currently have bugs on it — i.e.
        /// is it holding an accepted, not-yet-sprayed PestControl quest? The
        /// single-house form of <see cref="HousesAwaitingSpray"/>, and the
        /// predicate <c>HouseTapArbiter</c> resolves a house tap with: a bugged
        /// house sprays, a clear house opens its profile, never both.</summary>
        public bool IsAwaitingSpray(int houseId)
        {
            return quests.Any(q => q.Type == QuestType.PestControl
                && q.Status == QuestStatus.Accepted
                && q.TargetHouseId == houseId);
        }

        /// <summary>#53: spraying the afflicted house completes its accepted
        /// PestControl quest; spraying anything else is a no-op.</summary>
        public bool SprayHouse(int houseId)
        {
            var hit = quests.FirstOrDefault(q =>
                q.Type == QuestType.PestControl
                && q.Status == QuestStatus.Accepted
                && q.TargetHouseId == houseId);

            if (hit == null)
            {
                return false;
            }

            Complete(hit);
            return true;
        }

        private void Complete(Quest quest)
        {
            quest.Status = QuestStatus.Completed;
            FindDog(quest).ClearQuest();
            var payout = PayoutFor(quest);
            state.Wallet.Deposit(payout);
            QuestCompleted?.Invoke(quest, payout);
            var household = state.HandleQuestCompleted(moveInRng);
            if (household.Count > 0)
            {
                MoveInOccurred?.Invoke(household);
            }
        }

        /// <summary>#626: the coin payout for a completed quest. A paid-type
        /// quest (BuyGift / DecorationRequest / fence) carries a fronted item
        /// <see cref="Quest.Cost"/> and is an <em>earner</em> — reimbursed at
        /// <see cref="EconomyNumbers.PaidQuestPayout"/> (cost × markup), always
        /// net positive. A free-type quest (LostItem / PestControl) carries no
        /// cost and pays the flat <see cref="EconomyNumbers.QuestPayout"/>. The
        /// presence of <see cref="Quest.Cost"/> is the exact paid/free
        /// discriminator (confirmed against <see cref="GiveQuestTo"/>).</summary>
        private static int PayoutFor(Quest quest)
        {
            return quest.Cost.HasValue
                ? EconomyNumbers.PaidQuestPayout(quest.Cost.Value)
                : EconomyNumbers.QuestPayout;
        }

        /// <summary>#968: whether <paramref name="houseId"/> may be offered a
        /// decoration request — #967: it has its patio, and it has no comfort item placed and none on the way
        /// (a decoration request on any of its dogs, offered or accepted but not
        /// yet delivered; housemates share one yard).
        /// <b>Invariant — a house never holds more than one comfort item.</b></summary>
        private bool HouseMayBeOfferedComfortItem(int houseId)
        {
            // #967: only a house with its patio (level 4) is asked; below that the
            // request is declined the same way, with nothing substituted.
            return state.HouseHasPatio(houseId)
                && !state.HouseHasComfortItem(houseId)
                && !ActiveQuests.Any(quest => quest.Type == QuestType.DecorationRequest
                    && HouseOf(quest) == houseId);
        }

        /// <summary>#742: the Gift subjects <paramref name="dog"/>'s house may
        /// still be offered — the population-gated pool
        /// (<see cref="QuestPacingPolicy.EligibleSubjectPool"/>) minus every item
        /// that house already has or has coming
        /// (<see cref="HouseAlreadyHasOrExpects"/>).
        ///
        /// <para><b>Invariant — a house never owns more than one of the same
        /// purchasable Gift item.</b> A delivered gift is permanent world state
        /// (<see cref="GameState.PlacedItems"/>), so a house that already has a
        /// pool is never offered a second pool to buy. The rule is the general
        /// one — never re-offer something already owned — rather than a per-item
        /// carve-out, so it holds for the fence
        /// (<see cref="ItemCatalog.FenceItemName"/>) exactly as it does for the
        /// pool.</para>
        ///
        /// <para>#907: <b>Invariant — a fenced house always has a garage.</b>
        /// The fence is dropped for a house without one
        /// (<see cref="GameState.HouseHasGarage"/>), on top of the population
        /// gate.</para></summary>
        private IReadOnlyList<string> OfferableGiftSubjectsFor(Dog dog)
        {
            var hasGarage = state.HouseHasGarage(dog.HouseId);
            return pacing.EligibleSubjectPool(ItemEligibility.Gift, state)
                .Where(name => hasGarage || name != ItemCatalog.FenceItemName)
                .Where(name => !HouseAlreadyHasOrExpects(dog.HouseId, name))
                .ToList();
        }

        /// <summary>#742: whether <paramref name="houseId"/> already has
        /// <paramref name="itemName"/> — either owned outright (a
        /// delivered/installed purchase recorded in
        /// <see cref="GameState.PlacedItems"/>, read exactly as
        /// <see cref="Doggiehood.Core.World.LotFence.IsFenced"/> reads it) or
        /// still coming: an in-flight <see cref="QuestType.BuyGift"/> quest for
        /// that item on any of the house's dogs, offered or accepted but not yet
        /// delivered (<see cref="ActiveQuests"/>). The in-flight half matters
        /// because an accepted purchase records nothing until the truck arrives,
        /// so ownership alone would still let a second identical offer onto the
        /// board. Keyed on the HOUSE, not the asking dog — housemates share
        /// one yard.</summary>
        private bool HouseAlreadyHasOrExpects(int houseId, string itemName)
        {
            foreach (var placed in state.PlacedItems)
            {
                if (placed.HouseId == houseId && placed.ItemName == itemName)
                {
                    return true;
                }
            }

            foreach (var quest in ActiveQuests)
            {
                if (quest.Type == QuestType.BuyGift
                    && quest.ItemName == itemName
                    && HouseOf(quest) == houseId)
                {
                    return true;
                }
            }

            return HouseAtCategoryLimit(houseId, ItemCatalog.CategoryOf(itemName));
        }

        /// <summary>#949: whether <paramref name="houseId"/> already holds its
        /// limit for <paramref name="category"/> — what it owns
        /// (<see cref="GameState.OwnedInCategory"/>) plus every gift request on
        /// its way (offered or accepted, not yet delivered) on any of its dogs.
        /// <b>Invariant — a house never holds more than a category's
        /// limit.</b></summary>
        private bool HouseAtCategoryLimit(int houseId, ItemCategory category)
        {
            if (category == ItemCategory.None)
            {
                return false;
            }

            var held = state.OwnedInCategory(houseId, category);
            foreach (var quest in ActiveQuests)
            {
                if (quest.Type == QuestType.BuyGift
                    && quest.ItemName != null
                    && ItemCatalog.CategoryOf(quest.ItemName) == category
                    && HouseOf(quest) == houseId)
                {
                    held++;
                }
            }

            return held >= ItemCategoryLimits.PerHouse(category);
        }

        /// <summary>#742: the house a quest's dog lives in, or null when no dog
        /// on the roster answers to its name (the same tolerant lookup
        /// <see cref="RestoreQuest"/> uses, rather than
        /// <see cref="FindDog"/>'s throwing one — a stale quest must not break
        /// quest generation).</summary>
        private int? HouseOf(Quest quest)
        {
            var dog = state.Dogs.FirstOrDefault(d => d.Name == quest.DogName);
            return dog == null ? (int?)null : dog.HouseId;
        }

        private Dog FindDog(Quest quest)
        {
            return state.Dogs.First(d => d.Name == quest.DogName);
        }

        /// <summary>#31/#290/#520: a uniformly random point within the quest
        /// dog's own home-tile quadrant bounds
        /// (<see cref="LotBounds.QuadrantBounds"/>), rejection-sampled so it
        /// keeps at least <see cref="HouseClearanceBuffer"/> from that lot's
        /// house (its drawn level-4 outline, see #1111 below) — so
        /// the lost toy always sits in open, tappable ground on the quest
        /// dog's tile rather than behind its house. Only the lot's own
        /// footprint needs checking: a lot's quadrant bounds tile the map with
        /// no overlap into any neighbouring lot, so no other house's footprint
        /// can intrude on the sampled region.
        ///
        /// #606: the raw quadrant bounds tile the whole tile with no gap, so a
        /// FourWay quadrant's two inner edges sit ON the road centerlines —
        /// nothing kept a candidate off the paved road, verge, or sidewalk, and
        /// a lost item (incl. the lost puppy, #335) could land in the road,
        /// straight in the on-road delivery truck's path (#538). The sample
        /// region is now the quadrant bounds with the street corridor cleared
        /// (<see cref="LotBounds.ClearRoadCorridors"/> against the lot's own
        /// tile roads, <see cref="LotBounds.RoadsFor"/> — the same road-cleared
        /// region yard landscaping samples, #244/#455), so every candidate —
        /// including the bounded-attempt fallback — is road-clear.
        ///
        /// Deterministic per <paramref name="rng"/>: the draw count is bounded
        /// and the last candidate is returned if the (practically unreachable)
        /// attempt budget is exhausted, so the result stays within the cleared
        /// region and reproducible per seed.
        ///
        /// #1111: the house is the drawn base's level-4 outline
        /// (<paramref name="houseParts"/>: base, garage, deck and patio, from
        /// <see cref="HouseSite.Level4Parts"/>), so the spot stays clear of every
        /// piece whether or not it is built yet.</summary>
        private static GridPoint GenerateHiddenItemPosition(
            Random rng, HouseLot lot, TileType tileType, IReadOnlyList<LotRect> houseParts)
        {
            var bounds = LotBounds.ClearRoadCorridors(
                LotBounds.QuadrantBounds(lot), LotBounds.RoadsFor(lot, tileType));
            var candidate = default(GridPoint);
            for (var attempt = 0; attempt < MaxHiddenItemPlacementAttempts; attempt++)
            {
                candidate = new GridPoint(
                    (float)(bounds.MinX + rng.NextDouble() * bounds.Width),
                    (float)(bounds.MinZ + rng.NextDouble() * bounds.Depth));

                if (houseParts.All(part => part.DistanceTo(candidate) >= HouseClearanceBuffer))
                {
                    return candidate;
                }
            }

            return candidate;
        }
    }
}
