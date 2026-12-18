using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Roster
{
    /// <summary>The debug panel's heal request: a test tool that makes a group in a location whole again.</summary>
    public sealed class HealGroupTests
    {
        [Test]
        public void Heal_LivingMembers_FullHealth_EffectsKept()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b");
            var outsider = SendParty(sim, "arena", "c")[0];
            sim.SetLevel(heroes[0], 3);
            sim.Tick();
            SetHealth(sim, heroes[0], 7);
            SetHealth(sim, heroes[1], 1);
            SetHealth(sim, outsider, 7);
            var effect = new ContentId("rage_fx");
            sim.EntityManager.GetBuffer<ActiveEffect>(heroes[0]).Add(new ActiveEffect { EffectId = effect, RemainingTicks = 50 });
            sim.EntityManager.GetBuffer<StatModifier>(heroes[0]).Add(new StatModifier { Stat = StatType.Attack, Percent = 30, SourceEffectId = effect });

            Heal(sim, GroupOf(sim, heroes[0]));

            Assert.That(Reasons(sim), Is.Empty);
            Assert.That(HealthOf(sim, heroes[0]), Is.EqualTo(120), "the maximum of its level");
            Assert.That(HealthOf(sim, heroes[1]), Is.EqualTo(100));
            Assert.That(HealthOf(sim, outsider), Is.EqualTo(7), "another group's member in the same location");
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(heroes[0])[0].EffectId, Is.EqualTo(effect));
            Assert.That(sim.EntityManager.GetBuffer<StatModifier>(heroes[0]).Length, Is.EqualTo(1));
            Assert.That(sim.CountEntitiesWith<HealGroupRequest>(), Is.EqualTo(0), "the request is used up");
        }

        [Test]
        public void Heal_FallenMembers_RaisedLikeRejoin_WithoutDelay_BodiesGone()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = KillTwoOfThree(sim, rejoinDelayTicks: 1000);
            var group = GroupOf(sim, heroes[0]);
            sim.Rejoin(group);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "No fallen member is ready to rejoin yet." }), "precondition: Rejoin would wait");

            Heal(sim, group);

            Assert.That(Reasons(sim), Is.Empty);
            Assert.That(sim.Bodies(), Is.Empty);
            for (int i = 0; i < 2; i++)
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[i]), Is.False);
                Assert.That(HealthOf(sim, heroes[i]), Is.EqualTo(100));
                Assert.That(sim.EntityManager.IsComponentEnabled<Rejoining>(heroes[i]), Is.True, "on its way back to its group");
            }

            Assert.That(math.distance(sim.LocalPosition(heroes[0]), new float2(1.5f, 1.5f)), Is.LessThan(0.01f), "at the entry");
            sim.AssertNoBodyLeaks();

            // The same deaths with no delay and a Rejoin end in the same state.
            using var rejoined = new SimTestWorld(decisions: false);
            var others = KillTwoOfThree(rejoined, rejoinDelayTicks: 0);
            rejoined.Tick();
            rejoined.Rejoin(GroupOf(rejoined, others[0]));
            Assert.That(new SimStateHasher().Hash(sim), Is.EqualTo(new SimStateHasher().Hash(rejoined)), "raised as Rejoin raises");
        }

        [Test]
        public void Heal_WipedGroup_AllRaised()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b");
            foreach (var hero in heroes)
            {
                sim.RequestDamage(hero, 1000);
            }

            sim.Tick();
            Assert.That(sim.Bodies().Length, Is.EqualTo(2), "precondition: the group is wiped");

            Heal(sim, GroupOf(sim, heroes[0]));

            Assert.That(Reasons(sim), Is.Empty);
            Assert.That(sim.Bodies(), Is.Empty);
            Assert.That(heroes.Select(hero => HealthOf(sim, hero)), Is.EqualTo(new[] { 100, 100 }));
            sim.AssertNoBodyLeaks();
        }

        /// <summary>Rejoin takes the one past the delay, the heal the other: each is raised once, by one of them.</summary>
        [Test]
        public void Heal_AndRejoinSameTick_RaisedOnce()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b", "c");
            var group = GroupOf(sim, heroes[0]);
            SetRejoinDelay(sim, 5);
            Kill(sim, heroes[0]);
            sim.Tick(5);
            Kill(sim, heroes[1]);
            SetHealth(sim, heroes[2], 40);

            sim.Queue(new HealGroupRequest { Group = group });
            sim.Rejoin(group);

            Assert.That(Reasons(sim), Is.Empty);
            Assert.That(sim.Bodies(), Is.Empty);
            Assert.That(heroes.Select(hero => HealthOf(sim, hero)), Is.EqualTo(new[] { 100, 100, 100 }));
            sim.AssertNoBodyLeaks();

            Kill(sim, heroes[0]);
            sim.Tick(5);
            sim.Queue(new HealGroupRequest { Group = group });
            sim.Rejoin(group);

            Assert.That(Reasons(sim), Is.EqualTo(new[] { "Everyone is whole." }), "Rejoin raised the only one down");
            Assert.That(HealthOf(sim, heroes[0]), Is.EqualTo(100));
            sim.AssertNoBodyLeaks();
        }

        /// <summary>
        /// Rejoin and the heal each start their formation at the entry point, so the two members they raise in one tick
        /// arrive on the same spot; physics pushes them apart, with nobody ordering them to move.
        /// </summary>
        [Test]
        public void Heal_AndRejoinSameTick_RaisedMembersPushedApart()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b", "c");
            var group = GroupOf(sim, heroes[0]);
            sim.Teleport(heroes[2], new float2(8.5f, 8.5f));
            SetRejoinDelay(sim, 5);
            Kill(sim, heroes[0]);
            sim.Tick(5);
            Kill(sim, heroes[1]);

            sim.Queue(new HealGroupRequest { Group = group });
            sim.Rejoin(group);

            float bodies = sim.EntityManager.GetComponentData<BodyRadius>(heroes[0]).Value + sim.EntityManager.GetComponentData<BodyRadius>(heroes[1]).Value;
            Assert.That(Reasons(sim), Is.Empty);
            Assert.That(Distance(sim, heroes[0], heroes[1]), Is.LessThan(bodies), "precondition: they arrive inside each other");

            sim.Tick(20);

            Assert.That(Distance(sim, heroes[0], heroes[1]), Is.GreaterThanOrEqualTo(bodies - 0.02f), "they stand apart");
        }

        [Test]
        public void Heal_GroupInHub_AllWhole_MissingGroup_Rejected()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();
            var inHub = sim.CreateGroup(sim.Hire("b", "warrior"));

            Heal(sim, inHub);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "The group is in the village." }));

            Heal(sim, GroupOf(sim, hero));
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "Everyone is whole." }));

            Heal(sim, Entity.Null);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "Group does not exist." }), "no group");

            Heal(sim, hero);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "Group does not exist." }), "a character is not a group");
            Assert.That(sim.CountEntitiesWith<HealGroupRequest>(), Is.EqualTo(0), "every request is used up");
        }

        [Test]
        public void Heal_SameGroupTwiceInTick_SecondRejected()
        {
            using var sim = new SimTestWorld(decisions: false);
            var dead = sim.CreateDeadMember();
            var living = sim.FindCharacter("b");
            var group = GroupOf(sim, dead);
            SetHealth(sim, living, 10);

            sim.Queue(new HealGroupRequest { Group = group });
            Heal(sim, group);

            Assert.That(Reasons(sim), Is.EqualTo(new[] { "Group already healed this tick." }));
            Assert.That(HealthOf(sim, dead), Is.EqualTo(100));
            Assert.That(HealthOf(sim, living), Is.EqualTo(100));
            sim.AssertNoBodyLeaks();
        }

        /// <summary>Three warriors in the arena, "a" and "b" killed there, "c" alive far from the entry.</summary>
        private Entity[] KillTwoOfThree(SimTestWorld sim, int rejoinDelayTicks)
        {
            SetRejoinDelay(sim, rejoinDelayTicks);
            var heroes = SendParty(sim, "arena", "a", "b", "c");
            sim.Teleport(heroes[2], new float2(8.5f, 8.5f));
            sim.RequestDamage(heroes[0], 1000);
            sim.RequestDamage(heroes[1], 1000);
            sim.Tick();
            Assert.That(sim.Bodies().Length, Is.EqualTo(2), "precondition: two bodies");
            return heroes;
        }

        private void SetRejoinDelay(SimTestWorld sim, int ticks)
        {
            var config = sim.GetSingleton<SimConfig>();
            config.RejoinDelayTicks = ticks;
            sim.SetSingleton(config);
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

        private void Heal(SimTestWorld sim, Entity group)
        {
            sim.Queue(new HealGroupRequest { Group = group });
            sim.Tick();
        }

        private void Kill(SimTestWorld sim, Entity unit)
        {
            sim.RequestDamage(unit, 1000);
            sim.Tick();
        }

        private void SetHealth(SimTestWorld sim, Entity unit, int health)
        {
            sim.EntityManager.SetComponentData(unit, new Health { Current = health });
        }

        private float Distance(SimTestWorld sim, Entity one, Entity other)
        {
            return math.distance(sim.LocalPosition(one), sim.LocalPosition(other));
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Health>(unit).Current;
        }

        /// <summary>The reasons of this tick's rejections.</summary>
        private string[] Reasons(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
            using var events = query.ToComponentDataArray<CommandRejectedEvent>(Allocator.Temp);
            return events.ToArray().Select(rejection => rejection.Reason.ToString()).ToArray();
        }
    }
}
