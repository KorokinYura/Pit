using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.AI
{
    /// <summary>
    /// A character that picks its target by itself leaves out an enemy its own shots in flight are sure to kill (SureKills). The
    /// warrior's basic attack is shoot here: 12 damage to a rat, ready again in the next tick, 1.2 tiles a tick. It stands at the
    /// arena's entry (1.5, 1.5); enemies don't decide.
    /// </summary>
    public sealed class SureKillTests
    {
        private const string Arena = "arena";
        private const string Shoot = ShootContent.Shoot;
        private const int LongEnough = 40;
        /// <summary>5.4 from the hero's edge, some 5 ticks of flight.</summary>
        private static readonly float2 Far = new float2(7.5f, 1.5f);
        /// <summary>A little farther than <see cref="Far"/>.</summary>
        private static readonly float2 Farther = new float2(7.5f, 3.5f);

        [Test]
        public void Spark_KillsTheOnlyRat_CastOnce_ManaSpentOnce()
        {
            using var sim = MageSim(ratHealth: 1);
            var mage = SendMage(sim, MageContent.Spark);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(6.9f, 1.5f));
            int mana = sim.EntityManager.GetComponentData<Mana>(mage).Current;

            var swings = sim.SkillsSwung(mage, LongEnough);

            Assert.That(swings, Is.EqualTo(new[] { new ContentId(MageContent.Spark) }));
            Assert.That(sim.EntityManager.Exists(rat), Is.False, "precondition: it died of it");
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            int cost = content.Value.Skills[content.Value.FindSkill(new ContentId(MageContent.Spark))].AtLevel(1).ManaCost;
            Assert.That(cost, Is.GreaterThan(0), "precondition");
            Assert.That(mana - sim.EntityManager.GetComponentData<Mana>(mage).Current, Is.EqualTo(cost));
        }

        [Test]
        public void Spark_TwoRats_SecondCastAtTheSecond()
        {
            using var sim = MageSim(ratHealth: 1);
            var mage = SendMage(sim, MageContent.Spark);
            var near = sim.SpawnEnemy("rat", Arena, new float2(6.8f, 1.5f));
            var far = sim.SpawnEnemy("rat", Arena, new float2(6.8f, 2f));

            Assert.That(TargetsOver(sim, LongEnough, mage)[0], Is.EqualTo(new[] { near, far }));
        }

        [Test]
        public void BasicShot_KillsTheOnlyRat_ShotOnce([Values] bool isManual)
        {
            using var sim = ShooterSim(ratHealth: 10);
            var hero = Solo(sim, "hero", isManual);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Assert.That(TargetsOver(sim, LongEnough, hero)[0], Is.EqualTo(new[] { rat }));
            Assert.That(sim.EntityManager.Exists(rat), Is.False, "precondition: it died of it");
        }

        /// <summary>Its shots in the air count together: 12 and 12 against 20.</summary>
        [Test]
        public void TwoShotsKillTogether_NoThird([Values] bool isManual)
        {
            using var sim = ShooterSim(ratHealth: 20);
            var hero = Solo(sim, "hero", isManual);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Assert.That(TargetsOver(sim, LongEnough, hero)[0], Is.EqualTo(new[] { rat, rat }));
        }

        [Test]
        public void TwoRats_NextShotAtTheOther([Values] bool isManual)
        {
            using var sim = ShooterSim(ratHealth: 10);
            var hero = Solo(sim, "hero", isManual);
            var near = sim.SpawnEnemy("rat", Arena, Far);
            var far = sim.SpawnEnemy("rat", Arena, Farther);

            Assert.That(TargetsOver(sim, 2, hero)[0], Is.EqualTo(new[] { near, far }), "in the very next tick");
        }

        /// <summary>A shot of 12 may do 10.8 with a spread of 10%: enough for 10 health, not for 11.</summary>
        [TestCase(10, 1)]
        [TestCase(11, 2)]
        public void Spread_LeastDamageCounts(int health, int shots)
        {
            using var sim = ShooterSim(health);
            var rules = sim.GetSingleton<CombatRules>();
            rules.DamageSpreadPercent = 10;
            sim.SetSingleton(rules);
            var hero = Solo(sim, "hero");
            sim.SpawnEnemy("rat", Arena, Far);

            Assert.That(TargetsOver(sim, 4, hero)[0], Has.Length.EqualTo(shots), "with nothing landed yet, and without a pause");
        }

        /// <summary>What the shot carries counts as at its hit, and a crit is never sure, not even one that always comes.</summary>
        [TestCase(100, 0, 0, true)]
        [TestCase(50, 0, 0, false)]
        [TestCase(100, -50, 0, false)]
        [TestCase(50, 0, StatRules.MaxCritChance, false)]
        public void ShotInFlight_CountsWithWhatItCarries(int sharePercent, int damageDealt, int critChance, bool isSure)
        {
            using var sim = ShooterSim(ratHealth: 10);
            var hero = Solo(sim, "hero");
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            var shot = ShotOf(sim, hero, rat, Shoot);
            shot.AttackShare = StatRules.WholeAttack * sharePercent / 100;
            shot.SourceStats.DamageDealt = damageDealt;
            shot.Crit = new int2(critChance, 300);
            LaunchFromAfar(sim, hero, shot);

            Assert.That(TargetsOver(sim, 1, hero)[0], isSure ? Is.Empty : Is.EqualTo(new[] { rat }));
        }

        /// <summary>The target's defense of now counts, not the one at the launch.</summary>
        [Test]
        public void TargetGainsDefense_ShotAgain()
        {
            using var sim = ShooterSim(ratHealth: 10);
            var hero = Solo(sim, "hero");
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            LaunchFromAfar(sim, hero, ShotOf(sim, hero, rat, Shoot));
            Assert.That(TargetsOver(sim, 5, hero)[0], Is.Empty, "precondition");

            sim.AddModifier(rat, StatType.Defense, 300);
            sim.Tick();

            Assert.That(TargetsOver(sim, 1, hero)[0], Is.EqualTo(new[] { rat }));
        }

        /// <summary>The rat got health, or the shot is gone and it lives: it is shot at in the next tick.</summary>
        [Test]
        public void NoLongerSure_ShotAtOnce([Values] bool isShotGone)
        {
            using var sim = ShooterSim(ratHealth: 100);
            var hero = Solo(sim, "hero");
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            sim.EntityManager.SetHealth(rat, 10);
            var shot = LaunchFromAfar(sim, hero, ShotOf(sim, hero, rat, Shoot));
            Assert.That(TargetsOver(sim, 5, hero)[0], Is.Empty, "precondition");

            if (isShotGone)
            {
                sim.EntityManager.DestroyEntity(shot);
            }
            else
            {
                sim.EntityManager.SetHealth(rat, 50);
            }

            Assert.That(TargetsOver(sim, 1, hero)[0], Is.EqualTo(new[] { rat }));
        }

        [Test]
        public void AnotherOnesShot_LeavesNobodyOut()
        {
            using var sim = ShooterSim(ratHealth: 10);
            var first = Solo(sim, "first");
            var second = Solo(sim, "second");
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            LaunchFromAfar(sim, first, ShotOf(sim, first, rat, Shoot));

            var targets = TargetsOver(sim, 1, first, second);

            Assert.That(targets[0], Is.Empty);
            Assert.That(targets[1], Is.EqualTo(new[] { rat }));
        }

        /// <summary>A burst's own target is hit for sure, whoever stands beside it is not.</summary>
        [Test]
        public void Burst_OnlyItsTargetCounts()
        {
            using var sim = ShooterSim(ratHealth: 10);
            var hero = Solo(sim, "hero");
            var target = sim.SpawnEnemy("rat", Arena, Far);
            var beside = sim.SpawnEnemy("rat", Arena, Farther);
            var shot = ShotOf(sim, hero, target, Shoot);
            shot.AreaRadius = 5f;
            LaunchFromAfar(sim, hero, shot);

            Assert.That(TargetsOver(sim, 1, hero)[0], Is.EqualTo(new[] { beside }));
        }

        /// <summary>The leader is ordered to shoot the near rat and goes on; the member that shares its target takes the other one.</summary>
        [Test]
        public void Focus_MemberLeavesTheLeadersTarget_OrderGoesOn()
        {
            using var sim = ShooterSim(ratHealth: 10);
            var (leader, member) = Pair(sim, GroupTargetMode.Focus);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(leader).Group);
            sim.SetControlMode(leader, ControlMode.Manual);
            var near = sim.SpawnEnemy("rat", Arena, Far);
            var far = sim.SpawnEnemy("rat", Arena, Farther);
            foreach (var shooter in new[] { leader, member })
            {
                LaunchFromAfar(sim, shooter, ShotOf(sim, shooter, near, Shoot));
            }

            sim.Queue(new ManualAttackRequest { Character = leader, Target = near });
            var targets = TargetsOver(sim, 1, leader, member);

            Assert.That(targets[0], Is.EqualTo(new[] { near }), "named by hand");
            Assert.That(targets[1], Is.EqualTo(new[] { far }));
        }

        [Test]
        public void Spread_EachLeavesItsOwn()
        {
            using var sim = ShooterSim(ratHealth: 10);
            var (leader, member) = Pair(sim, GroupTargetMode.Spread);
            var near = sim.SpawnEnemy("rat", Arena, Far);
            var far = sim.SpawnEnemy("rat", Arena, Farther);

            var targets = TargetsOver(sim, 2, leader, member);

            Assert.That(targets[0], Is.EqualTo(new[] { near, far }));
            Assert.That(targets[1], Is.EqualTo(new[] { far, near }));
        }

        /// <summary>It remembers a rat it neither sees nor covers, and goes after it unless its shot will kill it.</summary>
        [Test]
        public void RememberedRat_NotFollowed([Values] bool hasShot)
        {
            using var sim = ShooterSim(ratHealth: 10, range: 3f);
            var hero = Solo(sim, "hero");
            sim.SetSearchRadius(hero, 3f);
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            if (hasShot)
            {
                LaunchFromAfar(sim, hero, ShotOf(sim, hero, rat, Shoot));
            }

            sim.EntityManager.SetComponentData(hero, new ChasedTarget { Unit = rat, WalkLeft = 50f, RememberedTick = sim.CurrentTick });
            sim.Tick();

            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.EqualTo(!hasShot));
        }

        /// <summary>A skill that strikes all around isn't used for such a rat alone, and turns to another one.</summary>
        [Test]
        public void Ring_NotForTheSureKill([Values] bool isAnotherNear)
        {
            using var sim = MageSim(ratHealth: 1);
            var mage = SendMage(sim, MageContent.RingOfFrost);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));
            sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = mage });
            LaunchFromAfar(sim, mage, ShotOf(sim, mage, rat, MageContent.Spark));
            var expected = new List<Entity>();
            if (isAnotherNear)
            {
                var other = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 3f));
                sim.EntityManager.SetComponentData(other, new EnemyTarget { Value = mage });
                expected.Add(other);
            }

            Assert.That(TargetsOver(sim, 5, mage)[0], Is.EqualTo(expected));
        }

        /// <summary>The shipped mage's world; a rat of 1 health dies of any hit.</summary>
        private SimTestWorld MageSim(int ratHealth)
        {
            return new SimTestWorld(new ShippedContent().CreateOnTestMaps(ratHealth), enemyDecisions: false);
        }

        /// <summary>A mage alone in the arena with this skill, known and looped, as the only one on its bar.</summary>
        private Entity SendMage(SimTestWorld sim, string skill)
        {
            var mage = sim.HireAfterStarter("mage", MageContent.Mage);
            sim.SetKnownLevel(mage, skill, 1);
            sim.PutOnBar(mage, 0, skill, isLooped: true);
            sim.PutOnBar(mage, 1);
            sim.SendGroup(sim.CreateGroup(mage), Arena);
            return mage;
        }

        private SimTestWorld ShooterSim(int ratHealth, float range = 7f)
        {
            var content = new ShootContent().Add(new TestContent().Create(), range, cooldownTicks: 1);
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = ratHealth;
            var warrior = content.Classes.Find(characterClass => characterClass.Key == "warrior");
            warrior.BasicAttackSkill = Shoot;
            warrior.Skills = new List<string> { Shoot };
            return new SimTestWorld(content, enemyDecisions: false);
        }

        /// <summary>A shooter alone in its group at the entry, on autobattle or under manual control without an order.</summary>
        private Entity Solo(SimTestWorld sim, string name, bool isManual = false)
        {
            var hero = sim.Hire(name, "warrior");
            sim.SetSearchRadius(hero, 20f);
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            if (isManual)
            {
                var rules = sim.GetSingleton<DecisionRules>();
                rules.AutoAttackRadius = 7f;
                sim.SetSingleton(rules);
                sim.SetAutoAttack(hero, true);
                sim.SetControlMode(hero, ControlMode.Manual);
            }

            return hero;
        }

        private (Entity Leader, Entity Member) Pair(SimTestWorld sim, GroupTargetMode mode)
        {
            var leader = sim.Hire("leader", "warrior");
            var member = sim.Hire("member", "warrior");
            var group = sim.CreateGroup(leader, member);
            sim.SendGroup(group, Arena);
            sim.SetGroupTargetMode(group, mode);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(1.5f, 0.7f));
            return (leader, member);
        }

        /// <summary>A shot as the character would send it now.</summary>
        private Projectile ShotOf(SimTestWorld sim, Entity source, Entity target, string skill)
        {
            return new Projectile
            {
                Target = target,
                TargetId = sim.EntityManager.GetComponentData<PersistentId>(target).Value,
                TargetPlace = sim.EntityManager.GetComponentData<LocalTransform>(target).Position.xy,
                Source = source,
                SourceTeam = sim.EntityManager.GetComponentData<Team>(source).Value,
                SourceId = sim.EntityManager.GetComponentData<PersistentId>(source).Value,
                SkillId = new ContentId(skill),
                Level = 1,
                SourceStats = sim.EntityManager.GetComponentData<FinalStats>(source).Value,
                Crit = new int2(0, 100),
                AttackShare = StatRules.WholeAttack,
                LaunchTick = sim.CurrentTick,
            };
        }

        /// <summary>Puts the shot so far away that it doesn't land during a test.</summary>
        private Entity LaunchFromAfar(SimTestWorld sim, Entity source, in Projectile shot)
        {
            var from = new float3(shot.TargetPlace + new float2(0f, 200f), 0f);
            return new HandMadeShots(sim.EntityManager).Launch(shot, from, sim.EntityManager.GetSharedComponent<LocationId>(source));
        }

        /// <summary>For each of the units, the targets of the swings it starts over so many ticks, in their order.</summary>
        private Entity[][] TargetsOver(SimTestWorld sim, int ticks, params Entity[] units)
        {
            var targets = units.Select(_ => new List<Entity>()).ToArray();
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                for (int unit = 0; unit < units.Length; unit++)
                {
                    var swing = sim.EntityManager.GetComponentData<Swing>(units[unit]);
                    if (swing.StartTick == sim.CurrentTick)
                    {
                        targets[unit].Add(swing.Target);
                    }
                }
            }

            return targets.Select(list => list.ToArray()).ToArray();
        }
    }
}
