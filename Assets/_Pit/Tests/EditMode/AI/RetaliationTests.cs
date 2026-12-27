using System;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// An enemy that was hit goes for its attacker from any distance (Plan 06 M5). The test's rat stands at its home
    /// (10.5, 10.5) of the field, sees 5 tiles and bites from 0.5; the characters make no decisions. Retaliation lasts 50
    /// ticks. In most tests the rat walks only 0.025 tiles a tick (<see cref="SlowRats"/>), so an attacker 8 tiles away
    /// stays beyond its aggro range all the while.
    /// </summary>
    public sealed class RetaliationTests
    {
        private const string Field = "field";
        private const int RetaliationTicks = 50;
        private const float ReturnHomeDistance = 0.2f;
        private static readonly float2 Home = new float2(10.5f, 10.5f);
        /// <summary>8.4 tiles from the rat, edge to edge.</summary>
        private static readonly float2 Far = new float2(1.5f, 10.5f);

        /// <summary>A real shot from 6.4 tiles: the rat crosses the field and bites the shooter.</summary>
        [Test]
        public void HitFromAfar_GoesForAttacker()
        {
            using var sim = NewSim(new ShootContent().Add(new TestContent().Create()));
            var hero = Solo(sim, new float2(3.5f, 10.5f));
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(5);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), "precondition: beyond its aggro range");

            sim.OrderSkill(hero, ShootContent.Shoot, rat);
            for (int tick = 0; tick < 20 && sim.EntityManager.HealthOf(rat) == 30; tick++)
            {
                sim.Tick();
            }

            var attacker = sim.EntityManager.GetComponentData<LastAttacker>(rat);
            Assert.That((attacker.Unit, attacker.Tick), Is.EqualTo((hero, sim.CurrentTick)));
            sim.Tick();
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero));
            for (int tick = 0; tick < 60 && sim.EntityManager.HealthOf(hero) == 100; tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.HealthOf(hero), Is.LessThan(100));
        }

        [Test]
        public void NotHitForRetaliationTicks_GoesHome()
        {
            using var sim = NewSim(SlowRats());
            var hero = Solo(sim, Far);
            var rat = sim.TickUntilEnemyIn(Field);

            Hit(sim, rat, hero);

            sim.Tick(RetaliationTicks - 1);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "the last tick of its chase");
            Assert.That(math.distance(sim.LocalPosition(rat), Home), Is.GreaterThan(1f), "it walked toward the hero");
            sim.Tick();
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
            AssertWalksHome(sim, rat);
        }

        [Test]
        public void HitAgain_KeepsChasing()
        {
            using var sim = NewSim(SlowRats());
            var hero = Solo(sim, Far);
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, hero);
            sim.Tick(RetaliationTicks - 10);

            Hit(sim, rat, hero);

            for (int tick = 1; tick < RetaliationTicks; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), $"{tick} ticks after the second hit");
            }

            sim.Tick();
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
        }

        [Test]
        public void HitOnItsWayHome_TurnsRound()
        {
            using var sim = NewSim(SlowRats());
            var hero = Solo(sim, Far);
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, hero);
            sim.Tick(RetaliationTicks + 10);
            Assert.That(sim.EntityManager.GetComponentData<MoveIntent>(rat).TargetPosition, Is.EqualTo(sim.ToWorld(Field, Home)), "precondition: on its way home");

            Hit(sim, rat, hero);
            float before = sim.LocalPosition(rat).x;
            sim.Tick(10);

            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero));
            Assert.That(sim.LocalPosition(rat).x, Is.LessThan(before), "toward the hero again");
        }

        /// <summary>A warrior in front protects the archer behind: the nearest one in the aggro range is attacked as ever.</summary>
        [Test]
        public void CharacterInAggroRange_ComesFirst()
        {
            using var sim = NewSim(SlowRats());
            var archer = sim.Hire("archer", "warrior");
            var guard = sim.Hire("guard", "warrior");
            Send(sim, archer, guard);
            sim.Teleport(archer, Far);
            sim.Teleport(guard, new float2(10.5f, 2.5f));
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, archer);
            sim.Tick();
            Assert.That(TargetOf(sim, rat), Is.EqualTo(archer), "precondition: both beyond the aggro range");

            sim.Teleport(guard, new float2(10.5f, 6.5f));
            // The sensor sees the physics world of the tick before.
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(guard));

            Hit(sim, rat, archer);
            sim.Tick();
            Assert.That(TargetOf(sim, rat), Is.EqualTo(guard), "hit by the archer again");
        }

        /// <summary>A character it sees but can't get at (behind the wall) is no target, so it doesn't stand before the attacker.</summary>
        [Test]
        public void UnreachableCharacterInAggroRange_DoesNotComeFirst()
        {
            using var sim = NewSim(new TestContent().AddFieldWall(SlowRats()));
            var archer = sim.Hire("archer", "warrior");
            var guard = sim.Hire("guard", "warrior");
            Send(sim, archer, guard);
            sim.Teleport(archer, new float2(10.5f, 18.5f));
            sim.Teleport(guard, new float2(6.5f, 10.5f));
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(2);

            Hit(sim, rat, archer);
            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(archer));
        }

        [Test]
        public void AttackerDead_GoesHome()
        {
            using var sim = NewSim(SlowRats());
            var hero = Solo(sim, Far);
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, hero);
            sim.Tick(20);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition");

            sim.RequestDamage(hero, 100000);
            sim.Tick(2);

            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
            AssertWalksHome(sim, rat);
        }

        [Test]
        public void AttackerRecalled_GoesHome()
        {
            using var sim = NewSim(SlowRats());
            var hero = Solo(sim, Far);
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, hero);
            sim.Tick(20);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition");

            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            sim.Recall(group);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
            sim.SendGroup(group, "arena");
            sim.Tick(2);

            Assert.That(sim.EntityManager.HasComponent<Team>(hero), Is.True, "precondition: a unit again, in another location");
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
            AssertWalksHome(sim, rat);
        }

        /// <summary>Back in the location within the ticks of the last hit, the attacker is gone for again.</summary>
        [Test]
        public void AttackerSentBack_GoneForAgain()
        {
            using var sim = NewSim(SlowRats());
            var hero = Solo(sim, Far);
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, hero);
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            sim.Recall(group);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), "precondition");

            sim.SendGroup(group, Field);
            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero));
        }

        /// <summary>
        /// An attacker that fell since its hit is forgotten, also when a Rejoin raises it in the next tick, before the rat could
        /// see it dead: else every enemy it had hit would meet it at the entry. A hit in the tick it fell is of its last life
        /// too; one after the Rejoin counts again.
        /// </summary>
        [TestCase(5)]
        [TestCase(0)]
        public void AttackerFellAndRejoined_Forgotten_UntilItHitsAgain(int ticksFromHitToFall)
        {
            using var sim = NewSim(SlowRats());
            var hero = Solo(sim, Far);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.RequestDamage(rat, 1, source: hero);
            if (ticksFromHitToFall > 0)
            {
                sim.Tick(ticksFromHitToFall);
                Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition");
            }

            sim.RequestDamage(hero, 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: fell");
            Assert.That(sim.EntityManager.GetComponentData<LastAttacker>(rat).Unit, Is.EqualTo(hero), "precondition: hit by it");
            sim.Rejoin(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);

            Assert.That(sim.EntityManager.HasComponent<Team>(hero), Is.True, "precondition: alive in the field again");
            for (int tick = 0; tick < 10; tick++)
            {
                Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), $"{tick} ticks after the Rejoin");
                sim.Tick();
            }

            Hit(sim, rat, hero);
            sim.Tick();
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "hit after the Rejoin");
        }

        /// <summary>
        /// Guards the stale reference: no attacker of the game is destroyed today (a character stays an entity), but one that
        /// was would be asked about here for as long as the hit counts, and reading its components would throw.
        /// </summary>
        [Test]
        public void AttackerDestroyed_StaysHome()
        {
            using var sim = NewSim(SlowRats());
            var hero = Solo(sim, Far);
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, hero);
            var gone = sim.EntityManager.CreateEntity();
            sim.EntityManager.DestroyEntity(gone);
            sim.EntityManager.SetComponentData(rat, new LastAttacker { Unit = gone, Tick = sim.CurrentTick });

            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
        }

        /// <summary>No walk toward a hero behind the wall and no path search either, which would look through the whole grid.</summary>
        [Test]
        public void AttackerUnreachable_Ignored()
        {
            using var sim = NewSim(new TestContent().CreateFieldWithWall());
            var hero = Solo(sim, Far);
            var rat = sim.TickUntilEnemyIn(Field);

            Hit(sim, rat, hero);

            for (int tick = 0; tick < 20; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), $"tick {tick}");
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(rat), Is.False, $"tick {tick}");
            }

            Assert.That(sim.EntityManager.GetComponentData<PathState>(rat).PathFailed, Is.False);
        }

        /// <summary>Behind the wall and beyond the aggro range, but within reach of a skill that needs no way there.</summary>
        [Test]
        public void AttackerUnreachable_InSkillRange_HitFromHere()
        {
            var content = new TestContent().CreateFieldWithWall();
            content.Skills.Add(new SkillDefinition { Key = "spit", Target = SkillTarget.Enemy, Range = 4f, CooldownTicks = 50, DamagePercent = 100 });
            var definition = content.Enemies.Find(enemy => enemy.Key == "rat");
            definition.Skills.Add("spit");
            definition.AggroRange = 2f;
            using var sim = NewSim(content);
            var hero = Solo(sim, new float2(6.5f, 10.5f));
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), "precondition: beyond its aggro range");

            Hit(sim, rat, hero);
            sim.Tick(10);

            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero));
            Assert.That(sim.EntityManager.HealthOf(hero), Is.LessThan(100));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(rat), Is.False);
        }

        /// <summary>Every second of a poison is a hit, so the rat chases on past the ticks one hit gives.</summary>
        [Test]
        public void PoisonOfLivingSource_Counts()
        {
            using var sim = NewSim(SlowRats());
            var hero = Solo(sim, Far);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.EntityManager.GetBuffer<ActiveEffect>(rat).Add(new ActiveEffect { EffectId = new ContentId("poison"), Level = 1, PowerPercent = 100, HitDamage = PointReads.Hundredths(3), Source = hero, RemainingTicks = 90 });

            sim.Tick(RetaliationTicks + 20);
            Assert.That(sim.EntityManager.HealthOf(rat), Is.InRange(1, 15), "precondition: poisoned all the while, and alive");
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero));

            sim.Recall(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.Tick(15);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), "the poison goes on without its source");
        }

        /// <summary>Damage of nobody changes neither the attacker nor how long it is remembered.</summary>
        [Test]
        public void SourcelessHit_KeepsAttacker()
        {
            using var sim = NewSim(SlowRats());
            var hero = Solo(sim, Far);
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, hero);
            uint hitTick = sim.CurrentTick;
            sim.Tick(20);

            Hit(sim, rat, Entity.Null);

            var attacker = sim.EntityManager.GetComponentData<LastAttacker>(rat);
            Assert.That((attacker.Unit, attacker.Tick), Is.EqualTo((hero, hitTick)));
            sim.Tick();
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero));
            sim.Tick(RetaliationTicks - 22);
            Assert.That(sim.CurrentTick, Is.EqualTo(hitTick + RetaliationTicks), "precondition");
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
        }

        [Test]
        public void Neighbors_NotPulled()
        {
            using var sim = NewSim();
            var hero = Solo(sim, Far);
            var rat = sim.TickUntilEnemyIn(Field);
            var neighbor = sim.SpawnEnemy("rat", Field, Home + new float2(0f, 1f));

            Hit(sim, rat, hero);

            for (int tick = 0; tick < 10; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), $"tick {tick}");
                Assert.That(TargetOf(sim, neighbor), Is.EqualTo(Entity.Null), $"tick {tick}");
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(neighbor), Is.False, $"tick {tick}");
            }
        }

        /// <summary>A blow of its own side makes no attacker, nor does one that took nothing.</summary>
        [Test]
        public void OwnSideOrNoDamage_NoAttacker()
        {
            using var sim = NewSim();
            var hero = Solo(sim, Far);
            var rat = sim.TickUntilEnemyIn(Field);
            var other = sim.SpawnEnemy("rat", Field, Home + new float2(0f, 4f));

            Hit(sim, rat, other);
            Assert.That(sim.EntityManager.HealthOf(rat), Is.EqualTo(29), "precondition: hit");
            Assert.That(sim.EntityManager.GetComponentData<LastAttacker>(rat), Is.EqualTo(default(LastAttacker)), "by its own side");

            sim.RequestDamage(rat, 0, source: hero);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<LastAttacker>(rat), Is.EqualTo(default(LastAttacker)), "no damage");
        }

        /// <summary>Of several attackers in one tick the last hired (the highest id) is answered, whatever order the hits were asked in.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void SeveralHitsInOneTick_HighestIdIsLast(bool isFirstAskedFirst)
        {
            using var sim = NewSim(SlowRats());
            var first = sim.Hire("first", "warrior");
            var second = sim.Hire("second", "warrior");
            Send(sim, first, second);
            sim.Teleport(first, Far);
            sim.Teleport(second, new float2(1.5f, 12.5f));
            var rat = sim.TickUntilEnemyIn(Field);

            // The first one's blow is the harder one: the amount doesn't decide.
            var hits = new[] { (Attacker: first, Amount: 5), (Attacker: second, Amount: 1) };
            if (!isFirstAskedFirst)
            {
                Array.Reverse(hits);
            }

            foreach (var (attacker, amount) in hits)
            {
                sim.RequestDamage(rat, amount, source: attacker);
            }

            sim.RequestDamage(rat, 1);
            sim.Tick(2);

            Assert.That(sim.EntityManager.HealthOf(rat), Is.EqualTo(23), "precondition: all three landed");
            Assert.That(TargetOf(sim, rat), Is.EqualTo(second));
        }

        /// <summary>
        /// An arrow may land its debuff or push after its shooter fell or went to another location: that one is no attacker any
        /// more, as of damage, and doesn't take the place of a real one.
        /// </summary>
        [Test]
        public void PushOrDebuffOfOneGoneByThen_KeepsAttacker([Values] bool isPush, [Values] bool isDead)
        {
            using var sim = NewSim(SlowRats());
            var hero = Solo(sim, Far);
            var gone = sim.Hire("gone", "warrior");
            Send(sim, gone);
            var rat = sim.TickUntilEnemyIn(Field);
            if (isDead)
            {
                sim.RequestDamage(gone, 100000);
                sim.Tick();
            }
            else
            {
                var group = sim.EntityManager.GetComponentData<GroupMember>(gone).Group;
                sim.Recall(group);
                sim.SendGroup(group, "arena");
                Assert.That(sim.EntityManager.HasComponent<Team>(gone), Is.True, "precondition: a unit, in another location");
            }

            Hit(sim, rat, hero);
            uint hitTick = sim.CurrentTick;

            Attack(sim, rat, gone, isPush);
            sim.Tick();

            var attacker = sim.EntityManager.GetComponentData<LastAttacker>(rat);
            Assert.That((attacker.Unit, attacker.Tick), Is.EqualTo((hero, hitTick)));
        }

        /// <summary>
        /// Within a tick debuffs come first, then pushes, then damage, and the last one's source is the attacker, though the
        /// other one's id is higher.
        /// </summary>
        [Test]
        public void SeveralKindsInOneTick_DamageBeforePushBeforeDebuff([Values] bool withDamage)
        {
            using var sim = NewSim(SlowRats());
            var first = sim.Hire("first", "warrior");
            var second = sim.Hire("second", "warrior");
            Send(sim, first, second);
            sim.Teleport(first, Far);
            sim.Teleport(second, new float2(1.5f, 12.5f));
            var rat = sim.TickUntilEnemyIn(Field);

            Attack(sim, rat, second, isPush: withDamage);
            if (withDamage)
            {
                sim.RequestDamage(rat, 1, source: first);
            }
            else
            {
                Attack(sim, rat, first, isPush: true);
            }

            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<LastAttacker>(rat), Is.EqualTo(new LastAttacker { Unit = first, Tick = sim.CurrentTick }));
        }

        /// <summary>A world in which the characters decide nothing, after its first tick.</summary>
        private SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            var sim = new SimTestWorld(content, ticks: 1);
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

        /// <summary>A warrior alone in the field, at a local position.</summary>
        private Entity Solo(SimTestWorld sim, float2 position)
        {
            var hero = sim.Hire("hero", "warrior");
            Send(sim, hero);
            sim.Teleport(hero, position);
            return hero;
        }

        private void Send(SimTestWorld sim, params Entity[] members)
        {
            sim.SendGroup(sim.CreateGroup(members), Field);
        }

        /// <summary>One damage to the target, credited to the source, and the tick it lands in.</summary>
        private void Hit(SimTestWorld sim, Entity target, Entity source)
        {
            sim.RequestDamage(target, 1, source: source);
            sim.Tick();
        }

        /// <summary>A push or a debuff that fails its roll, for the next tick.</summary>
        private void Attack(SimTestWorld sim, Entity target, Entity source, bool isPush)
        {
            if (isPush)
            {
                sim.Queue(new PushRequest { Target = target, Source = source, Direction = new float2(0f, 1f), Distance = 1f });
            }
            else
            {
                sim.Queue(new ApplyEffectRequest { Target = target, Source = source, EffectId = new ContentId("poison"), ChancePermille = 0, Level = 1, PowerPercent = 100 });
            }
        }

        private Entity TargetOf(SimTestWorld sim, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<EnemyTarget>(enemy).Value;
        }

        private void AssertWalksHome(SimTestWorld sim, Entity enemy)
        {
            for (int tick = 0; tick < 200 && math.distance(sim.LocalPosition(enemy), Home) > ReturnHomeDistance; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, enemy), Is.EqualTo(Entity.Null), $"tick {tick} of the way home");
            }

            Assert.That(math.distance(sim.LocalPosition(enemy), Home), Is.LessThanOrEqualTo(ReturnHomeDistance));
        }

        /// <summary>The test content with rats at a tenth of the speed.</summary>
        private ContentDefinitions SlowRats()
        {
            var content = new TestContent().Create();
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MoveSpeed = 10;
            return content;
        }
    }
}
