using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Core;
using Pit.Sim.Discovery;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Movement;
using Pit.Sim.Progression;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Setup;
using Pit.Sim.Skills;
using Unity.Entities;

namespace Pit.Tests.Core
{
    /// <summary>
    /// Order is set by attributes, not registration (guidelines 4.3): systems whose order matters are chained by
    /// UpdateAfter/UpdateBefore, directly or through other systems, so a rename or a new system can't move them.
    /// </summary>
    public sealed class SystemOrderTests
    {
        /// <summary>
        /// Rejoin places its members before every later command of the tick, so hub-only commands see them out in the
        /// location (the same slot Send and Recall have); a group that goes through a passage has them rise at its new entry.
        /// </summary>
        [TestCase(typeof(UsePassageSystem), typeof(RecallGroupSystem))]
        [TestCase(typeof(RejoinGroupSystem), typeof(UsePassageSystem))]
        [TestCase(typeof(ObserveGroupSystem), typeof(RejoinGroupSystem))]
        [TestCase(typeof(ManualCommandSystem), typeof(RejoinGroupSystem))]
        [TestCase(typeof(ItemCommandSystem), typeof(RejoinGroupSystem))]
        [TestCase(typeof(LearnSkillSystem), typeof(RejoinGroupSystem))]
        public void CommandGroup_RejoinHasAFixedSlot(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>The clock, random and id counter exist before the clock's first advance and every reader of the tick.</summary>
        [Test]
        public void CommandGroup_StateBootstrapBeforeClock()
        {
            Assert.That(IsDeclaredAfter(typeof(SimClockSystem), typeof(SimStateBootstrapSystem)), Is.True);
        }

        /// <summary>The first hire pays from the wallet the locations' bootstrap makes and finds the player's shared state.</summary>
        [TestCase(typeof(PlayerStateBootstrapSystem), typeof(LocationBootstrapSystem))]
        [TestCase(typeof(HireCharacterSystem), typeof(PlayerStateBootstrapSystem))]
        public void CommandGroup_BootstrapsBeforeHire(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>
        /// Quick start's opening is there for the tick's commands; a new game sees the tick's hires, and its group and watch
        /// request are there for the commands after it.
        /// </summary>
        [TestCase(typeof(CompleteTrainingSystem), typeof(PlayerStateBootstrapSystem))]
        [TestCase(typeof(HireCharacterSystem), typeof(CompleteTrainingSystem))]
        [TestCase(typeof(StartGameSystem), typeof(HireCharacterSystem))]
        [TestCase(typeof(CreateGroupSystem), typeof(StartGameSystem))]
        [TestCase(typeof(ObserveGroupSystem), typeof(StartGameSystem))]
        public void CommandGroup_StartGameHasAFixedSlot(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>
        /// Moves and reorders see the tick's new groups, and a disband or send sees the moves and reorders.
        /// </summary>
        [Test]
        public void SystemOrder_CreateMoveReorderDisbandSend()
        {
            var chain = new[] { typeof(CreateGroupSystem), typeof(MoveMemberSystem), typeof(ReorderGroupSystem), typeof(DisbandGroupSystem), typeof(SendGroupSystem) };
            for (int i = 1; i < chain.Length; i++)
            {
                Assert.That(IsDeclaredAfter(chain[i], chain[i - 1]), Is.True, $"{chain[i].Name} is not declared to run after {chain[i - 1].Name}");
            }
        }

        /// <summary>The rename sits between the group tactics and the skill learning, in the one chain.</summary>
        [TestCase(typeof(RenameGroupSystem), typeof(SetGroupTacticsSystem))]
        [TestCase(typeof(LearnSkillSystem), typeof(RenameGroupSystem))]
        public void CommandGroup_RenameHasAFixedSlot(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>
        /// A raise sees the tick's learning (a skill learned and raised in one tick, in that order), and a buyback sees the
        /// gold and books the raise left (Plan 06 M3).
        /// </summary>
        [TestCase(typeof(RaiseSkillLevelSystem), typeof(LearnSkillSystem))]
        [TestCase(typeof(Pit.Sim.Economy.BuybackItemSystem), typeof(RaiseSkillLevelSystem))]
        // A switch sees the tick's learning and raises.
        [TestCase(typeof(SwitchToggleSystem), typeof(RaiseSkillLevelSystem))]
        public void CommandGroup_RaiseHasAFixedSlot(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>A recipe learned in a tick can be crafted in the same one, and the crafts come after the tick's dismantling as before.</summary>
        [TestCase(typeof(Pit.Sim.Crafting.LearnRecipeSystem), typeof(DismantleItemSystem))]
        [TestCase(typeof(Pit.Sim.Crafting.CraftItemSystem), typeof(Pit.Sim.Crafting.LearnRecipeSystem))]
        public void CommandGroup_LearnRecipeHasAFixedSlot(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>
        /// A look changes no rule, so it is set last among the commands, after the hire that rolled the first one (and
        /// after turning in quests, the chain's previous end).
        /// </summary>
        [TestCase(typeof(SetAppearanceSystem), typeof(HireCharacterSystem))]
        [TestCase(typeof(SetAppearanceSystem), typeof(Pit.Sim.Quests.TurnInQuestSystem))]
        public void CommandGroup_SetAppearanceComesLast(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>
        /// Nothing in the command group runs after the look: no other system of the group is declared (directly or through
        /// others) to run after SetAppearanceSystem. The sorted list of the group in a world ends with it (see the next test).
        /// </summary>
        [Test]
        public void CommandGroup_NothingRunsAfterSetAppearance()
        {
            var systems = typeof(SetAppearanceSystem).Assembly.GetTypes();
            var others = systems.Where(type => type != typeof(SetAppearanceSystem)
                && type.GetCustomAttributes<UpdateInGroupAttribute>().Any(group => group.GroupType == typeof(Pit.Sim.Core.SimCommandGroup))).ToList();
            Assert.That(others, Is.Not.Empty);
            foreach (var other in others)
            {
                Assert.That(IsDeclaredAfter(other, typeof(SetAppearanceSystem)), Is.False, $"{other.Name} is declared to run after SetAppearanceSystem");
            }
        }

        /// <summary>The group's sorted update list, as a world builds it, ends with the look.</summary>
        [Test]
        public void CommandGroup_SetAppearanceIsLastOfTheSortedSystems()
        {
            using var sim = new Pit.Tests.Support.SimTestWorld();
            var group = sim.World.GetExistingSystemManaged<Pit.Sim.Core.SimCommandGroup>();
            group.SortSystems();
            using var sorted = group.GetAllSystems();
            var last = sim.World.Unmanaged.ResolveSystemStateRef(sorted[sorted.Length - 1]);

            Assert.That(last.DebugName.ToString(), Does.EndWith(nameof(SetAppearanceSystem)));
        }

        /// <summary>
        /// The debug panel's gives land before anything of the same tick reads or moves an inventory (a hand use of a
        /// consumable, a move, an unload, a buy, a learn) and after the rejoin's slot; the gold comes right after the items.
        /// </summary>
        [Test]
        public void GiveItem_BeforeItemCommands_GiveGoldAfterIt()
        {
            Assert.That(IsDeclaredAfter(typeof(GiveItemSystem), typeof(ObserveGroupSystem)), Is.True, "GiveItemSystem after ObserveGroupSystem");
            Assert.That(IsDeclaredAfter(typeof(Pit.Sim.Economy.GiveGoldSystem), typeof(GiveItemSystem)), Is.True, "GiveGoldSystem after GiveItemSystem");
            Assert.That(IsDeclaredAfter(typeof(ManualCommandSystem), typeof(Pit.Sim.Economy.GiveGoldSystem)), Is.True, "ManualCommandSystem after GiveGoldSystem");
            Assert.That(IsDeclaredAfter(typeof(ItemCommandSystem), typeof(GiveItemSystem)), Is.True, "ItemCommandSystem after GiveItemSystem");
            Assert.That(IsDeclaredAfter(typeof(LearnSkillSystem), typeof(Pit.Sim.Economy.GiveGoldSystem)), Is.True, "LearnSkillSystem after GiveGoldSystem");
        }

        /// <summary>
        /// The debug panel's experience and kills come right after the gives, the experience before the level-ups of the same
        /// tick and the kills before its damage is applied (both in later groups).
        /// </summary>
        [TestCase(typeof(GiveXpSystem), typeof(Pit.Sim.Economy.GiveGoldSystem))]
        [TestCase(typeof(KillEnemiesSystem), typeof(GiveXpSystem))]
        [TestCase(typeof(ManualCommandSystem), typeof(KillEnemiesSystem))]
        public void CommandGroup_GiveXpAndKillEnemiesHaveFixedSlots(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>The debug panel's heal has Rejoin's slot: raised members are placed before every later command of the tick.</summary>
        [TestCase(typeof(HealGroupSystem), typeof(RejoinGroupSystem))]
        [TestCase(typeof(ObserveGroupSystem), typeof(HealGroupSystem))]
        public void CommandGroup_HealGroupRightAfterRejoin(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>
        /// A Rejoin, a Recall or the debug panel's heal of a tick wins over a resurrection: it runs first, so the body is gone;
        /// and whoever stands up is placed before every later command of the tick.
        /// </summary>
        [TestCase(typeof(ReviveSystem), typeof(RejoinGroupSystem))]
        [TestCase(typeof(ReviveSystem), typeof(RecallGroupSystem))]
        [TestCase(typeof(ReviveSystem), typeof(HealGroupSystem))]
        [TestCase(typeof(ObserveGroupSystem), typeof(ReviveSystem))]
        public void CommandGroup_ReviveAfterHealBeforeObserve(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>
        /// A dismissal sees where the tick's hires, groups, sends and recalls left the character, and every command that names a
        /// character or asks what is watched finds the dismissed one gone.
        /// </summary>
        [TestCase(typeof(DismissCharacterSystem), typeof(HireCharacterSystem))]
        [TestCase(typeof(DismissCharacterSystem), typeof(SendGroupSystem))]
        [TestCase(typeof(DismissCharacterSystem), typeof(ReviveSystem))]
        [TestCase(typeof(ObserveGroupSystem), typeof(DismissCharacterSystem))]
        [TestCase(typeof(GiveItemSystem), typeof(DismissCharacterSystem))]
        [TestCase(typeof(ItemCommandSystem), typeof(DismissCharacterSystem))]
        public void CommandGroup_DismissAfterTheGroupsBeforeObserve(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>Reentering a location comes after the death outcomes and level-ups of the tick.</summary>
        [TestCase(typeof(ReenterLocationSystem), typeof(CharacterDeathSystem))]
        [TestCase(typeof(ReenterLocationSystem), typeof(LevelUpSystem))]
        public void RewardGroup_ReenterHasAFixedSlot(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>
        /// Characters decide after enemies, so they read this tick's EnemyTarget (defend), and after the rejoin arrivals,
        /// so a member back with its group leads in that tick's decisions; a swing starts before it lands, and lands
        /// before effect ticks.
        /// </summary>
        [TestCase(typeof(CharacterDecisionSystem), typeof(EnemyDecisionSystem))]
        // Whom a howl called decides in the tick it comes, and after its caller's run ended nobody comes.
        [TestCase(typeof(SummonSystem), typeof(EnemySpawnSystem))]
        [TestCase(typeof(EnemyDecisionSystem), typeof(SummonSystem))]
        [TestCase(typeof(RejoinArrivalSystem), typeof(EnemyDecisionSystem))]
        [TestCase(typeof(CharacterDecisionSystem), typeof(RejoinArrivalSystem))]
        [TestCase(typeof(SkillImpactSystem), typeof(SkillExecutionSystem))]
        // A counter sees this tick's orders, and its swing starts in the tick it is due.
        [TestCase(typeof(CounterSystem), typeof(UnitMovementSystem))]
        [TestCase(typeof(SkillExecutionSystem), typeof(CounterSystem))]
        // A charge takes its collider in the tick it starts in; its blow without ImpactTicks lands in the one it arrives in.
        [TestCase(typeof(ChargeSystem), typeof(SkillExecutionSystem))]
        [TestCase(typeof(SkillImpactSystem), typeof(ChargeSystem))]
        [TestCase(typeof(EffectTickSystem), typeof(SkillImpactSystem))]
        // A projectile starts to fly in the tick it leaves; its hit joins the tick's other hits.
        [TestCase(typeof(ProjectileFlightSystem), typeof(SkillImpactSystem))]
        [TestCase(typeof(EffectLaunchSystem), typeof(SkillImpactSystem))]
        [TestCase(typeof(ProjectileFlightSystem), typeof(EffectLaunchSystem))]
        [TestCase(typeof(EffectTickSystem), typeof(ProjectileFlightSystem))]
        // Toggles after the tick's uses took their mana, before the effects tick and the mana regenerates.
        [TestCase(typeof(ToggleUpkeepSystem), typeof(SkillImpactSystem))]
        [TestCase(typeof(EffectTickSystem), typeof(ToggleUpkeepSystem))]
        // Regeneration after them.
        [TestCase(typeof(RegenerationSystem), typeof(EffectTickSystem))]
        public void InputAndActionGroups_DecisionsAndSwingsHaveFixedSlots(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>
        /// A push is shortened by the same final stats as the tick's stuns, before the stats are recalculated, and starts before
        /// the tick's deaths.
        /// </summary>
        [TestCase(typeof(ApplyPushSystem), typeof(ApplyEffectSystem))]
        [TestCase(typeof(Pit.Sim.Stats.RecalculateStatsSystem), typeof(ApplyPushSystem))]
        [TestCase(typeof(DeathSystem), typeof(ApplyPushSystem))]
        public void ResolveGroup_PushHasAFixedSlot(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>
        /// Every attack of the tick (an effect, a push, damage) calls the clan in that tick, a killing blow too, whose victim
        /// is gone after the deaths.
        /// </summary>
        [TestCase(typeof(CallForHelpSystem), typeof(ApplyEffectSystem))]
        [TestCase(typeof(CallForHelpSystem), typeof(ApplyPushSystem))]
        [TestCase(typeof(CallForHelpSystem), typeof(ApplyDamageSystem))]
        [TestCase(typeof(DeathSystem), typeof(CallForHelpSystem))]
        public void ResolveGroup_CallForHelpHasAFixedSlot(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>
        /// An enemy led out heals after the tick's damage and deaths: a blow that takes all it has still kills it, and the dead don't
        /// come back.
        /// </summary>
        [TestCase(typeof(HealLedOutSystem), typeof(ApplyDamageSystem))]
        [TestCase(typeof(HealLedOutSystem), typeof(DeathSystem))]
        public void ResolveGroup_LedOutHealsAfterTheDeaths(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>Only who lives through the tick finds a passage.</summary>
        [Test]
        public void ResolveGroup_PassagesFoundAfterTheDeaths()
        {
            Assert.That(GroupOf(typeof(FindPassageSystem)), Is.EqualTo(typeof(SimResolveGroup)));
            Assert.That(IsDeclaredAfter(typeof(FindPassageSystem), typeof(HealLedOutSystem)), Is.True);
        }

        /// <summary>
        /// Mana comes back with the tick's heals: capped at the maximum the tick's stats give, before the damage and the
        /// deaths. The settings of the stats window keep their slot after the crafts.
        /// </summary>
        [TestCase(typeof(RestoreManaSystem), typeof(Pit.Sim.Stats.RecalculateStatsSystem))]
        [TestCase(typeof(ApplyDamageSystem), typeof(RestoreManaSystem))]
        [TestCase(typeof(SetThresholdSystem), typeof(Pit.Sim.Crafting.CraftItemSystem))]
        [TestCase(typeof(SetSearchRadiusSystem), typeof(SetThresholdSystem))]
        [TestCase(typeof(SetAutoActionSystem), typeof(SetSearchRadiusSystem))]
        [TestCase(typeof(SetGroupTacticsSystem), typeof(SetAutoActionSystem))]
        public void ManaRestoreAndThresholds_HaveFixedSlots(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>
        /// A talk's event (TalkedEvent, made in the input group) is there for the quests' progress in the same tick; the clock takes
        /// the last tick's away before.
        /// </summary>
        [Test]
        public void TalkedEvent_MadeBeforeTheRewards()
        {
            Assert.That(GroupOf(typeof(CharacterDecisionSystem)), Is.EqualTo(typeof(SimInputGroup)));
            Assert.That(GroupOf(typeof(Pit.Sim.Quests.QuestProgressSystem)), Is.EqualTo(typeof(SimRewardGroup)));
            Assert.That(GroupOf(typeof(SimClockSystem)), Is.EqualTo(typeof(SimCommandGroup)));
            Assert.That(IsDeclaredAfter(typeof(SimRewardGroup), typeof(SimInputGroup)), Is.True);
            Assert.That(IsDeclaredAfter(typeof(SimInputGroup), typeof(SimCommandGroup)), Is.True);
        }

        /// <summary>A run sees who died in the tick, its boss and its group's last member alike, and which slots they left.</summary>
        [Test]
        public void RewardGroup_BossRunAfterTheDeaths()
        {
            Assert.That(GroupOf(typeof(BossRunSystem)), Is.EqualTo(typeof(SimRewardGroup)));
            Assert.That(IsDeclaredAfter(typeof(BossRunSystem), typeof(EnemyDeathSystem)), Is.True);
            Assert.That(IsDeclaredAfter(typeof(BossRunSystem), typeof(CharacterDeathSystem)), Is.True);
            Assert.That(IsDeclaredAfter(typeof(LevelUpSystem), typeof(BossRunSystem)), Is.True);
        }

        /// <summary>A dead enemy can still be read when its kill is recorded.</summary>
        [TestCase(typeof(RecordEnemiesSystem), typeof(KillRewardSystem))]
        [TestCase(typeof(EnemyDeathSystem), typeof(RecordEnemiesSystem))]
        public void RewardGroup_EnemiesRecordedBeforeTheyGo(Type later, Type earlier)
        {
            Assert.That(IsDeclaredAfter(later, earlier), Is.True, $"{later.Name} is not declared to run after {earlier.Name}");
        }

        /// <summary>Whatever a tick brought into a bag, the equipment or the stash is recorded in that tick.</summary>
        [Test]
        public void RewardGroup_ItemsRecordedAtTheEnd()
        {
            Assert.That(typeof(RecordItemsSystem).GetCustomAttribute<UpdateInGroupAttribute>().OrderLast, Is.True);
            Assert.That(IsDeclaredAfter(typeof(GroundItemDespawnSystem), typeof(RecordItemsSystem)), Is.True);
        }

        /// <summary>A location that a group came to this tick is awake before its due enemies are made and anybody decides.</summary>
        [Test]
        public void InputGroup_LocationsThawBeforeTheSpawn()
        {
            Assert.That(GroupOf(typeof(FreezeLocationsSystem)), Is.EqualTo(typeof(SimInputGroup)));
            Assert.That(IsDeclaredAfter(typeof(EnemySpawnSystem), typeof(FreezeLocationsSystem)), Is.True);
            foreach (var system in new[] { typeof(FreezeLocationsSystem), typeof(EnemySpawnSystem) })
            {
                Assert.That(system.GetCustomAttribute<UpdateInGroupAttribute>().OrderFirst, Is.True, $"{system.Name}: before every system of the group that isn't");
            }
        }

        private Type GroupOf(Type system)
        {
            return system.GetCustomAttribute<UpdateInGroupAttribute>().GroupType;
        }

        /// <summary>True when a chain of UpdateAfter/UpdateBefore attributes puts <paramref name="later"/> after <paramref name="earlier"/>.</summary>
        private bool IsDeclaredAfter(Type later, Type earlier)
        {
            var systems = typeof(RejoinGroupSystem).Assembly.GetTypes();
            var seen = new HashSet<Type> { later };
            var pending = new Queue<Type>();
            pending.Enqueue(later);
            while (pending.Count > 0)
            {
                foreach (var predecessor in Predecessors(pending.Dequeue(), systems))
                {
                    if (predecessor == earlier)
                    {
                        return true;
                    }

                    if (seen.Add(predecessor))
                    {
                        pending.Enqueue(predecessor);
                    }
                }
            }

            return false;
        }

        /// <summary>The systems declared to run right before this one: its UpdateAfter targets and those with UpdateBefore it.</summary>
        private IEnumerable<Type> Predecessors(Type system, Type[] systems)
        {
            var after = system.GetCustomAttributes<UpdateAfterAttribute>().Select(attribute => attribute.SystemType);
            var before = systems.Where(other => other.GetCustomAttributes<UpdateBeforeAttribute>().Any(attribute => attribute.SystemType == system));
            return after.Concat(before);
        }
    }
}
