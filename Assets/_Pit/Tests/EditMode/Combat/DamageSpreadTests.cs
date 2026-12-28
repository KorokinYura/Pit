using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Combat
{
    public sealed class DamageSpreadTests
    {
        private const string Arena = "arena";
        private const int Spread = 10;

        [Test]
        public void Hit_DamageVariesWithinSpread_AfterDefense()
        {
            using var sim = NewSim(StrongWarrior(), seed: 3);
            var hero = Solo(sim);
            var king = SpawnKing(sim);

            var hits = Hits(sim, hero, king, 40);

            Assert.That(hits, Is.All.InRange(90, 110), "attack 120 against defense 120 is 100, spread 10%");
            Assert.That(hits.Distinct().ToList(), Has.Count.GreaterThan(3), "the hits actually vary");
        }

        [Test]
        public void Crit_MultipliesTheSpreadHit()
        {
            var content = StrongWarrior();
            var warrior = content.Classes.Find(characterClass => characterClass.Key == "warrior");
            warrior.BaseStats.BasicCritChance = 1000;
            warrior.BaseStats.BasicCritPower = 200;
            using var sim = NewSim(content, seed: 3);
            var hero = Solo(sim);
            var king = SpawnKing(sim);

            var hits = Hits(sim, hero, king, 40);

            Assert.That(hits, Is.All.InRange(180, 220).And.All.Matches<int>(hit => hit % 2 == 0), "the spread hit doubled");
        }

        [Test]
        public void DamageOverTime_DoesNotSpread()
        {
            using var sim = NewSim(new TestContent().Create(), seed: 3);
            var target = sim.CreateStatEntity(maxHp: 1000, currentHp: 1000);
            sim.EntityManager.AddBuffer<ActiveEffect>(target);
            sim.EntityManager.AddComponentData(target, new LastDamagedBy { Source = Entity.Null });
            sim.EntityManager.AddComponent<Dead>(target);
            sim.EntityManager.SetComponentEnabled<Dead>(target, false);
            sim.EntityManager.AddComponent<Stunned>(target);
            sim.EntityManager.SetComponentEnabled<Stunned>(target, false);
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId("poison"), Level = 1, PowerPercent = 100, HitDamage = PointReads.Hundredths(3), RemainingTicks = 500 });
            var randomState = sim.GetSingleton<SimRandom>().Value.state;

            int before = sim.EntityManager.HealthOf(target);
            var drops = new List<int>();
            for (int second = 0; second < 5; second++)
            {
                sim.Tick(10);
                int now = sim.EntityManager.HealthOf(target);
                drops.Add(before - now);
                before = now;
            }

            Assert.That(drops, Is.All.EqualTo(3), "poison: exact damage every second");
            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.EqualTo(randomState), "no random drawn");
        }

        [Test]
        public void Heal_DoesNotSpread()
        {
            using var sim = NewSim(new TestContent().Create(), seed: 3);
            var hero = Solo(sim);
            var randomState = sim.GetSingleton<SimRandom>().Value.state;
            sim.EntityManager.SetHealth(hero, 50);

            sim.OrderSkill(hero, "second_wind", hero);
            sim.Tick();

            Assert.That(sim.EntityManager.HealthOf(hero), Is.EqualTo(80), "30% of 100, exact");
            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.EqualTo(randomState));
        }

        [Test]
        public void SameSeed_SameDamageSequence()
        {
            List<int> Series(uint seed)
            {
                using var sim = NewSim(StrongWarrior(), seed);
                return Hits(sim, Solo(sim), SpawnKing(sim), 10);
            }

            Assert.That(Series(5), Is.EqualTo(Series(5)));
        }

        /// <summary>
        /// Shots that land with everything a hit counts but a crit: the least of them does exactly SkillHits.LeastDamage. A step
        /// added to SkillHits.Request alone parts the two.
        /// </summary>
        [Test]
        public void LandedShots_TheLeastIsLeastDamage()
        {
            var content = new ShootContent().Add(StrongWarrior());
            var warrior = content.Classes.Find(characterClass => characterClass.Key == "warrior");
            (warrior.BasicAttackSkill, warrior.Skills) = (ShootContent.Shoot, new List<string> { ShootContent.Shoot });
            using var sim = NewSim(content, seed: 3);
            var hero = Solo(sim);
            var king = SpawnKing(sim);
            var place = sim.EntityManager.GetComponentData<LocalTransform>(king).Position;
            var shot = new Projectile
            {
                Target = king,
                TargetId = sim.EntityManager.GetComponentData<PersistentId>(king).Value,
                TargetPlace = place.xy,
                Source = hero,
                SourceTeam = sim.EntityManager.GetComponentData<Team>(hero).Value,
                SourceId = sim.EntityManager.GetComponentData<PersistentId>(hero).Value,
                SkillId = new ContentId(ShootContent.Shoot),
                Level = 1,
                SourceStats = sim.EntityManager.GetComponentData<FinalStats>(hero).Value,
                Crit = new int2(0, 300),
                AttackShare = StatRules.WholeAttack * 70 / 100,
                LaunchTick = sim.CurrentTick,
            };
            (shot.SourceStats.Attack, shot.SourceStats.MagicAttack, shot.SourceStats.ShotMagic, shot.SourceStats.DamageDealt) = (5000, 3000, 40, -25);
            int least = LeastDamage(sim, shot, king);
            var shots = new HandMadeShots(sim.EntityManager);
            for (int i = 0; i < 200; i++)
            {
                shots.Launch(shot, place + new float3(0f, 1f, 0f), sim.EntityManager.GetSharedComponent<LocationId>(hero));
            }

            var landed = new List<int>();
            for (int tick = 0; tick < 5; tick++)
            {
                sim.Tick();
                landed.AddRange(sim.Events<HitEvent>().Select(hit => hit.Amount));
            }

            Assert.That(landed, Has.Count.EqualTo(200), "precondition");
            Assert.That(landed.Distinct().Count(), Is.GreaterThan(10), "precondition: they spread");
            Assert.That(landed.Min(), Is.EqualTo(least));
        }

        private int LeastDamage(SimTestWorld sim, in Projectile shot, Entity target)
        {
            ref var state = ref sim.World.Unmanaged.ResolveSystemStateRef(sim.World.GetExistingSystem<LookupSourceSystem>());
            var hits = new SkillHits(ref state);
            hits.Update(ref state);
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            return hits.LeastDamage(hits.OriginOf(shot), target, ref content.Value.Skills[content.Value.FindSkill(shot.SkillId)], sim.GetSingleton<CombatRules>());
        }

        /// <summary>Orders the basic attack count times and returns the damage of each hit.</summary>
        private List<int> Hits(SimTestWorld sim, Entity hero, Entity king, int count)
        {
            var hits = new List<int>();
            for (int i = 0; i < count; i++)
            {
                int before = sim.EntityManager.HealthOf(king);
                sim.OrderSkill(hero, "slash", king);
                sim.Tick();
                hits.Add(before - sim.EntityManager.HealthOf(king));
                sim.Tick(10);
            }

            return hits;
        }

        /// <summary>Attack 120 against a rat king with defense 120 and plenty of HP: a base hit of exactly 100.</summary>
        private ContentDefinitions StrongWarrior()
        {
            var content = new TestContent().Create();
            content.Classes.Find(characterClass => characterClass.Key == "warrior").BaseStats.Attack = 120;
            var king = content.Enemies.Find(enemy => enemy.Key == "rat_king");
            king.Stats.Defense = 120;
            king.Stats.MaxHp = 1_000_000;
            return content;
        }

        private SimTestWorld NewSim(ContentDefinitions content, uint seed)
        {
            var sim = new SimTestWorld(content, seed);
            try
            {
                sim.DisableDecisions();
                var rules = sim.GetSingleton<CombatRules>();
                rules.DamageSpreadPercent = Spread;
                sim.SetSingleton(rules);
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private Entity Solo(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            return hero;
        }

        private Entity SpawnKing(SimTestWorld sim)
        {
            return sim.SpawnEnemy("rat_king", Arena, new float2(2.5f, 1.5f));
        }
    }
}
