using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Units;
using Pit.Tests.Effects;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// An enemy whose skill is a charge (Plan 08 M3): it picks it as any skill, and it runs, strikes and is broken off as a character's
    /// (<see cref="Combat.ChargeTests"/>). The boar stands at the left of the arena's middle row, the hero on that row, who
    /// decides nothing; both are 0.3 in radius.
    /// </summary>
    public sealed class EnemyChargeTests : ControlFixture
    {
        private const float BodySize = 0.3f;
        private const int ArenaSize = 10;
        /// <summary>More than any charge of these tests takes, with its blow.</summary>
        private const int LongEnough = 20;
        /// <summary>150% of the boar's 6 attack against the warrior's 300 defense.</summary>
        private const int ChargeDamage = 3;
        /// <summary>The wall and the pond of these tests: a column of the arena with its last cell open.</summary>
        private const int BlockedColumn = 4;
        private readonly float2 _home = new float2(1.5f, 5.5f);

        [Test]
        public void Calm_StandsStill([Values(1f, 4f)] float distance)
        {
            using var sim = BoarSim();
            var (boar, hero) = BoarAndHero(sim, distance);

            for (int tick = 0; tick < 2 * LongEnough; tick++)
            {
                sim.Tick();
                Assert.That((IsCharging(sim, boar), IsSwinging(sim, boar)), Is.EqualTo((false, false)), $"tick {tick}");
            }

            Assert.That(math.distance(sim.LocalPosition(boar), _home), Is.LessThan(0.01f));
            Assert.That(Lost(sim, hero), Is.Zero);
        }

        [Test]
        public void Hit_Charges_LandsOneBlow_FightsOn()
        {
            using var sim = BoarSim();
            var (boar, hero) = Charging(sim, 4f);
            uint ready = ReadyTick(sim, boar);
            Assert.That(ready, Is.EqualTo(sim.CurrentTick + BoarContent.Cooldown));

            TickWhileCharging(sim, boar);
            var blow = sim.EntityManager.GetComponentData<Swing>(boar);
            Assert.That((IsSwinging(sim, boar), blow.SkillId, blow.Target), Is.EqualTo((true, new ContentId(BoarContent.Charge), hero)));
            Assert.That(sim.LocalPosition(boar).x, Is.EqualTo(_home.x + 4f).Within(0.1f), "at the hero's edge");
            Assert.That(Lost(sim, hero), Is.Zero, "it is still to land");
            sim.Tick(BoarContent.ImpactTicks);
            Assert.That(Lost(sim, hero), Is.EqualTo(ChargeDamage));

            var used = new HashSet<ContentId>();
            while (sim.CurrentTick + 1 < ready)
            {
                sim.Tick();
                Assert.That(IsCharging(sim, boar), Is.False);
                if (IsSwinging(sim, boar))
                {
                    used.Add(sim.EntityManager.GetComponentData<Swing>(boar).SkillId);
                }
            }

            Assert.That(Lost(sim, hero), Is.GreaterThan(ChargeDamage), "it bites on");
            Assert.That(used, Has.No.Member(new ContentId(BoarContent.Charge)), "one blow");
        }

        /// <summary>From where it can bite it has no use for a charge.</summary>
        [Test]
        public void HitFromBesideIt_Bites()
        {
            using var sim = BoarSim();
            var (boar, hero) = BoarAndHero(sim, 0.3f);
            sim.RequestDamage(boar, 1, source: hero);

            for (int tick = 0; tick < LongEnough; tick++)
            {
                sim.Tick();
                Assert.That(IsCharging(sim, boar), Is.False, $"tick {tick}");
            }

            Assert.That(Lost(sim, hero), Is.Positive);
        }

        /// <summary>Its body doesn't fit through a tree, nor cross a pond though a shot would: it goes round.</summary>
        [Test]
        public void SomethingInTheWay_Walks([Values] bool isPond)
        {
            var content = Boars();
            var arena = content.Locations.Find(location => location.Key == Arena);
            var column = Enumerable.Range(0, ArenaSize - 1).Select(y => new int2(BlockedColumn, y)).ToArray();
            if (isPond)
            {
                new TestContent().AddLow(arena, column);
            }
            else
            {
                arena.BlockedCells.AddRange(column);
            }

            using var sim = BoarSim(content);
            var (boar, hero) = BoarAndHero(sim, 4f);
            sim.RequestDamage(boar, 1, source: hero);

            for (int tick = 0; tick < 200 && Lost(sim, hero) == 0; tick++)
            {
                sim.Tick();
                if (IsCharging(sim, boar))
                {
                    Assert.That(sim.LocalPosition(boar).x, Is.GreaterThan(BlockedColumn), "only from the gap on");
                }
            }

            Assert.That(Lost(sim, hero), Is.Positive, "it came round");
            Assert.That(math.distance(sim.LocalPosition(boar), sim.LocalPosition(hero)), Is.LessThan(2f * BodySize + BoarContent.MinRange + 0.1f));
        }

        [Test]
        public void StunnedOnTheWay_Ends()
        {
            using var sim = BoarSim();
            var (boar, hero) = Charging(sim, 4f);
            sim.Tick(2);
            Assert.That(CollidesWithUnits(sim, boar), Is.False, "precondition: nobody stops it");
            Land(sim, boar, Stun);
            var place = sim.LocalPosition(boar);

            sim.Tick();

            Assert.That((IsStunned(sim, boar), IsCharging(sim, boar), CollidesWithUnits(sim, boar)), Is.EqualTo((true, false, true)));
            sim.Tick(StunTicks - 2);
            Assert.That(math.distance(sim.LocalPosition(boar), place), Is.LessThan(0.01f), "it stops where the stun caught it");
            Assert.That(Lost(sim, hero), Is.Zero);
        }

        [Test]
        public void PushedOnTheWay_Ends()
        {
            using var sim = BoarSim();
            var (boar, hero) = Charging(sim, 4f);
            sim.Tick(2);
            sim.Queue(new PushRequest { Target = boar, Direction = new float2(-1f, 0f), Distance = PushContent.WaveDistance });
            sim.Tick();
            float x = sim.LocalPosition(boar).x;

            sim.Tick();

            Assert.That((IsCharging(sim, boar), CollidesWithUnits(sim, boar)), Is.EqualTo((false, true)));
            Assert.That(sim.LocalPosition(boar).x, Is.LessThan(x), "it goes the push's way");
            Assert.That(Lost(sim, hero), Is.Zero);
        }

        [Test]
        public void DiesOnTheWay_NoHit()
        {
            using var sim = BoarSim();
            var (boar, hero) = Charging(sim, 4f);
            sim.Tick(2);
            sim.RequestDamage(boar, 1_000_000, source: hero);

            sim.Tick(LongEnough);

            Assert.That(sim.EntityManager.Exists(boar), Is.False);
            Assert.That(Lost(sim, hero), Is.Zero);
        }

        private ContentDefinitions Boars()
        {
            return new BoarContent().Add(StunningContent());
        }

        /// <summary>A world in which only the enemies decide.</summary>
        private SimTestWorld BoarSim(ContentDefinitions? content = null)
        {
            var sim = new SimTestWorld(content ?? Boars());
            try
            {
                sim.DisableSystem<CharacterDecisionSystem>();
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        /// <summary>A boar at its home and a hero this far ahead of it, from edge to edge, after a tick that let the sensors see them.</summary>
        private (Entity Boar, Entity Hero) BoarAndHero(SimTestWorld sim, float distance)
        {
            var hero = Hero(sim);
            sim.Teleport(hero, _home + new float2(2f * BodySize + distance, 0f));
            var boar = sim.SpawnEnemy(BoarContent.Boar, Arena, _home);
            sim.Tick();
            return (boar, hero);
        }

        /// <summary>The same, in the tick the boar's charge at whoever hit it starts.</summary>
        private (Entity Boar, Entity Hero) Charging(SimTestWorld sim, float distance)
        {
            var (boar, hero) = BoarAndHero(sim, distance);
            sim.RequestDamage(boar, 1, source: hero);
            for (int tick = 0; tick < 3 && !IsCharging(sim, boar); tick++)
            {
                sim.Tick();
            }

            Assert.That(IsCharging(sim, boar), Is.True, "precondition: it charges");
            return (boar, hero);
        }

        private void TickWhileCharging(SimTestWorld sim, Entity boar)
        {
            for (int tick = 0; tick < LongEnough && IsCharging(sim, boar); tick++)
            {
                sim.Tick();
            }

            Assert.That(IsCharging(sim, boar), Is.False, "it arrives");
        }

        private bool IsCharging(SimTestWorld sim, Entity unit)
        {
            Assert.That(sim.EntityManager.HasComponent<Charge>(unit), Is.True, "a boar can charge");
            return sim.EntityManager.IsComponentEnabled<Charge>(unit);
        }

        private bool CollidesWithUnits(SimTestWorld sim, Entity unit)
        {
            var filter = sim.EntityManager.GetComponentData<PhysicsCollider>(unit).Value.Value.GetCollisionFilter();
            Assert.That((filter.BelongsTo, filter.CollidesWith & CollisionLayers.StopsBodies), Is.EqualTo((CollisionLayers.Enemy, CollisionLayers.StopsBodies)), "always its team's, and stopped by walls and water");
            return (filter.CollidesWith & (CollisionLayers.Player | CollisionLayers.Enemy)) != 0;
        }

        private uint ReadyTick(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetBuffer<SkillCooldown>(unit).AsNativeArray().ToArray().Single(cooldown => cooldown.SkillId == new ContentId(BoarContent.Charge)).ReadyTick;
        }
    }
}
