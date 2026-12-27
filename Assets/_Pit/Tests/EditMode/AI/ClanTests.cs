using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Movement;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// An attacked enemy with a clan calls those of its clan near it, who go for its attacker (CallForHelpSystem). The test's rats
    /// are passive, of the clan "pack", come from 3 tiles away (edge to edge: 3.6 between the centers), walk 0.025 tiles a tick and
    /// have 100 000 health, as the warriors have, who decide nothing and stand beyond everybody's aggro range. Retaliation lasts 50
    /// ticks.
    /// </summary>
    public sealed class ClanTests
    {
        private const string Field = "field";
        private const string Rat = "rat";
        /// <summary>Of the rat's clan, but comes from 6 tiles away.</summary>
        private const string Scout = "scout";
        /// <summary>Of another clan, comes from 6 tiles away.</summary>
        private const string Stranger = "stranger";
        private const string Loner = "loner";
        private const int SturdyHp = 100_000;
        private const int RetaliationTicks = 50;
        private static readonly float2 Center = new float2(10.5f, 10.5f);
        private static readonly float2 Near = Center + new float2(0f, 3f);
        /// <summary>In reach of <see cref="Near"/>, out of reach of <see cref="Center"/>.</summary>
        private static readonly float2 Further = Center + new float2(0f, 6f);
        private static readonly float2 HeroPlace = new float2(1.5f, 10.5f);
        private static readonly float2 OtherHeroPlace = new float2(1.5f, 6.5f);

        public enum Attack
        {
            Damage,
            Push,
            FailedDebuff,
        }

        [Test]
        public void PassiveMember_GoesForTheAttackerOfAnother([Values] Attack attack)
        {
            using var sim = NewSim();
            var hero = Send(sim, HeroPlace)[0];
            var (caller, helper) = (Spawn(sim, Rat, Center), Spawn(sim, Rat, Near));
            sim.Tick(5);
            Assert.That(TargetOf(sim, helper), Is.EqualTo(Entity.Null), "precondition: calm");

            Request(sim, caller, hero, attack);
            sim.Tick();
            Assert.That(AttackerOf(sim, helper), Is.EqualTo(new LastAttacker { Unit = hero, Tick = sim.CurrentTick }));
            sim.Tick();

            Assert.That(TargetOf(sim, helper), Is.EqualTo(hero));
        }

        /// <summary>The one it calls was not there when the poison landed.</summary>
        [Test]
        public void LaterHitOfAPoison_Calls()
        {
            using var sim = NewSim();
            var hero = Send(sim, HeroPlace)[0];
            var caller = Spawn(sim, Rat, Center);
            sim.Queue(new ApplyEffectRequest { Target = caller, Source = hero, EffectId = new ContentId("poison"), ChancePermille = 1000, Level = 1, PowerPercent = 100 });
            sim.Tick();
            var helper = Spawn(sim, Rat, Near);

            int health = sim.EntityManager.HealthOf(caller);
            for (int tick = 0; tick < RetaliationTicks && sim.EntityManager.HealthOf(caller) == health; tick++)
            {
                AssertNotCalled(sim, helper);
                sim.Tick();
            }

            Assert.That(sim.EntityManager.HealthOf(caller), Is.LessThan(health), "precondition: the poison hit");
            Assert.That(AttackerOf(sim, helper), Is.EqualTo(new LastAttacker { Unit = hero, Tick = sim.CurrentTick }));
        }

        [TestCase(Stranger)]
        [TestCase(Loner)]
        public void OneOfAnotherClanOrNone_Stays(string kind)
        {
            using var sim = NewSim();
            var hero = Send(sim, HeroPlace)[0];
            var (caller, other) = (Spawn(sim, Rat, Center), Spawn(sim, kind, Near));

            Hit(sim, caller, hero);

            AssertNotCalled(sim, other);
        }

        [Test]
        public void EnemyWithoutAClan_CallsNobody()
        {
            using var sim = NewSim();
            var hero = Send(sim, HeroPlace)[0];
            var (attacked, other) = (Spawn(sim, Loner, Center), Spawn(sim, Loner, Near));

            Hit(sim, attacked, hero);

            AssertNotCalled(sim, other);
        }

        /// <summary>From edge to edge, and the range of the one that comes counts, not of the one attacked.</summary>
        [TestCase(Rat, Rat, 3.55f, true)]
        [TestCase(Rat, Rat, 3.65f, false)]
        [TestCase(Rat, Scout, 5f, true)]
        [TestCase(Scout, Rat, 5f, false)]
        public void HelpersOwnAssistRange_Counts(string attacked, string helperKind, float distance, bool comes)
        {
            using var sim = NewSim();
            var hero = Send(sim, HeroPlace)[0];
            var (caller, helper) = (Spawn(sim, attacked, Center), Spawn(sim, helperKind, Center + new float2(0f, distance)));

            Hit(sim, caller, hero);

            Assert.That(AttackerOf(sim, helper).Unit, Is.EqualTo(comes ? hero : Entity.Null));
        }

        /// <summary>At the same place of another location.</summary>
        [Test]
        public void MemberInAnotherLocation_Stays()
        {
            using var sim = NewSim();
            var hero = Send(sim, HeroPlace)[0];
            var place = new float2(5.5f, 5.5f);
            var (caller, other) = (Spawn(sim, Rat, place), sim.SpawnEnemy(Rat, "arena", place));

            Hit(sim, caller, hero);

            AssertNotCalled(sim, other);
        }

        /// <summary>Whoever is looked at first, in the tick of the attack and in the ticks after it.</summary>
        [Test]
        public void HelperNotAttackedItself_CallsNobody([Values] bool isAttackedOneFirst)
        {
            using var sim = NewSim();
            var hero = Send(sim, HeroPlace)[0];
            var (one, helper, another) = (Spawn(sim, Rat, Center), Spawn(sim, Rat, Near), Spawn(sim, Rat, Further));
            var (caller, third) = isAttackedOneFirst ? (one, another) : (another, one);

            Hit(sim, caller, hero);
            Assert.That(AttackerOf(sim, helper).Unit, Is.EqualTo(hero), "precondition: the second one comes");

            for (int tick = 0; tick < 10; tick++)
            {
                AssertNotCalled(sim, third);
                sim.Tick();
            }
        }

        [Test]
        public void KillingBlow_Calls()
        {
            using var sim = NewSim();
            var hero = Send(sim, HeroPlace)[0];
            var (caller, helper) = (Spawn(sim, Rat, Center), Spawn(sim, Rat, Near));

            sim.RequestDamage(caller, SturdyHp, source: hero);
            sim.Tick();
            Assert.That(sim.EntityManager.Exists(caller), Is.False, "precondition: dead");
            sim.Tick();

            Assert.That(TargetOf(sim, helper), Is.EqualTo(hero));
        }

        [Test]
        public void DyingMember_IsNotCalled()
        {
            using var sim = NewSim();
            sim.DisableSystem<EnemyDeathSystem>();
            var hero = Send(sim, HeroPlace)[0];
            var (caller, dying) = (Spawn(sim, Rat, Center), Spawn(sim, Rat, Near));

            sim.RequestDamage(dying, SturdyHp);
            Hit(sim, caller, hero);

            Assert.That(sim.EntityManager.HealthOf(dying), Is.Zero, "precondition");
            AssertNotCalled(sim, dying);
        }

        [Test]
        public void AttackerDyingInThatTick_CallsNobody()
        {
            using var sim = NewSim();
            var hero = Send(sim, HeroPlace)[0];
            var (caller, other) = (Spawn(sim, Rat, Center), Spawn(sim, Rat, Near));

            sim.RequestDamage(hero, SturdyHp);
            Hit(sim, caller, hero);

            Assert.That(AttackerOf(sim, caller).Unit, Is.EqualTo(hero), "precondition: attacked");
            AssertNotCalled(sim, other);
        }

        /// <summary>For as long as that attack counts.</summary>
        [Test]
        public void HelperWithAnAttackerOfItsOwn_KeepsIt()
        {
            using var sim = NewSim();
            var heroes = Send(sim, HeroPlace, OtherHeroPlace);
            var (caller, helper) = (Spawn(sim, Rat, Center), Spawn(sim, Rat, Near));
            Hit(sim, helper, heroes[1]);
            var own = AttackerOf(sim, helper);

            for (int tick = 1; tick < RetaliationTicks; tick++)
            {
                Hit(sim, caller, heroes[0]);
                Assert.That(AttackerOf(sim, helper), Is.EqualTo(own), $"{tick} ticks after its own attack");
            }

            Hit(sim, caller, heroes[0]);
            Assert.That(AttackerOf(sim, helper), Is.EqualTo(new LastAttacker { Unit = heroes[0], Tick = sim.CurrentTick }), "its own attack counts no more");
        }

        [Test]
        public void MemberAttackedInTheSameTick_KeepsItsOwnAttacker()
        {
            using var sim = NewSim();
            var heroes = Send(sim, HeroPlace, OtherHeroPlace);
            var (one, another) = (Spawn(sim, Rat, Center), Spawn(sim, Rat, Near));

            sim.RequestDamage(one, 1, source: heroes[0]);
            sim.RequestDamage(another, 1, source: heroes[1]);
            sim.Tick();

            Assert.That((AttackerOf(sim, one).Unit, AttackerOf(sim, another).Unit), Is.EqualTo((heroes[0], heroes[1])));
        }

        /// <summary>One that dies in this very tick, and one that a Rejoin has raised since its attack.</summary>
        [Test]
        public void HelperWhoseOwnAttackerFell_TakesTheCallersOne([Values] bool isRaised)
        {
            using var sim = NewSim();
            var heroes = Send(sim, HeroPlace, OtherHeroPlace);
            var (caller, helper) = (Spawn(sim, Rat, Center), Spawn(sim, Rat, Near));
            Hit(sim, helper, heroes[1]);

            sim.RequestDamage(heroes[1], SturdyHp);
            if (isRaised)
            {
                sim.Tick();
                sim.Rejoin(sim.EntityManager.GetComponentData<GroupMember>(heroes[1]).Group);
                Assert.That(sim.EntityManager.HealthOf(heroes[1]), Is.Positive, "precondition: up again");
            }

            Hit(sim, caller, heroes[0]);

            Assert.That(AttackerOf(sim, helper), Is.EqualTo(new LastAttacker { Unit = heroes[0], Tick = sim.CurrentTick }));
        }

        /// <summary>So a helper comes for as long as its clan is attacked.</summary>
        [Test]
        public void CalledAgainForTheSameAttacker_CountsFromThen()
        {
            using var sim = NewSim();
            var hero = Send(sim, HeroPlace)[0];
            var (caller, helper) = (Spawn(sim, Rat, Center), Spawn(sim, Rat, Near));
            Hit(sim, caller, hero);
            sim.Tick(10);

            Hit(sim, caller, hero);

            Assert.That(AttackerOf(sim, helper), Is.EqualTo(new LastAttacker { Unit = hero, Tick = sim.CurrentTick }));
        }

        /// <summary>Of two attacked in one tick by different characters the one with the lower PersistentId is answered.</summary>
        [Test]
        public void TwoCallersInOneTick_LowerPersistentIdIsAnswered([Values] bool isOrderSwapped, [Values] bool areIdsSwapped)
        {
            using var sim = NewSim();
            var heroes = Send(sim, HeroPlace, OtherHeroPlace);
            var callers = new[] { Spawn(sim, Rat, Center), Spawn(sim, Rat, Further) };
            var helper = Spawn(sim, Rat, Near);
            if (areIdsSwapped)
            {
                var first = sim.EntityManager.GetComponentData<PersistentId>(callers[0]);
                sim.EntityManager.SetComponentData(callers[0], sim.EntityManager.GetComponentData<PersistentId>(callers[1]));
                sim.EntityManager.SetComponentData(callers[1], first);
            }

            int answered = areIdsSwapped ? 1 : 0;
            foreach (int i in isOrderSwapped ? new[] { 1, 0 } : new[] { 0, 1 })
            {
                sim.RequestDamage(callers[i], 1, source: heroes[i]);
            }

            sim.Tick();

            Assert.That(AttackerOf(sim, helper).Unit, Is.EqualTo(heroes[answered]));
        }

        /// <summary>Of two callers the one that its own attacker attacked is answered, though the other one's id is lower.</summary>
        [Test]
        public void TwoCallers_OneAttackedByTheHelpersOwnAttacker_ThatOneCounts()
        {
            using var sim = NewSim();
            var heroes = Send(sim, HeroPlace, OtherHeroPlace);
            var (first, second, helper) = (Spawn(sim, Rat, Center), Spawn(sim, Rat, Further), Spawn(sim, Rat, Near));
            Hit(sim, helper, heroes[1]);
            sim.Tick(5);

            sim.RequestDamage(first, 1, source: heroes[0]);
            sim.RequestDamage(second, 1, source: heroes[1]);
            sim.Tick();

            Assert.That(AttackerOf(sim, helper), Is.EqualTo(new LastAttacker { Unit = heroes[1], Tick = sim.CurrentTick }));
        }

        /// <summary>The call itself goes through walls.</summary>
        [Test]
        public void HelperThatCannotGetToTheAttacker_Stays()
        {
            var content = new TestContent().AddFieldWall(Content());
            using var sim = NewSim(content);
            var hero = Send(sim, HeroPlace)[0];
            var (caller, helper) = (Spawn(sim, Rat, new float2(7.5f, 10.5f)), Spawn(sim, Rat, new float2(9.5f, 10.5f)));

            Hit(sim, caller, hero);
            Assert.That(AttackerOf(sim, helper).Unit, Is.EqualTo(hero), "precondition: called");

            for (int tick = 0; tick < 10; tick++)
            {
                sim.Tick();
                Assert.That((TargetOf(sim, caller), TargetOf(sim, helper)), Is.EqualTo((hero, Entity.Null)), $"tick {tick}");
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(helper), Is.False, $"tick {tick}");
            }
        }

        private ContentDefinitions Content()
        {
            var content = new TestContent().Create();
            content.Locations.Find(location => location.Key == Field).SpawnZones.Clear();
            var rat = content.Enemies.Find(enemy => enemy.Key == Rat);
            rat.Temperament = Temperament.Passive;
            rat.Stats.MoveSpeed = 10;
            rat.Stats.MaxHp = SturdyHp;
            rat.Clan = "pack";
            rat.AssistRange = 3f;
            Add(content, rat, Scout, "pack", 6f);
            Add(content, rat, Stranger, "others", 6f);
            Add(content, rat, Loner, string.Empty, 0f);
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = SturdyHp;
            return content;
        }

        private void Add(ContentDefinitions content, EnemyDefinition like, string key, string clan, float assistRange)
        {
            content.LootTables.Add(new LootTableDefinition { Key = $"{key}_loot" });
            content.Enemies.Add(new EnemyDefinition
            {
                Key = key,
                Stats = like.Stats,
                BodyRadius = like.BodyRadius,
                BasicAttackSkill = like.BasicAttackSkill,
                Skills = new List<string>(like.Skills),
                LootTable = $"{key}_loot",
                AggroRange = like.AggroRange,
                LeashRange = like.LeashRange,
                Temperament = like.Temperament,
                Clan = clan,
                AssistRange = assistRange,
            });
        }

        /// <summary>A world in which the characters decide nothing, after its first tick.</summary>
        private SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            var sim = new SimTestWorld(content ?? Content(), ticks: 1);
            try
            {
                sim.DisableSystem<CharacterDecisionSystem>();
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        /// <summary>Warriors in the field, each in a group of its own, one at each local position.</summary>
        private Entity[] Send(SimTestWorld sim, params float2[] positions)
        {
            var heroes = new Entity[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                heroes[i] = sim.Hire($"hero{i}", "warrior");
                sim.SendGroup(sim.CreateGroup(heroes[i]), Field);
                sim.Teleport(heroes[i], positions[i]);
            }

            return heroes;
        }

        private Entity Spawn(SimTestWorld sim, string kind, float2 position)
        {
            return sim.SpawnEnemy(kind, Field, position);
        }

        /// <summary>One damage to the target, credited to the source, and the tick it lands in.</summary>
        private void Hit(SimTestWorld sim, Entity target, Entity source)
        {
            Request(sim, target, source, Attack.Damage);
            sim.Tick();
        }

        private void Request(SimTestWorld sim, Entity target, Entity source, Attack attack)
        {
            switch (attack)
            {
                case Attack.Damage:
                    sim.RequestDamage(target, 1, source: source);
                    break;
                case Attack.Push:
                    sim.Queue(new PushRequest { Target = target, Source = source, Direction = new float2(0f, 1f), Distance = 0.5f });
                    break;
                case Attack.FailedDebuff:
                    sim.Queue(new ApplyEffectRequest { Target = target, Source = source, EffectId = new ContentId("poison"), ChancePermille = 0, Level = 1, PowerPercent = 100 });
                    break;
            }
        }

        private void AssertNotCalled(SimTestWorld sim, Entity enemy)
        {
            Assert.That(AttackerOf(sim, enemy), Is.EqualTo(default(LastAttacker)));
        }

        private LastAttacker AttackerOf(SimTestWorld sim, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<LastAttacker>(enemy);
        }

        private Entity TargetOf(SimTestWorld sim, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<EnemyTarget>(enemy).Value;
        }
    }
}
