using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Movement;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Effects;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.AI
{
    /// <summary>
    /// The training dummy: it heals at once, stays where it is and gives nothing; no character goes for it by itself, but an order and
    /// an area skill hit it, and enemies act as if it weren't there. The hero stands in the middle of the arena, bodies are 0.3 in radius.
    /// </summary>
    public sealed class DummyTests : ControlFixture
    {
        private const string Slash = "slash";
        private const string BattleCry = "battle_cry";
        private const string Training = "training";
        /// <summary>Longer than a walk across the arena and a swing after it.</summary>
        private const int LongEnough = 60;
        /// <summary>0.2 from the hero's edge.</summary>
        private const float Beside = 0.8f;

        [Test]
        public void ManyDeadlyHitsInOneTick_AllTold_NothingLost()
        {
            using var sim = NewSim(Content());
            var hero = Hero(sim);
            var dummy = Dummy(sim, At(0f, Beside));
            for (int i = 0; i < 20; i++)
            {
                sim.RequestDamage(dummy, 1000 + i, source: hero);
            }

            sim.Tick();

            Assert.That(Hits(sim).Select(hit => hit.Points()), Is.EquivalentTo(Enumerable.Range(1000, 20)), "every number is shown");
            AssertWhole(sim, dummy);
            sim.Tick(LongEnough);
            AssertWhole(sim, dummy);
        }

        [Test]
        public void Poison_HitsOnAndOn_NothingLost()
        {
            using var sim = NewSim(Content());
            var hero = Hero(sim);
            var dummy = Dummy(sim, At(0f, Beside));

            Land(sim, dummy, StunContent.Venom, hero);
            int hits = 0;
            for (int i = 0; i <= StunContent.VenomTicks; i++)
            {
                sim.Tick();
                hits += Hits(sim).Count(hit => hit.Target == dummy);
                AssertWhole(sim, dummy);
            }

            Assert.That(hits, Is.EqualTo(2));
        }

        [Test]
        public void PushAndStun_DontLand()
        {
            using var sim = NewSim(Content());
            var hero = Hero(sim);
            var place = At(0f, 1.2f);
            var dummy = Dummy(sim, place);
            var rat = Rats(sim, At(180f, 1.2f)).Single();

            Use(sim, hero, PushContent.Wave, dummy);
            sim.Tick(PushContent.WaveTicks);
            Land(sim, dummy, Stun, hero);

            Assert.That(math.distance(sim.LocalPosition(rat), Center), Is.GreaterThan(2f), "precondition: the wave pushes");
            Assert.That(math.distance(sim.LocalPosition(dummy), place), Is.LessThan(0.001f));
            Assert.That(IsStunned(sim, dummy), Is.False);
        }

        /// <summary>No kill, so nothing of one: no gold, experience, loot or quest count.</summary>
        [Test]
        public void DeadlyBlow_GivesNothing()
        {
            var content = Content();
            content.Quests.Add(new QuestDefinition { Key = Training, Objectives = new List<QuestObjectiveDefinition> { new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Kill, Enemy = DummyContent.Dummy, Count = 1 } } });
            using var sim = NewSim(content);
            sim.TakeQuest(Training);
            var hero = Hero(sim);
            var dummy = Dummy(sim, At(0f, Beside));
            long gold = sim.Gold;

            sim.RequestDamage(dummy, 1000, source: hero);
            sim.Tick(3);

            Assert.That(sim.Gold, Is.EqualTo(gold));
            Assert.That(sim.EntityManager.GetComponentData<Character>(hero).Xp, Is.Zero);
            Assert.That(sim.CountEntitiesWith<GroundItem>(), Is.Zero);
            Assert.That(sim.ActiveQuests.Single().Progress[0], Is.Zero);
        }

        /// <summary>The debug panel's kill leaves it, and finds nobody where only a dummy stands.</summary>
        [Test]
        public void KillEnemies_LeavesIt()
        {
            using var sim = NewSim(Content());
            var hero = Hero(sim);
            var dummy = Dummy(sim, At(0f, Beside));
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;

            sim.Queue(new KillEnemiesRequest { Group = group, Killer = hero });
            sim.Tick();
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "No enemies to kill." }));

            var rat = Rats(sim, At(90f, 2f)).Single();
            sim.Queue(new KillEnemiesRequest { Group = group, Killer = hero });
            sim.Tick();
            Assert.That(sim.EntityManager.Exists(rat) && sim.EntityManager.HealthOf(rat) > 0, Is.False, "the rat died");
            AssertWhole(sim, dummy);
        }

        [Test]
        public void CharacterByItself_LeavesIt([Values] ControlMode mode)
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, mode);
            Dummy(sim, At(0f, Beside));

            Assert.That(sim.SkillsSwung(hero, LongEnough), Is.Empty);
            Assert.That(math.distance(sim.LocalPosition(hero), Center), Is.LessThan(0.01f), "it stands");
        }

        /// <summary>The enemy behind the dummy is found as if the dummy weren't there.</summary>
        [Test]
        public void CharacterByItself_GoesForTheRatBehindIt([Values] ControlMode mode)
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, mode);
            Dummy(sim, At(0f, Beside));
            var rat = Rats(sim, At(0f, 3f)).Single();

            sim.TickUntilSwung(hero, Slash, rat);
        }

        [Test]
        public void LoopedAreaSkill_DummyAlone_NotUsed([Values(AreaContent.Spin, PushContent.Wave)] string skill)
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, ControlMode.Auto);
            Loop(sim, hero, skill);
            Dummy(sim, At(0f, Beside));

            Assert.That(sim.SkillsSwung(hero, LongEnough), Is.Empty);
        }

        /// <summary>
        /// The rat beside it, which a shot of the hero's is sure to kill, is no reason either: with both left out nobody is left. Without
        /// the shot the rat is one.
        /// </summary>
        [Test]
        public void LoopedWave_DummyAndADyingRat_NotUsed([Values] bool isDying)
        {
            var content = new ShootContent().Add(Content());
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = 1;
            using var sim = NewSim(content);
            var hero = Solo(sim, ControlMode.Auto);
            Loop(sim, hero, PushContent.Wave);
            Dummy(sim, At(0f, Beside));
            var rat = Rats(sim, At(180f, 1.2f)).Single();
            if (isDying)
            {
                ShootFromAfar(sim, hero, rat);
            }

            Assert.That(sim.SkillsSwung(hero, LongEnough).Contains(new ContentId(PushContent.Wave)), Is.EqualTo(!isDying));
            Assert.That(!isDying || sim.EntityManager.Exists(rat), Is.True, "precondition: the shot is still in the air");
        }

        [Test]
        public void LoopedAreaSkill_RatToo_HitsBoth()
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, ControlMode.Auto);
            Loop(sim, hero, AreaContent.Spin);
            var dummy = Dummy(sim, At(0f, 1.2f));
            var rat = Rats(sim, At(180f, 1.2f)).Single();

            sim.Tick();
            for (int i = 0; i < LongEnough && Hits(sim).Length == 0; i++)
            {
                sim.Tick();
            }

            Assert.That(Hits(sim).Select(hit => hit.Target), Is.EquivalentTo(new[] { dummy, rat }));
        }

        /// <summary>A costly looped buff waits for an enemy near, and the dummy is none; a rat out of the search distance is.</summary>
        [Test]
        public void CostlyLoopedBuff_DummyIsNoEnemyNear([Values] bool isRat)
        {
            var content = Content();
            Skill(content, BattleCry).ManaCost = 10;
            using var sim = NewSim(content);
            var hero = Solo(sim, ControlMode.Auto);
            sim.SetSearchRadius(hero, 2f);
            Loop(sim, hero, BattleCry);
            var place = At(0f, 3.5f);
            _ = isRat ? Rats(sim, place).Single() : Dummy(sim, place);

            Assert.That(sim.SkillsSwung(hero, 5), Is.EqualTo(isRat ? new[] { new ContentId(BattleCry) } : new ContentId[0]));
        }

        /// <summary>Struck, it counts as angry for RetaliationTicks, as any enemy; loot beside an angry enemy waits, but not beside a dummy.</summary>
        [Test]
        public void Loot_PickedUpBesideIt()
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, ControlMode.Auto);
            var dummy = Dummy(sim, At(0f, 3f));
            Land(sim, dummy, StunContent.Venom, hero);
            Assert.That(sim.EntityManager.GetComponentData<LastAttacker>(dummy).Unit, Is.EqualTo(hero), "precondition");
            // Away from the dummy: on the way to it a hero that goes for the dummy would pick it up in passing.
            sim.DropItem("rat_tail", 1, Arena, At(180f, 2f));

            sim.Tick(sim.GetSingleton<DecisionRules>().RetaliationTicks - 10);

            Assert.That(sim.GetSingleton<DecisionRules>().IsAttackRecent(sim.EntityManager.GetComponentData<LastAttacker>(dummy), sim.CurrentTick), Is.True, "precondition: still angry");
            Assert.That(sim.CountOf(hero, "rat_tail"), Is.EqualTo(1));
        }

        /// <summary>A player's order is carried out on and on; back on autobattle the character forgets it.</summary>
        [Test]
        public void Order_HitsItUntilAutobattle()
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, ControlMode.Manual);
            var dummy = Dummy(sim, At(0f, 3f));

            sim.OrderManualAttack(hero, dummy);
            Assert.That(sim.SkillsSwung(hero, LongEnough), Has.Count.GreaterThanOrEqualTo(3).And.All.EqualTo(new ContentId(Slash)));
            AssertWhole(sim, dummy);

            sim.SetControlMode(hero, ControlMode.Auto);
            sim.Tick(10);
            Assert.That(sim.SkillsSwung(hero, LongEnough), Is.Empty);
        }

        /// <summary>It never bites back, turns to nobody and calls nobody.</summary>
        [Test]
        public void Struck_DoesNothing()
        {
            using var sim = NewSim(Content());
            sim.EnableSystem<EnemyDecisionSystem>();
            var hero = Hero(sim);
            var place = At(0f, Beside);
            var dummy = Dummy(sim, place);

            for (int i = 0; i < LongEnough; i++)
            {
                sim.RequestDamage(dummy, 5, source: hero);
                sim.Tick();
                Assert.That(IsSwinging(sim, dummy), Is.False);
            }

            Assert.That(sim.EntityManager.GetComponentData<EnemyTarget>(dummy).Value, Is.EqualTo(Entity.Null));
            Assert.That(math.distance(sim.LocalPosition(dummy), place), Is.LessThan(0.001f));
            Assert.That(Lost(sim, hero), Is.Zero);
        }

        /// <summary>An aggressive enemy comes for the hero in the same tick, by the same way, with a dummy near as without one.</summary>
        [Test]
        public void AggressiveEnemy_ActsAsWithoutIt()
        {
            Assert.That(Attack(true), Is.EqualTo(Attack(false)));

            (float2, int) Attack(bool hasDummy)
            {
                using var sim = NewSim(Content());
                sim.EnableSystem<EnemyDecisionSystem>();
                var hero = Hero(sim);
                if (hasDummy)
                {
                    Dummy(sim, At(90f, 1f));
                }

                var rat = Rats(sim, At(0f, 3f)).Single();
                sim.Tick(LongEnough);
                Assert.That(Lost(sim, hero), Is.Positive, "precondition: it bites");
                return (math.round(sim.LocalPosition(rat) * 100f), Lost(sim, hero));
            }
        }

        /// <summary>Straight at it, where a body that can't be pushed would hold the walker up for good.</summary>
        [Test]
        public void WalkThroughIt_GetsPast_DummyStays()
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, ControlMode.Manual);
            sim.SetAutoAttack(hero, false);
            var place = At(0f, 1.5f);
            var dummy = Dummy(sim, place);
            var goal = At(0f, 3.5f);

            sim.OrderManualMove(hero, goal);
            sim.Tick(LongEnough);

            Assert.That(math.distance(sim.LocalPosition(dummy), place), Is.LessThan(0.001f), "the dummy stays");
            Assert.That(math.distance(sim.LocalPosition(hero), goal), Is.LessThan(0.3f), $"the hero stopped at {sim.LocalPosition(hero)}");
        }

        /// <summary>The test content with stuns, pushes and area skills, rats no test kills but by the debug kill, and the dummy.</summary>
        private ContentDefinitions Content()
        {
            return new DummyContent().Add(new AreaContent().Add(new PushContent().Add(StunningContent())));
        }

        private Entity Dummy(SimTestWorld sim, float2 position)
        {
            return sim.SpawnEnemy(DummyContent.Dummy, Arena, position);
        }

        /// <summary>A hero in the middle that decides from here on, with only its basic attack.</summary>
        private Entity Solo(SimTestWorld sim, ControlMode mode)
        {
            var hero = Hero(sim);
            sim.SetAutoAttack(hero, true);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.SetControlMode(hero, mode);
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            for (int slot = 0; slot < bar.Length; slot++)
            {
                bar[slot] = default;
            }

            sim.EnableSystem<CharacterDecisionSystem>();
            return hero;
        }

        private void Loop(SimTestWorld sim, Entity hero, string skill)
        {
            sim.SetKnownLevel(hero, skill, 1);
            sim.PutOnBar(hero, 0, skill, isLooped: true);
        }

        /// <summary>A shot of the hero's that would kill the unit, so far away that it doesn't land during a test.</summary>
        private void ShootFromAfar(SimTestWorld sim, Entity hero, Entity target)
        {
            var entities = sim.EntityManager;
            var place = entities.GetComponentData<LocalTransform>(target).Position.xy;
            var shot = new Projectile
            {
                Target = target,
                TargetId = entities.GetComponentData<PersistentId>(target).Value,
                TargetPlace = place,
                Source = hero,
                SourceTeam = entities.GetComponentData<Team>(hero).Value,
                SourceId = entities.GetComponentData<PersistentId>(hero).Value,
                SkillId = new ContentId(ShootContent.Shoot),
                Level = 1,
                SourceStats = entities.GetComponentData<FinalStats>(hero).Value,
                Crit = new int2(0, 100),
                AttackShare = StatRules.WholeAttack,
                LaunchTick = sim.CurrentTick,
            };
            new HandMadeShots(entities).Launch(shot, new float3(place + new float2(0f, 200f), 0f), entities.GetSharedComponent<LocationId>(hero));
        }

        private void AssertWhole(SimTestWorld sim, Entity dummy)
        {
            Assert.That(sim.EntityManager.HealthOf(dummy), Is.EqualTo(DummyContent.Health));
            Assert.That(sim.EntityManager.IsComponentEnabled<Dead>(dummy), Is.False);
        }
    }
}
