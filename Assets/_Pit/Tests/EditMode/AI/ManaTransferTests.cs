using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// Whom autobattle gives mana to (<see cref="ManaTransferContent"/>): a giver with the looped skill and two more in one group in
    /// the arena, all with 100 mana at most and a threshold of 30%.
    /// </summary>
    public sealed class ManaTransferTests
    {
        /// <summary>The lower share of its own maximum goes first, neither the first in the group's order nor the one with the fewest points.</summary>
        [Test]
        public void Autobattle_LowestShareFirst([Values] bool isLast)
        {
            using var sim = CreateWorld();
            var (giver, first, second) = GiverAndTwo(sim);
            var (lower, other) = isLast ? (second, first) : (first, second);
            sim.AddModifier(lower, StatType.MaxMana, 100);
            sim.Tick();
            sim.SetMana(lower, 24);
            sim.SetMana(other, 20);

            sim.Tick();

            AssertGiven(sim, giver, lower);
            Assert.That((ManaOf(sim, lower), ManaOf(sim, other)), Is.EqualTo((24 + ManaTransferContent.ManaAmount, 20)), "12% against 20%");
        }

        /// <summary>The order the group lists them in doesn't break a tie, the lower id does, as for a heal.</summary>
        [Test]
        public void Autobattle_Tie_LowerIdWins([Values] bool isLowerIdLast)
        {
            using var sim = CreateWorld();
            var (giver, first, second) = GiverAndTwo(sim, isLowerIdLast);
            var lower = isLowerIdLast ? second : first;
            Assert.That(IdOf(sim, lower), Is.EqualTo(math.min(IdOf(sim, first), IdOf(sim, second))), "precondition");
            sim.SetMana(first, 10);
            sim.SetMana(second, 10);

            sim.Tick();

            AssertGiven(sim, giver, lower);
        }

        /// <summary>One at its own threshold needs none, however little it has.</summary>
        [Test]
        public void Autobattle_EachMembersOwnThreshold()
        {
            using var sim = CreateWorld();
            var (giver, first, second) = GiverAndTwo(sim);
            sim.SetManaThreshold(first, 10);
            sim.SetManaThreshold(second, 80);
            sim.SetMana(first, 10);
            sim.SetMana(second, 79);

            sim.Tick();

            AssertGiven(sim, giver, second);
        }

        /// <summary>At its own threshold the giver gives, just below it keeps its mana and the next slot goes on.</summary>
        [Test]
        public void Autobattle_GiverAtOrBelowItsThreshold([Values] bool isBelow)
        {
            using var sim = CreateWorld();
            var (giver, first, _) = GiverAndTwo(sim);
            sim.PutOnBar(giver, 1, ManaTransferContent.AllyHeal, isLooped: true);
            sim.EntityManager.SetHealth(first, 10);
            sim.SetMana(giver, isBelow ? 29 : 30);
            sim.SetMana(first, 10);

            sim.Tick();

            AssertSwung(sim, giver, isBelow ? ManaTransferContent.AllyHeal : ManaTransferContent.Transfer, first);
            Assert.That(ManaOf(sim, giver), Is.EqualTo(isBelow ? 29 : 30 - ManaTransferContent.ManaCost));
        }

        /// <summary>A gift that costs nothing is no reason to keep one's own mana, and never goes to oneself, though lowest.</summary>
        [Test]
        public void Autobattle_FreeGift_GivenBelowTheGiversThreshold()
        {
            var content = new ManaTransferContent().Add(new TestContent().Create());
            content.Skills.Find(skill => skill.Key == ManaTransferContent.Transfer).ManaCost = 0;
            using var sim = new SimTestWorld(content);
            var (giver, first, _) = GiverAndTwo(sim);
            sim.SetMana(giver, 5);
            sim.SetMana(first, 10);

            sim.Tick();

            AssertGiven(sim, giver, first);
        }

        /// <summary>One who knows the skill at any level is passed over, though it has the least.</summary>
        [Test]
        public void Autobattle_KnowerPassedOver([Values(1, 3)] int level)
        {
            using var sim = CreateWorld();
            var (giver, first, second) = GiverAndTwo(sim);
            sim.SetKnownLevel(first, ManaTransferContent.Transfer, level);
            sim.SetMana(first, 0);
            sim.SetMana(second, 20);

            sim.Tick();

            AssertGiven(sim, giver, second);
        }

        /// <summary>
        /// A group of nobody but givers, the two others low or all three (Review Focus 2): nobody gives or even tries, and they fight
        /// on with their basic attack.
        /// </summary>
        [Test]
        public void Autobattle_OnlyGivers_NobodyTries_TheyFightOn([Values] bool isEveryoneLow)
        {
            using var sim = CreateWorld();
            var (giver, first, second) = GiverAndTwo(sim);
            var givers = new[] { giver, first, second };
            foreach (var other in new[] { first, second })
            {
                sim.SetKnownLevel(other, ManaTransferContent.Transfer, 1);
                sim.PutOnBar(other, 0, ManaTransferContent.Transfer, isLooped: true);
                sim.SetMana(other, 20);
            }

            sim.SetMana(giver, isEveryoneLow ? 20 : 100);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(3.5f, 1.5f));
            for (int tick = 0; tick < 600 && sim.EntityManager.Exists(rat); tick++)
            {
                sim.Tick();
                var tried = givers.Select(character => sim.EntityManager.GetComponentData<LastSkillResult>(character).SkillId);
                Assert.That(tried, Has.None.EqualTo(new ContentId(ManaTransferContent.Transfer)), $"tick {tick}");
            }

            Assert.That(sim.EntityManager.Exists(rat), Is.False, "fought to death");
        }

        /// <summary>One who knows it takes none at the swing's start either, at any level and in reach or not; the giver itself too.</summary>
        [Test]
        public void SwingStart_KnowerOrOneself_Refused([Values] bool isOneself, [Values] bool isInReach)
        {
            using var sim = new SimTestWorld(new ManaTransferContent().Add(new TestContent().Create()), decisions: false);
            var (giver, first, _) = GiverAndTwo(sim);
            sim.SetKnownLevel(first, ManaTransferContent.Transfer, 2);
            sim.Teleport(first, isInReach ? new float2(2.5f, 1.5f) : new float2(8.5f, 8.5f));
            sim.SetMana(giver, 50);

            sim.OrderSkill(giver, ManaTransferContent.Transfer, isOneself ? giver : first);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(giver).Value, Is.EqualTo(SkillUseResult.TargetKnowsSkill));
            Assert.That(ManaOf(sim, giver), Is.EqualTo(50));
        }

        private SimTestWorld CreateWorld()
        {
            return new SimTestWorld(new ManaTransferContent().Add(new TestContent().Create()));
        }

        /// <summary>In the group's order: one with nothing but the looped gift on its bar, and two with empty bars.</summary>
        private (Entity Giver, Entity First, Entity Second) GiverAndTwo(SimTestWorld sim, bool isLowerIdLast = false)
        {
            var giver = sim.Hire("giver", "warrior");
            var hired = new[] { sim.Hire("a", "warrior"), sim.Hire("b", "warrior") };
            var (first, second) = isLowerIdLast ? (hired[1], hired[0]) : (hired[0], hired[1]);
            foreach (var character in new[] { giver, first, second })
            {
                var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(character);
                for (int slot = 0; slot < bar.Length; slot++)
                {
                    bar[slot] = default;
                }
            }

            sim.SetKnownLevel(giver, ManaTransferContent.Transfer, 1);
            sim.SetKnownLevel(giver, ManaTransferContent.AllyHeal, 1);
            sim.PutOnBar(giver, 0, ManaTransferContent.Transfer, isLooped: true);
            sim.SendGroup(sim.CreateGroup(giver, first, second), "arena");
            return (giver, first, second);
        }

        private int ManaOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Mana>(unit).Current;
        }

        private ulong IdOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<PersistentId>(unit).Value;
        }

        private void AssertGiven(SimTestWorld sim, Entity giver, Entity member)
        {
            AssertSwung(sim, giver, ManaTransferContent.Transfer, member);
        }

        /// <summary>The unit started this skill in this tick, on this member.</summary>
        private void AssertSwung(SimTestWorld sim, Entity unit, string skillKey, Entity member)
        {
            var swing = sim.EntityManager.GetComponentData<Swing>(unit);
            Assert.That((swing.SkillId, swing.Target, swing.StartTick), Is.EqualTo((new ContentId(skillKey), member, sim.CurrentTick)));
        }
    }
}
