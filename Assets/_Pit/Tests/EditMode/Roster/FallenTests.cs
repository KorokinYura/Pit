using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Roster
{
    /// <summary>A character that dies stays in its group as fallen until it rejoins (Yura, 2026-12-05).</summary>
    public sealed class FallenTests
    {
        [Test]
        public void Death_KeepsMembershipAndFalls()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);

            Kill(sim, heroes[0]);

            var entities = sim.EntityManager;
            Assert.That(entities.HasComponent<LocalTransform>(heroes[0]), Is.False, "no longer a unit");
            Assert.That(entities.GetComponentData<GroupMember>(heroes[0]).Group, Is.EqualTo(group));
            Assert.That(Members(sim, group), Is.EqualTo(heroes));
            Assert.That(entities.IsComponentEnabled<Fallen>(heroes[0]), Is.True);
            Assert.That(entities.GetComponentData<Fallen>(heroes[0]).Tick, Is.EqualTo(sim.CurrentTick), "the tick it died in");
            Assert.That(entities.IsComponentEnabled<Fallen>(heroes[1]), Is.False);
            Assert.That(entities.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")), "b still lives there");
        }

        /// <summary>
        /// The last living member's death leaves the group in its location, everyone fallen (Yura, 2026-12-08); a recall
        /// then brings it to the hub with nobody fallen, and the next send gives everyone the real full health (an effect
        /// that lowered b's MaxHp ended with its death).
        /// </summary>
        [Test]
        public void LastLivingMemberDies_GroupStays_RecallAndSendAtFullHealth()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);
            sim.EntityManager.GetBuffer<StatModifier>(heroes[1]).Add(new StatModifier { Stat = StatType.MaxHp, Flat = -50, SourceEffectId = new ContentId("battle_cry_fx") });
            sim.EntityManager.SetComponentEnabled<StatsDirty>(heroes[1], true);
            sim.Tick();

            Kill(sim, heroes[1]);

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
            Assert.That(Members(sim, group), Is.EqualTo(heroes));
            foreach (var hero in heroes)
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True);
                Assert.That(sim.EntityManager.GetComponentData<GroupMember>(hero).Group, Is.EqualTo(group));
            }

            sim.Recall(group);
            sim.SendGroup(group, "arena");

            foreach (var hero in heroes)
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.False);
                Assert.That(sim.EntityManager.HasComponent<LocalTransform>(hero), Is.True);
                Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(100));
            }
        }

        [Test]
        public void LastTwoLivingDieInOneTick_GroupStays_EveryoneLies()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b", "c");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);
            var firstBody = sim.EntityManager.GetComponentData<Fallen>(heroes[0]).Body;

            sim.RequestDamage(heroes[1], 1000);
            sim.RequestDamage(heroes[2], 1000);
            sim.Tick();

            Assert.That(sim.CountEntitiesWith<FallenBody>(), Is.EqualTo(3), "a's earlier body and one for each of this tick");
            Assert.That(sim.EntityManager.GetComponentData<Fallen>(heroes[0]).Body, Is.EqualTo(firstBody));
            sim.AssertNoBodyLeaks();

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
            Assert.That(Members(sim, group), Is.EqualTo(heroes));
            Assert.That(sim.EntityManager.GetComponentData<Fallen>(heroes[0]).Tick, Is.EqualTo(sim.CurrentTick - 1), "a fell a tick earlier");
            for (int i = 1; i < heroes.Length; i++)
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[i]), Is.True);
                Assert.That(sim.EntityManager.GetComponentData<Fallen>(heroes[i]).Tick, Is.EqualTo(sim.CurrentTick));
                Assert.That(sim.EntityManager.HasComponent<LocalTransform>(heroes[i]), Is.False);
            }
        }

        /// <summary>
        /// The rejoin plays back in the command group, before damage and death outcomes of the same tick, so the rejoined
        /// member is a living unit when the last other member dies: it stays alive with full health, and only the dead
        /// one falls.
        /// </summary>
        [Test]
        public void Rejoin_InTheTickTheLastLivingMemberDies_GroupStaysWithTheRejoined()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);
            var firstBody = sim.EntityManager.GetComponentData<Fallen>(heroes[0]).Body;

            sim.RequestDamage(heroes[1], 1000);
            sim.Rejoin(group);

            Assert.That(sim.EntityManager.Exists(firstBody), Is.False, "the rejoined member's body is gone");
            Assert.That(sim.CountEntitiesWith<FallenBody>(), Is.EqualTo(1));
            var body = sim.EntityManager.GetComponentData<Fallen>(heroes[1]).Body;
            Assert.That(sim.EntityManager.GetComponentData<FallenBody>(body).Character, Is.EqualTo(heroes[1]), "the one body is b's");
            sim.AssertNoBodyLeaks();

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[0]), Is.False);
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(heroes[0]), Is.True);
            Assert.That(sim.EntityManager.GetComponentData<Health>(heroes[0]).Current, Is.EqualTo(100));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[1]), Is.True);
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(heroes[1]), Is.False);
        }

        [Test]
        public void Rejoin_PlacesFallenAtEntryWithFullHealth()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b", "c");
            var group = GroupOf(sim, heroes[0]);
            sim.Teleport(heroes[2], new float2(6.5f, 6.5f));
            sim.EntityManager.SetComponentData(heroes[2], new Health { Current = 40 });
            sim.Tick();
            var livingPosition = sim.LocalPosition(heroes[2]);
            sim.RequestDamage(heroes[0], 1000);
            sim.RequestDamage(heroes[1], 1000);
            sim.Tick();

            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            AssertNear(sim.LocalPosition(heroes[0]), new float2(1.5f, 1.5f));
            AssertNear(sim.LocalPosition(heroes[1]), new float2(0.7f, 1.5f));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[i]), Is.False);
                Assert.That(sim.EntityManager.GetComponentData<Health>(heroes[i]).Current, Is.EqualTo(100));
                Assert.That(sim.EntityManager.IsComponentEnabled<Dead>(heroes[i]), Is.False);
                Assert.That(sim.EntityManager.GetSharedComponent<Pit.Sim.Locations.LocationId>(heroes[i]).Index, Is.EqualTo(2));
            }

            AssertNear(sim.LocalPosition(heroes[2]), livingPosition);
            Assert.That(sim.EntityManager.GetComponentData<Health>(heroes[2]).Current, Is.EqualTo(40), "living members are untouched");
        }

        /// <summary>
        /// Rejoin runs right after recalls, before every hub command of the tick: a hub action that would change the
        /// rejoining character's stats (learning a +MaxHp passive) sees it out in the location and is rejected, so it
        /// arrives with the stats it is placed with, at full health.
        /// </summary>
        [Test]
        public void Rejoin_WithStatChangingHubActionInTheSameTick_ArrivesAtFullHealth()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);
            sim.SetLevel(heroes[0], 2);
            sim.Gold = 1000;
            sim.Tick();
            var learn = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(learn, new LearnSkillRequest { Character = heroes[0], SkillId = new ContentId("toughness") });

            sim.Rejoin(group);

            var finalStats = sim.EntityManager.GetComponentData<FinalStats>(heroes[0]).Value;
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(heroes[0]), Is.True, "rejoined");
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1), "learning is for the hub");
            Assert.That(finalStats.MaxHp, Is.EqualTo(110));
            Assert.That(sim.EntityManager.GetComponentData<Health>(heroes[0]).Current, Is.EqualTo(finalStats.MaxHp));
        }

        /// <summary>
        /// Rejoin runs before item commands and raises the member in its own playback, so an own inventory → equipment
        /// move requested in the Rejoin tick finds it alive in the location and equips (a field equip after arrival).
        /// </summary>
        [Test]
        public void Rejoin_WithOwnInventoryToEquipmentMoveInTheSameTick_Equips()
        {
            using var sim = new SimTestWorld();
            var config = sim.GetSingleton<SimConfig>();
            config.RejoinDelayTicks = 3;
            sim.SetSingleton(config);
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);
            sim.Tick(3);
            int helmet = default(EquipmentLayout).SlotOf(EquipmentSlotKind.Helmet);
            sim.Put(sim.InventoryOf(heroes[0]), 0, "leather_cap", 1);
            var move = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(move, new MoveItemRequest { From = sim.InventoryOf(heroes[0]), FromSlot = 0, ItemId = new ContentId("leather_cap"), To = sim.EquipmentOf(heroes[0]), ToSlot = helmet });

            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[0]), Is.False, "rejoined");
            Assert.That(sim.SeenStack(sim.EquipmentOf(heroes[0]), helmet).ItemId, Is.EqualTo(new ContentId("leather_cap")));
            Assert.That(sim.SeenStack(sim.InventoryOf(heroes[0]), 0).IsEmpty, Is.True);
        }

        /// <summary>Cooldowns are ready ticks kept on the character: death and Rejoin don't reset them (Yura, 2026-12-06).</summary>
        [Test]
        public void Cooldowns_SurviveDeathAndRejoin()
        {
            using var sim = new SimTestWorld();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            // b never casts again, so only a's own cooldown decides whether the buff comes back.
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(heroes[1]);
            bar[0] = default;
            uint readyTick = ReadyTick(sim, heroes[0], "battle_cry");
            Assert.That(readyTick, Is.GreaterThan(sim.CurrentTick + 100), "battle_cry was cast when the group arrived");

            Kill(sim, heroes[0]);
            sim.Rejoin(group);

            Assert.That(ReadyTick(sim, heroes[0], "battle_cry"), Is.EqualTo(readyTick));
            Assert.That(HasEffect(sim, heroes[0], "battle_cry_fx"), Is.False, "not cast again before its ready tick");
        }

        /// <summary>Recalling and sending the group again doesn't reset cooldowns either (Yura, 2026-12-06).</summary>
        [Test]
        public void Cooldowns_SurviveRecallAndSend()
        {
            using var sim = new SimTestWorld();
            var heroes = SendParty(sim, "arena", "a");
            var group = GroupOf(sim, heroes[0]);
            uint readyTick = ReadyTick(sim, heroes[0], "battle_cry");

            sim.Recall(group);
            Assert.That(ReadyTick(sim, heroes[0], "battle_cry"), Is.EqualTo(readyTick), "kept in the hub");
            sim.SendGroup(group, "arena");

            Assert.That(ReadyTick(sim, heroes[0], "battle_cry"), Is.EqualTo(readyTick));
            Assert.That(HasEffect(sim, heroes[0], "battle_cry_fx"), Is.False, "not cast again before its ready tick");
        }

        [Test]
        public void Rejoin_GroupInHub_Rejected()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));

            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        [Test]
        public void Rejoin_NoFallenMember_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a");

            sim.Rejoin(GroupOf(sim, heroes[0]));

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        [Test]
        public void Rejoin_TwiceInOneTick_SecondRejected()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);
            var extra = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(extra, new RejoinGroupRequest { Group = group });

            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[0]), Is.False);
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(heroes[0]), Is.True);
        }

        [Test]
        public void Rejoin_BeforeDelay_Rejected_AfterIt_OnlyMembersPastTheDelay()
        {
            using var sim = new SimTestWorld();
            var config = sim.GetSingleton<SimConfig>();
            config.RejoinDelayTicks = 5;
            sim.SetSingleton(config);
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b", "c");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);
            sim.Tick(2);
            Kill(sim, heroes[1]);

            // a fell 4 ticks before this request is handled, b 1.
            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[0]), Is.True);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[1]), Is.True);

            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[0]), Is.False);
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(heroes[0]), Is.True);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[1]), Is.True, "b fell too recently");
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(heroes[1]), Is.False);
        }

        [Test]
        public void Recall_ClearsFallen()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);

            sim.Recall(group);

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(Members(sim, group), Is.EqualTo(heroes));
            foreach (var hero in heroes)
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.False);
                Assert.That(sim.EntityManager.HasComponent<LocalTransform>(hero), Is.False);
            }

            sim.SendGroup(group, "arena");

            Assert.That(heroes.All(hero => sim.EntityManager.HasComponent<LocalTransform>(hero)), Is.True, "the whole group goes out again");
        }

        [Test]
        public void Disband_GroupInLocationWithFallen_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);

            sim.Disband(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.Exists(group), Is.True);
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(heroes[0]).Group, Is.EqualTo(group));
        }

        [Test]
        public void CreateGroup_WithFallenCharacter_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);

            var other = sim.CreateGroup(heroes[0]);

            Assert.That(other, Is.EqualTo(Entity.Null));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(heroes[0]).Group, Is.EqualTo(group));
        }

        [Test]
        public void FallenCharacter_CountsTowardTheActiveLimit()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            sim.ActiveCharacterLimit = 2;
            Kill(sim, heroes[0]);

            var other = sim.CreateGroup(sim.Hire("c", "warrior"));

            Assert.That(other, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void ManualOrder_ToFallenCharacter_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            sim.Observe(group);
            sim.SetControlMode(heroes[0], ControlMode.Manual);
            Kill(sim, heroes[0]);

            var request = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(request, new ManualMoveRequest { Character = heroes[0], Position = new float2(3f, 3f) });
            sim.Tick();

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        /// <summary>
        /// A fallen character lies in its group's location, not in the hub: it takes no items from the stash until its
        /// group is back in the hub (here by a recall), where it is alive again like the rest.
        /// </summary>
        [Test]
        public void FallenCharacter_TakesItemsOnlyOnceItsGroupIsInTheHub()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            Kill(sim, heroes[0]);
            sim.Put(sim.InventoryOf(sim.Stash), 0, "rat_tail", 3);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(heroes[0]), 0);
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1), "a is dead in the arena");
            Assert.That(sim.SeenStack(sim.InventoryOf(heroes[0]), 0).IsEmpty, Is.True);

            sim.Recall(GroupOf(sim, heroes[0]));
            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(heroes[0]), 0);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            Assert.That(sim.SeenStack(sim.InventoryOf(heroes[0]), 0).Count, Is.EqualTo(3));
        }

        /// <summary>Hires warriors with the given names in order, groups them and sends the group to the location.</summary>
        private Entity[] SendParty(SimTestWorld sim, string locationKey, params string[] names)
        {
            var heroes = names.Select(name => sim.Hire(name, "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), locationKey);
            return heroes;
        }

        private Entity GroupOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(character).Group;
        }

        private Entity[] Members(SimTestWorld sim, Entity group)
        {
            return sim.EntityManager.GetBuffer<GroupMemberEntry>(group).AsNativeArray().ToArray().Select(member => member.Character).ToArray();
        }

        private void Kill(SimTestWorld sim, Entity unit)
        {
            sim.RequestDamage(unit, 1000);
            sim.Tick();
        }

        /// <summary>The tick a skill is ready again for the character; 0 when it has no cooldown entry (never used).</summary>
        private uint ReadyTick(SimTestWorld sim, Entity character, string skillKey)
        {
            if (!sim.EntityManager.HasBuffer<SkillCooldown>(character))
            {
                return 0;
            }

            var id = new ContentId(skillKey);
            var entry = sim.EntityManager.GetBuffer<SkillCooldown>(character).AsNativeArray().ToArray().FirstOrDefault(cooldown => cooldown.SkillId == id);
            return entry.ReadyTick;
        }

        private bool HasEffect(SimTestWorld sim, Entity unit, string effectKey)
        {
            var id = new ContentId(effectKey);
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray().Any(effect => effect.EffectId == id);
        }

        private void AssertNear(float2 actual, float2 expected)
        {
            Assert.That(math.distance(actual, expected), Is.LessThan(0.01f), $"{actual} is not near {expected}");
        }
    }
}
