using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// Shots (Plan 06 M5): the hit of a skill with a ProjectileSpeed flies to its target and lands there. The test's shoot
    /// deals 100% (a warrior's Attack is 12, a rat has 30 HP and no Defense), reaches 7 tiles and flies 12 a second, 1.2 a
    /// tick; it has no ImpactTicks, so the projectile leaves in the tick it is ordered in.
    /// </summary>
    public sealed class ProjectileTests
    {
        private const string Arena = "arena";
        private const string Shoot = ShootContent.Shoot;
        /// <summary>The arena's entry, where a lone hero stands.</summary>
        private static readonly float2 Entry = new float2(1.5f, 1.5f);
        /// <summary>6 tiles from the entry, center to center.</summary>
        private static readonly float2 Far = new float2(7.5f, 1.5f);

        [Test]
        public void Impact_LaunchesProjectile_NoDamageYet()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Fire(sim, hero, rat);

            var projectile = sim.Projectiles().Single();
            var flying = sim.EntityManager.GetComponentData<Projectile>(projectile);
            Assert.That((flying.Target, flying.Source, flying.SkillId, flying.Level, flying.LaunchTick), Is.EqualTo((rat, hero, new ContentId(Shoot), 1, sim.CurrentTick)));
            Assert.That((flying.SourceTeam, flying.TargetId, flying.AreaRadius), Is.EqualTo((TeamKind.Players, sim.EntityManager.GetComponentData<PersistentId>(rat).Value, 0f)));
            Assert.That(flying.SourceStats.Attack, Is.EqualTo(PointReads.Hundredths(12)));
            Assert.That(sim.EntityManager.GetSharedComponent<LocationId>(projectile), Is.EqualTo(sim.EntityManager.GetSharedComponent<LocationId>(hero)));
            Assert.That(sim.LocalPosition(projectile).x, Is.EqualTo(Entry.x + 1.2f).Within(1e-3f), "one step from the shooter");
            Assert.That(Hp(sim, rat), Is.EqualTo(30));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False, "the swing is over");
        }

        [Test]
        public void Arrives_AfterDistanceOverSpeed()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Fire(sim, hero, rat);

            sim.Tick(4);
            Assert.That(Hp(sim, rat), Is.EqualTo(30), "4.8 of 6 tiles flown when the 4th tick asks");
            sim.Tick();
            Assert.That(Hp(sim, rat), Is.EqualTo(18), "6 tiles at 12 a second: 5 ticks after the release");
            Assert.That(sim.Projectiles(), Is.Empty);
        }

        /// <summary>A target whose body the shooter's center is in is hit in the release tick; one that only touches it, a step later.</summary>
        [TestCase(0.2f, 0)]
        [TestCase(0.6f, 1)]
        public void PointBlank_HitsAtOnce(float distance, int ticksAfterRelease)
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Entry + new float2(distance, 0f));

            Fire(sim, hero, rat);
            Assert.That(Hp(sim, rat), Is.EqualTo(ticksAfterRelease == 0 ? 18 : 30));
            sim.Tick(ticksAfterRelease);

            Assert.That(Hp(sim, rat), Is.EqualTo(18));
            Assert.That(sim.Projectiles(), Is.Empty);
        }

        /// <summary>The last step ends on the target's center: a fast projectile never flies past it.</summary>
        [Test]
        public void LastStep_EndsOnTheTarget()
        {
            var content = ShotContent();
            Skill(content, Shoot).ProjectileSpeed = 100f;
            using var sim = NewSim(content);
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Fire(sim, hero, rat);

            Assert.That(math.distance(sim.LocalPosition(sim.Projectiles().Single()), sim.LocalPosition(rat)), Is.LessThan(1e-3f));
            sim.Tick();
            Assert.That(Hp(sim, rat), Is.EqualTo(18));
        }

        [Test]
        public void TargetWalksAway_StillHit()
        {
            var content = ShotContent();
            Skill(content, Shoot).Range = 3.5f;
            using var sim = NewSim(content);
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.OrderMove(rat, new float2(9.5f, 1.5f));

            Fire(sim, hero, rat);
            sim.Tick(5);

            Assert.That(sim.LocalPosition(rat).x - Entry.x - 0.6f, Is.GreaterThan(3.5f), "precondition: out of the shot's range by now");
            Assert.That(Hp(sim, rat), Is.EqualTo(18));
        }

        /// <summary>
        /// A target whose step (0.5 a tick at MoveSpeed 200) is longer than its body's radius (0.3) is never under the
        /// projectile when the flight looks, and is hit all the same.
        /// </summary>
        [Test]
        public void FastTargetWalksAway_StillHit()
        {
            var content = ShotContent();
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MoveSpeed = 200;
            using var sim = NewSim(content);
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(3.5f, 1.5f));
            sim.OrderMove(rat, new float2(9.5f, 1.5f));

            Fire(sim, hero, rat);
            sim.Tick(4);

            Assert.That(sim.LocalPosition(rat).x, Is.InRange(5f, 9f), "precondition: walking all the time");
            Assert.That(Hp(sim, rat), Is.EqualTo(18), "2 tiles, closing in by 0.7 a tick: 2 steps, the last one, the hit");
            Assert.That(sim.Projectiles(), Is.Empty);
        }

        /// <summary>A velocity is no movement: a target pressed against a wall is hit where it stands, in the time its distance takes.</summary>
        [Test]
        public void TargetPushesAgainstWall_StillHit()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(9.7f, 1.5f));
            sim.Teleport(hero, new float2(3.7f, 1.5f));
            sim.DisableSystem<UnitMovementSystem>();

            sim.OrderSkill(hero, Shoot, rat);
            for (int i = 0; i < 6; i++)
            {
                sim.EntityManager.SetComponentData(rat, new PhysicsVelocity { Linear = new float3(5f, 0f, 0f) });
                sim.Tick();
            }

            Assert.That(sim.LocalPosition(rat).x, Is.EqualTo(9.7f).Within(0.05f), "precondition: the wall held it");
            Assert.That(Hp(sim, rat), Is.EqualTo(18));
            Assert.That(sim.Projectiles(), Is.Empty);
        }

        [Test]
        public void HitsOnlyItsTarget()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var between = sim.SpawnEnemy("rat", Arena, new float2(4.5f, 1.5f));
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Fire(sim, hero, rat);
            sim.Tick(5);

            Assert.That((Hp(sim, between), Hp(sim, rat)), Is.EqualTo((30, 18)));
            Assert.That(math.distance(sim.LocalPosition(between), new float2(4.5f, 1.5f)), Is.LessThan(1e-3f), "nothing pushed it");
        }

        /// <summary>
        /// A basic attack's shot vanishes with its target, a skill's flies on to where that one last was; neither hits anybody. At
        /// 100 a second the first step is the last one: a target that dies during it isn't hit either.
        /// </summary>
        [Test]
        public void TargetDies_BasicShotGone_SkillsFliesOn_NoHit([Values(12f, 100f)] float projectileSpeed, [Values] bool isBasic)
        {
            var content = ShotContent(isBasic);
            Skill(content, Shoot).ProjectileSpeed = projectileSpeed;
            using var sim = NewSim(content);
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            var near = sim.SpawnEnemy("rat", Arena, new float2(7.5f, 2.5f));

            Fire(sim, hero, rat);
            AssertInFlight(sim);
            sim.RequestDamage(rat, 1000);
            sim.Tick();
            Assert.That(sim.EntityManager.Exists(rat), Is.False, "precondition: dead");
            sim.Tick();

            // At 100 a second it is over the place by now.
            AssertLost(sim, isGone: isBasic || projectileSpeed > 12f);
            Assert.That(Hp(sim, near), Is.EqualTo(30));
        }

        /// <summary>It flies on to where the flight last saw the target and ends there, though a neighbour stands at that very place.</summary>
        [Test]
        public void TargetDies_SkillsShot_EndsWhereItLastWas()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            var last = Far + new float2(0f, 2f);

            Fire(sim, hero, rat);
            sim.Teleport(rat, last);
            sim.RequestDamage(rat, 1000);
            sim.Tick();
            Assert.That(sim.EntityManager.Exists(rat), Is.False, "precondition: dead");
            var near = sim.SpawnEnemy("rat", Arena, last);
            var place = float2.zero;
            for (int i = 0; i < 10 && sim.Projectiles().Length > 0; i++)
            {
                place = sim.LocalPosition(sim.Projectiles().Single());
                sim.Tick();
            }

            Assert.That(sim.Projectiles(), Is.Empty);
            Assert.That(math.distance(place, last), Is.LessThan(0.01f));
            Assert.That(Hp(sim, near), Is.EqualTo(30));
        }

        /// <summary>
        /// A character that falls and is raised by a Rejoin before the next step of the flight is alive in the location every
        /// time the flight looks, but the shot was at its last life.
        /// </summary>
        [Test]
        public void TargetDiesAndRejoins_NoHit([Values] bool isBasic)
        {
            using var sim = NewSim(ShotContent(isBasic));
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero, sim.Hire("other", "warrior"));
            sim.SendGroup(group, Arena);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Fire(sim, rat, hero);
            AssertInFlight(sim);
            sim.RequestDamage(hero, 1000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: fell");
            sim.Rejoin(group);

            Assert.That(sim.EntityManager.IsComponentEnabled<Dead>(hero), Is.False, "precondition: back in the tick after");
            AssertLost(sim, isBasic);
            sim.Tick(4);

            Fire(sim, rat, hero);
            sim.Tick(7);
            Assert.That(Hp(sim, hero), Is.EqualTo(98), "a shot at its new life lands");
        }

        [Test]
        public void TargetRecalled_NoHit([Values] bool isBasic)
        {
            using var sim = NewSim(ShotContent(isBasic));
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, Arena);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Fire(sim, rat, hero);
            AssertInFlight(sim);
            sim.Recall(group);
            Assert.That(sim.Projectiles().Length, Is.EqualTo(isBasic ? 0 : 1));
            sim.SendGroup(group, Arena);
            sim.Teleport(hero, Entry + new float2(0f, 4f));

            AssertNoHits(sim, 6);
            Assert.That(sim.Projectiles(), Is.Empty);
            Assert.That(Hp(sim, hero), Is.EqualTo(100));
        }

        [Test]
        public void TargetInAnotherLocation_NoHit([Values] bool isBasic)
        {
            using var sim = NewSim(ShotContent(isBasic));
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Fire(sim, hero, rat);
            AssertInFlight(sim);
            var elsewhere = sim.EntityManager.GetComponentData<Location>(sim.GetLocation("cellar"));
            sim.EntityManager.SetSharedComponent(rat, new LocationId { Index = elsewhere.Index });
            sim.Tick();

            AssertLost(sim, isBasic);
        }

        /// <summary>Both hits are requested in one tick; ApplyDamageSystem's order gives the kill to the lower source id.</summary>
        [Test]
        public void TwoArriveSameTick_FirstKills_SecondNoHit()
        {
            var content = ShotContent();
            Poison(content, Shoot);
            using var sim = NewSim(content);
            var first = sim.Hire("first", "warrior");
            var second = sim.Hire("second", "warrior");
            sim.SendGroup(sim.CreateGroup(second, first), Arena);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 5.5f));
            sim.Teleport(first, new float2(1.5f, 5.5f));
            sim.Teleport(second, new float2(9.5f, 5.5f));
            sim.EntityManager.SetHealth(rat, 10);

            sim.OrderSkill(second, Shoot, rat);
            Fire(sim, first, rat);
            Assert.That(sim.Projectiles().Length, Is.EqualTo(2), "precondition: both in the air");
            for (int i = 0; i < 10 && sim.CountEntitiesWith<HitEvent>() == 0; i++)
            {
                sim.Tick();
            }

            var hit = Events<HitEvent>(sim).Single();
            Assert.That((hit.Source, hit.Points()), Is.EqualTo((first, 12)));
            Assert.That(Events<UnitDiedEvent>(sim).Single().Killer, Is.EqualTo(first));
            Assert.That(sim.Projectiles(), Is.Empty, "both arrived");
            Assert.That(sim.EntityManager.Exists(rat), Is.False);
            Assert.That(CountUnitsWithEffects(sim), Is.Zero);
            Assert.That(sim.CountEntitiesWith<ApplyEffectRequest>(), Is.Zero);
            AssertNoHits(sim, 12);
        }

        [Test]
        public void AttackFixedAtRelease()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            sim.OrderSkill(hero, "drink_rage", hero);
            sim.Tick();
            sim.EntityManager.GetBuffer<ActiveEffect>(hero).ElementAt(0).RemainingTicks = 3;

            Fire(sim, hero, rat);
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(1560), "precondition: 12 + 30%");
            sim.Tick(4);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(12), "precondition: the buff ended in flight");
            sim.Tick();

            Assert.That(sim.EntityManager.HealthInHundredths(rat), Is.EqualTo(3000 - 1560));
        }

        [Test]
        public void DefenseAtArrival()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Fire(sim, hero, rat);
            sim.AddModifier(rat, StatType.Defense, 20);
            sim.Tick(5);

            Assert.That(Hp(sim, rat), Is.EqualTo(20), "12 against 100 + 20 takes 10");
        }

        /// <summary>The chance and power are the shooter's at the release, the roll is made at the arrival.</summary>
        [Test]
        public void CritFixedAtRelease_RolledAtArrival()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            sim.AddModifier(hero, StatType.PhysicalCritChance, 999);
            sim.AddModifier(hero, StatType.PhysicalCritPower, 200);
            sim.Tick();
            uint beforeShot = sim.GetSingleton<SimRandom>().Value.state;

            Fire(sim, hero, rat);
            sim.AddModifier(hero, StatType.PhysicalCritChance, -999);
            sim.Tick(4);
            Assert.That(Stats(sim, hero).PhysicalCritChance, Is.Zero, "precondition: no chance any more");
            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.EqualTo(beforeShot), "no roll before the arrival");
            sim.Tick();

            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.Not.EqualTo(beforeShot));
            Assert.That(Hp(sim, rat), Is.EqualTo(6), "30 - 12 * 200%");
        }

        [Test]
        public void ShooterDied_StillHurts_NoReward()
        {
            using var sim = NewSim();
            var hero = sim.Hire("hero", "warrior");
            var other = sim.Hire("other", "warrior");
            sim.SendGroup(sim.CreateGroup(hero, other), Arena);
            var rat = WeakRat(sim);

            Fire(sim, hero, rat);
            sim.RequestDamage(hero, 1000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: the shooter fell");

            AssertDiesWithoutReward(sim, rat, hero, other);
        }

        [Test]
        public void ShooterRecalled_NoReward()
        {
            using var sim = NewSim();
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, Arena);
            var rat = WeakRat(sim);

            Fire(sim, hero, rat);
            sim.Recall(group);

            AssertDiesWithoutReward(sim, rat, hero);
        }

        [Test]
        public void ShooterAlive_KillRewarded()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = WeakRat(sim);

            Fire(sim, hero, rat);
            sim.Tick(6);

            Assert.That(sim.EntityManager.Exists(rat), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<Character>(hero).Xp, Is.EqualTo(20));
        }

        /// <summary>Whether the shooter is alive in the location counts at the arrival: one that fell and came back gets its kill.</summary>
        [Test]
        public void ShooterRejoinedBeforeArrival_KillRewarded()
        {
            var content = ShotContent();
            Skill(content, Shoot).ProjectileSpeed = 6f;
            using var sim = NewSim(content);
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero, sim.Hire("other", "warrior"));
            sim.SendGroup(group, Arena);
            var rat = WeakRat(sim);

            Fire(sim, hero, rat);
            sim.RequestDamage(hero, 1000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: the shooter fell");
            sim.Rejoin(group);
            Assert.That(sim.EntityManager.IsComponentEnabled<Dead>(hero), Is.False, "precondition: it is back");
            AssertInFlight(sim);
            sim.Tick(12);

            Assert.That(sim.EntityManager.Exists(rat), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<Character>(hero).Xp, Is.GreaterThan(0));
            Assert.That(sim.Gold, Is.GreaterThan(0));
        }

        /// <summary>Content without the skill any more: the projectile goes, nothing else happens.</summary>
        [Test]
        public void SkillGoneFromContent_ProjectileGone_NoHit()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Fire(sim, hero, rat);
            var projectile = sim.Projectiles().Single();
            var flying = sim.EntityManager.GetComponentData<Projectile>(projectile);
            flying.SkillId = new ContentId("gone");
            sim.EntityManager.SetComponentData(projectile, flying);
            sim.Tick();

            Assert.That(sim.Projectiles(), Is.Empty);
            AssertNoHits(sim, 6);
            Assert.That(Hp(sim, rat), Is.EqualTo(30));
        }

        /// <summary>An enemy is destroyed by its death, unlike a character: its shot still lands, credited to nobody.</summary>
        [Test]
        public void ShooterDestroyed_StillHurts()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Fire(sim, rat, hero);
            sim.RequestDamage(rat, 1000);
            sim.Tick();
            Assert.That(sim.EntityManager.Exists(rat), Is.False, "precondition: the shooter is gone");
            sim.Tick(5);

            Assert.That(Hp(sim, hero), Is.EqualTo(98));
            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(hero).Source, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetComponentData<LastBlow>(hero).Tick, Is.Not.Zero, "a blow all the same");
        }

        /// <summary>
        /// The hit says which way the projectile flew, whatever became of the shooter: it walked off, fell or is gone. At point
        /// blank, where the projectile never moved, it is the way from the shooter.
        /// </summary>
        [TestCase(6f, false)]
        [TestCase(6f, true)]
        [TestCase(0.2f, false)]
        public void Hit_SaysTheWayTheProjectileFlew(float distance, bool isShooterGone)
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(Entry.x, Entry.y + distance));

            Fire(sim, rat, hero);
            if (isShooterGone)
            {
                sim.RequestDamage(rat, 1000);
            }
            else
            {
                sim.Teleport(rat, Entry + new float2(3f, 0f));
            }

            var hits = Events<HitEvent>(sim).Where(hit => hit.Target == hero).ToList();
            for (int i = 0; i < 6 && hits.Count == 0; i++)
            {
                sim.Tick();
                hits = Events<HitEvent>(sim).Where(hit => hit.Target == hero).ToList();
            }

            Assert.That(hits, Has.Count.EqualTo(1));
            Assert.That(hits[0].IsShot, Is.True);
            Assert.That(hits[0].SkillId, Is.EqualTo(new ContentId(Shoot)));
            Assert.That(math.distance(hits[0].ShotWay, new float2(0f, -1f)), Is.LessThan(1e-3f), $"{hits[0].ShotWay}");
        }

        /// <summary>Shooter and target at one point: there is no way to say, and it is a shot all the same.</summary>
        [Test]
        public void Hit_AtTheShootersPoint_IsAShot()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Entry);

            Fire(sim, rat, hero);

            var hits = Events<HitEvent>(sim).Where(hit => hit.Target == hero).ToList();
            Assert.That(hits, Has.Count.EqualTo(1));
            Assert.That(hits[0].ShotWay, Is.EqualTo(float2.zero), "precondition: no way");
            Assert.That(hits[0].IsShot, Is.True);
        }

        /// <summary>The effect keeps its shooter as the source even when that one is gone, as every effect does.</summary>
        [Test]
        public void EffectLandsAtArrival([Values] bool isShooterRecalled)
        {
            var content = ShotContent();
            Poison(content, Shoot);
            using var sim = NewSim(content);
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, Arena);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Fire(sim, hero, rat);
            if (isShooterRecalled)
            {
                sim.Recall(group);
            }
            else
            {
                sim.Tick();
            }

            sim.Tick(3);
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(rat).Length, Is.Zero, "still in the air");
            sim.Tick();

            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(rat).Length, Is.EqualTo(1));
            var effect = sim.EntityManager.GetBuffer<ActiveEffect>(rat)[0];
            Assert.That((effect.EffectId, effect.Source, effect.Level), Is.EqualTo((new ContentId("poison"), hero, 1)));
        }

        [Test]
        public void EnemyShot_HitsCharacter()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Fire(sim, rat, hero);
            sim.Tick(4);
            Assert.That(Hp(sim, hero), Is.EqualTo(100));
            sim.Tick();

            Assert.That(Hp(sim, hero), Is.EqualTo(98), "6 against defense 300");
        }

        /// <summary>A shot counts at the level its swing started with: a raise in flight changes nothing.</summary>
        [Test]
        public void RaisedInFlight_LandsAtItsLevel()
        {
            var content = ShotContent();
            Skill(content, Shoot).Raises.Add(new SkillLevelDefinition { Level = 2, CooldownTicks = 10, DamagePercent = 200 });
            using var sim = NewSim(content);
            var hero = Solo(sim);
            sim.SetKnownLevel(hero, Shoot, 1);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Fire(sim, hero, rat);
            sim.SetKnownLevel(hero, Shoot, 2);
            sim.Tick(4);
            Assert.That(Hp(sim, rat), Is.EqualTo(30));
            sim.Tick();

            Assert.That(Hp(sim, rat), Is.EqualTo(18));
        }

        [Test]
        public void SameSeed_SameResult()
        {
            var hashes = VolleyHashes(seed: 7);

            Assert.That(VolleyHashes(seed: 7), Is.EqualTo(hashes));
            Assert.That(VolleyHashes(seed: 8), Is.Not.EqualTo(hashes));
        }

        /// <summary>Arrivals of one tick roll in the order of launch tick and shooter id, not in the order of their entities.</summary>
        [Test]
        public void EntityOrder_ChangesNothing()
        {
            Assert.That(VolleyHashes(seed: 7, isShuffled: true), Is.EqualTo(VolleyHashes(seed: 7)));
        }

        /// <summary>One swing may launch at several targets: their arrivals in one tick roll in the order of the targets' ids.</summary>
        [Test]
        public void OneSwingAtTwoTargets_EntityOrder_ChangesNothing()
        {
            var damage = TwinShotDamage(isSwapped: false);

            Assert.That(damage.First, Is.Not.EqualTo(damage.Second), "precondition: the rolls differ, so their order shows");
            Assert.That(TwinShotDamage(isSwapped: true), Is.EqualTo(damage));
        }

        /// <summary>
        /// The damage, in hundredths, two rat kings at the same distance take from two projectiles of one swing, whose places in the chunk
        /// are swapped or not.
        /// </summary>
        private (int First, int Second) TwinShotDamage(bool isSwapped)
        {
            using var sim = new SimTestWorld(ShotContent(), seed: 7, decisions: false);
            var rules = sim.GetSingleton<CombatRules>();
            rules.DamageSpreadPercent = 50;
            sim.SetSingleton(rules);
            var hero = Solo(sim);
            var first = sim.SpawnEnemy("rat_king", Arena, new float2(7.5f, 1f));
            var second = sim.SpawnEnemy("rat_king", Arena, new float2(7.5f, 2f));

            Fire(sim, hero, first);
            var original = sim.Projectiles().Single();
            var copy = sim.EntityManager.Instantiate(original);
            var flying = sim.EntityManager.GetComponentData<Projectile>(original);
            (flying.Target, flying.TargetId) = (second, sim.EntityManager.GetComponentData<PersistentId>(second).Value);
            sim.EntityManager.SetComponentData(isSwapped ? original : copy, flying);
            Assert.That(sim.EntityManager.GetComponentData<Projectile>(sim.Projectiles()[0]).Target, Is.EqualTo(isSwapped ? second : first), "precondition: the order in the chunk");
            for (int i = 0; i < 10 && sim.CountEntitiesWith<HitEvent>() == 0; i++)
            {
                sim.Tick();
            }

            Assert.That(sim.CountEntitiesWith<HitEvent>(), Is.EqualTo(2), "precondition: both arrive in one tick");
            int whole = PointReads.Hundredths(120);
            return (whole - sim.EntityManager.HealthInHundredths(first), whole - sim.EntityManager.HealthInHundredths(second));
        }

        /// <summary>
        /// The state's hash on every tick of three shots at three rat kings that arrive in one tick, their damage spread by
        /// up to half.
        /// </summary>
        private List<ulong> VolleyHashes(uint seed, bool isShuffled = false)
        {
            using var sim = new SimTestWorld(ShotContent(), seed, decisions: false);
            var rules = sim.GetSingleton<CombatRules>();
            rules.DamageSpreadPercent = 50;
            sim.SetSingleton(rules);
            var shooters = new[] { sim.Hire("a", "warrior"), sim.Hire("b", "warrior"), sim.Hire("c", "warrior") };
            sim.SendGroup(sim.CreateGroup(shooters), Arena);
            for (int i = 0; i < shooters.Length; i++)
            {
                sim.Teleport(shooters[i], new float2(1.5f, 1.5f + (2f * i)));
                sim.OrderSkill(shooters[i], Shoot, sim.SpawnEnemy("rat_king", Arena, new float2(7.5f, 1.5f + (2f * i))));
            }

            sim.Tick();
            Assert.That(sim.Projectiles().Length, Is.EqualTo(3), "precondition: a volley");
            if (isShuffled)
            {
                // The copies go last in the chunk, and a destroyed entity's place is filled by the last one: b, a, c.
                var original = sim.Projectiles();
                sim.EntityManager.Instantiate(original[0]);
                sim.EntityManager.Instantiate(original[1]);
                sim.EntityManager.DestroyEntity(original[0]);
                sim.EntityManager.DestroyEntity(original[1]);
                Assert.That(sim.Projectiles().Select(entity => sim.EntityManager.GetComponentData<Projectile>(entity).Source), Is.EqualTo(new[] { shooters[1], shooters[0], shooters[2] }), "precondition: another order");
            }

            var hashes = new List<ulong>();
            for (int i = 0; i < 7; i++)
            {
                hashes.Add(new SimStateHasher().Hash(sim));
                sim.Tick();
            }

            Assert.That(sim.Projectiles(), Is.Empty, "all arrived");
            return hashes;
        }

        private SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            return new SimTestWorld(content ?? ShotContent(), decisions: false);
        }

        /// <param name="isBasic">Some bow shoots it, which makes it a basic attack in everyone's hands.</param>
        private ContentDefinitions ShotContent(bool isBasic = false)
        {
            var content = new ShootContent().Add(new TestContent().Create());
            if (isBasic)
            {
                content.Items.Add(new ItemDefinition { Key = "bow", Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.TwoHandedWeapon, Weapon = WeaponType.PhysicalBow, AttackSpeed = 100, BasicAttackSkill = Shoot, Modifiers = { new StatModifier { Stat = StatType.Attack, Flat = 1 }, new StatModifier { Stat = StatType.MagicAttack, Flat = 1 } } });
            }

            return content;
        }

        private void Poison(ContentDefinitions content, string skillKey)
        {
            Skill(content, skillKey).Effect = "poison";
            Skill(content, skillKey).EffectChancePermille = 1000;
        }

        private SkillDefinition Skill(ContentDefinitions content, string key)
        {
            return content.Skills.Find(skill => skill.Key == key);
        }

        /// <summary>A warrior sent alone to the arena; it stands at the entry.</summary>
        private Entity Solo(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            return hero;
        }

        /// <summary>A rat at <see cref="Far"/> that one shot kills.</summary>
        private Entity WeakRat(SimTestWorld sim)
        {
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            sim.EntityManager.SetHealth(rat, 5);
            return rat;
        }

        /// <summary>Orders the shot and runs the tick it leaves in.</summary>
        private void Fire(SimTestWorld sim, Entity shooter, Entity target)
        {
            sim.OrderSkill(shooter, Shoot, target);
            sim.Tick();
        }

        private T[] Events<T>(SimTestWorld sim) where T : unmanaged, IComponentData
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            using var events = query.ToComponentDataArray<T>(Allocator.Temp);
            return events.ToArray();
        }

        private int CountUnitsWithEffects(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ActiveEffect>());
            using var units = query.ToEntityArray(Allocator.Temp);
            return units.ToArray().Count(unit => sim.EntityManager.GetBuffer<ActiveEffect>(unit).Length > 0);
        }

        private void AssertInFlight(SimTestWorld sim)
        {
            Assert.That(sim.Projectiles().Length, Is.EqualTo(1), "precondition: the shot is in the air");
        }

        /// <summary>The shot whose target was lost is gone now, or flies on and is gone within 6 ticks; it hits nobody.</summary>
        private void AssertLost(SimTestWorld sim, bool isGone)
        {
            Assert.That(sim.Projectiles().Length, Is.EqualTo(isGone ? 0 : 1));
            AssertNoHits(sim, 6);
            Assert.That(sim.Projectiles(), Is.Empty);
        }

        private void AssertNoHits(SimTestWorld sim, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                Assert.That(sim.CountEntitiesWith<HitEvent>(), Is.Zero, $"tick {sim.CurrentTick}");
            }
        }

        private void AssertDiesWithoutReward(SimTestWorld sim, Entity rat, params Entity[] characters)
        {
            for (int i = 0; i < 6 && sim.EntityManager.Exists(rat); i++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.Exists(rat), Is.False, "the shot killed it");
            Assert.That(sim.Gold, Is.Zero);
            Assert.That(characters.Select(character => sim.EntityManager.GetComponentData<Character>(character).Xp), Has.All.Zero);
        }

        private int Hp(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthOf(unit);
        }

        private StatBlock Stats(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.StatsInPoints(unit);
        }
    }
}
