using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// A passive enemy fights nobody until it is attacked, and then as an aggressive one does (Temperament). The test's rat is
    /// passive, stands at its home (10.5, 10.5) of the field, sees 5 tiles, walks 0.025 tiles a tick and has 100 000 health, as
    /// the warriors have, who decide nothing but where a test says so. Retaliation lasts 50 ticks.
    /// </summary>
    public sealed class TemperamentTests
    {
        private const string Field = "field";
        private const string Poison = "poison";
        private const int SturdyHp = 100_000;
        private const int RetaliationTicks = 50;
        private const float ReturnHomeDistance = 0.2f;
        private static readonly float2 Home = new float2(10.5f, 10.5f);
        /// <summary>0.2 from the rat's edge.</summary>
        private static readonly float2 Beside = Home + new float2(0f, 0.8f);
        /// <summary>In the rat's aggro range, further than <see cref="Beside"/>.</summary>
        private static readonly float2 Near = Home + new float2(0f, -3f);
        /// <summary>8.4 tiles from the rat's edge.</summary>
        private static readonly float2 Far = new float2(1.5f, 10.5f);

        /// <summary>Also in the world's first ticks: "attacked by nobody in tick 0" is no attack.</summary>
        [Test]
        public void CharacterBesideIt_Ignored()
        {
            using var sim = NewSim();
            var hero = Send(sim, Beside)[0];
            var rat = sim.TickUntilEnemyIn(Field);
            Assert.That(sim.CurrentTick, Is.LessThan(RetaliationTicks), "precondition");

            AssertCalm(sim, rat, RetaliationTicks + 10);

            Assert.That(sim.EntityManager.HealthOf(hero), Is.EqualTo(SturdyHp));
            Assert.That(math.distance(sim.LocalPosition(rat), Home), Is.LessThan(ReturnHomeDistance));
        }

        [Test]
        public void OnItsWayHome_CharacterBesideIt_Ignored()
        {
            using var sim = NewSim();
            var heroes = Send(sim, Far, new float2(1.5f, 12.5f));
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, heroes[0]);
            sim.Tick(RetaliationTicks);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), "precondition: the chase is over");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(rat), Is.True, "precondition: on its way home");

            sim.Teleport(heroes[1], sim.LocalPosition(rat) + new float2(0f, 0.8f));
            AssertCalm(sim, rat, 60);

            Assert.That(math.distance(sim.LocalPosition(rat), Home), Is.LessThanOrEqualTo(ReturnHomeDistance));
        }

        [Test]
        public void HitByAnArcherBehindAWarrior_GoesForTheWarrior()
        {
            using var sim = NewSim();
            var heroes = Send(sim, Far, Near);
            var rat = sim.TickUntilEnemyIn(Field);
            AssertCalm(sim, rat, 5);

            Hit(sim, rat, heroes[0]);
            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[1]));
        }

        /// <summary>Longer than the hit counts: having had a target in the last tick keeps it angry.</summary>
        [Test]
        public void AttackerDead_GoesOnWithAnotherMember()
        {
            using var sim = NewSim();
            var heroes = Send(sim, Beside, Near);
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, heroes[0]);
            sim.Tick(RetaliationTicks + 10);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[0]), "precondition: nobody has hit it for longer than a hit counts");

            Kill(sim, heroes[0]);

            for (int tick = 0; tick < RetaliationTicks + 10; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[1]), $"tick {tick}");
            }
        }

        /// <summary>The hit makes it angry whether or not its attacker still lives: it never had a target before.</summary>
        [Test]
        public void AttackerFellInTheTickOfItsHit_GoesForAnotherMember()
        {
            using var sim = NewSim();
            var heroes = Send(sim, Far, Near);
            var rat = sim.TickUntilEnemyIn(Field);
            AssertCalm(sim, rat, 5);

            sim.RequestDamage(rat, 1, source: heroes[0]);
            Kill(sim, heroes[0]);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), "precondition");
            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[1]));
        }

        [Test]
        public void NobodyLeft_CalmAtTheNextApproach()
        {
            using var sim = NewSim();
            var heroes = Send(sim, Beside, Far);
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, heroes[0]);
            sim.Tick(5);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[0]), "precondition");
            Kill(sim, heroes[0]);
            sim.Tick(RetaliationTicks);

            sim.Teleport(heroes[1], Beside);

            AssertCalm(sim, rat, 20);
        }

        /// <summary>Also on one the push doesn't move.</summary>
        [TestCase(0, false)]
        [TestCase(100, false)]
        [TestCase(0, true)]
        public void PushWithoutDamage_MakesItAngry(int resistance, bool isControlImmune)
        {
            var content = Content();
            Rat(content).Stats.Resistance = resistance;
            Rat(content).IsControlImmune = isControlImmune;
            using var sim = NewSim(content);
            var hero = Send(sim, Near)[0];
            var rat = sim.TickUntilEnemyIn(Field);
            AssertCalm(sim, rat, 5);

            sim.Queue(new PushRequest { Target = rat, Source = hero, Direction = new float2(0f, 1f), Distance = 1f });
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Push>(rat), Is.EqualTo(resistance == 0 && !isControlImmune), "precondition");
            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero));
            Assert.That(sim.EntityManager.HealthOf(rat), Is.EqualTo(SturdyHp));
        }

        /// <summary>By its roll, by a resistance that leaves nothing of its time, by an immunity.</summary>
        [TestCase(Poison, 0, 0, false)]
        [TestCase(Poison, 1000, 100, false)]
        [TestCase(StunContent.Stunned, 1000, 0, true)]
        public void FailedDebuff_MakesItAngry(string effect, int chancePermille, int resistance, bool isControlImmune)
        {
            var content = new StunContent().Add(Content());
            Rat(content).Stats.Resistance = resistance;
            Rat(content).IsControlImmune = isControlImmune;
            using var sim = NewSim(content);
            var hero = Send(sim, Near)[0];
            var rat = sim.TickUntilEnemyIn(Field);
            AssertCalm(sim, rat, 5);

            sim.Queue(Effect(rat, hero, effect, chancePermille));
            sim.Tick();
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(rat).Length, Is.Zero, "precondition: it failed");
            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero));
        }

        /// <summary>A taunt is no attack (LastAttacker), but whom it turned the enemy to is its target of the last tick.</summary>
        [Test]
        public void TauntEnds_FightsOn()
        {
            using var sim = NewSim(new TauntContent().Add(Content()));
            var hero = Send(sim, Near)[0];
            var rat = sim.TickUntilEnemyIn(Field);
            AssertCalm(sim, rat, 5);

            sim.Queue(Effect(rat, hero, TauntContent.Taunted, 1000));
            sim.Tick(TauntContent.DurationTicks + 1);
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(rat).Length, Is.Zero, "precondition: the taunt is over");
            Assert.That(sim.EntityManager.GetComponentData<LastAttacker>(rat), Is.EqualTo(default(LastAttacker)), "precondition");

            for (int tick = 0; tick < 20; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), $"tick {tick} after the taunt");
            }
        }

        /// <summary>Characters don't care whether an enemy is calm, on autobattle or by the auto-attack.</summary>
        [Test]
        public void CalmEnemy_IsAttacked([Values] ControlMode mode)
        {
            using var sim = NewSim(charactersDecide: true);
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, Field);
            sim.Observe(group);
            sim.SetControlMode(hero, mode);
            sim.SetAutoAttack(hero, true);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Teleport(hero, Near);

            for (int tick = 0; tick < 60 && AttackerOf(sim, rat) == Entity.Null; tick++)
            {
                Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), $"tick {tick}, before the first blow");
                sim.Tick();
            }

            Assert.That(AttackerOf(sim, rat), Is.EqualTo(hero));
        }

        private ContentDefinitions Content()
        {
            var content = new TestContent().Create();
            var rat = Rat(content);
            rat.Temperament = Temperament.Passive;
            rat.Stats.MoveSpeed = 10;
            rat.Stats.MaxHp = SturdyHp;
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = SturdyHp;
            return content;
        }

        private EnemyDefinition Rat(ContentDefinitions content)
        {
            return content.Enemies.Find(enemy => enemy.Key == "rat");
        }

        /// <summary>A world after its first tick.</summary>
        private SimTestWorld NewSim(ContentDefinitions? content = null, bool charactersDecide = false)
        {
            var sim = new SimTestWorld(content ?? Content(), ticks: 1);
            try
            {
                if (!charactersDecide)
                {
                    sim.DisableSystem<CharacterDecisionSystem>();
                }
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        /// <summary>Warriors of one group in the field, one at each local position.</summary>
        private Entity[] Send(SimTestWorld sim, params float2[] positions)
        {
            var heroes = positions.Select((_, i) => sim.Hire($"hero{i}", "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), Field);
            for (int i = 0; i < heroes.Length; i++)
            {
                sim.Teleport(heroes[i], positions[i]);
            }

            return heroes;
        }

        /// <summary>One damage to the target, credited to the source, and the tick it lands in.</summary>
        private void Hit(SimTestWorld sim, Entity target, Entity source)
        {
            sim.RequestDamage(target, 1, source: source);
            sim.Tick();
        }

        private void Kill(SimTestWorld sim, Entity hero)
        {
            sim.RequestDamage(hero, SturdyHp);
            sim.Tick();
        }

        private ApplyEffectRequest Effect(Entity target, Entity source, string effect, int chancePermille)
        {
            return new ApplyEffectRequest { Target = target, Source = source, EffectId = new ContentId(effect), ChancePermille = chancePermille, Level = 1, PowerPercent = 100, Attack = PointReads.Hundredths(10) };
        }

        private void AssertCalm(SimTestWorld sim, Entity enemy, int ticks)
        {
            for (int tick = 0; tick < ticks; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, enemy), Is.EqualTo(Entity.Null), $"tick {tick}");
            }
        }

        private Entity AttackerOf(SimTestWorld sim, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<LastAttacker>(enemy).Unit;
        }

        private Entity TargetOf(SimTestWorld sim, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<EnemyTarget>(enemy).Value;
        }
    }
}
