using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// The basic attack the main hand decides (Plan 06 M5): a bow's shot in place of the class's slash, for any class, and
    /// one cooldown shared by both. Numbers of <see cref="BowContent"/>: a warrior has 12 Attack, 15 with short_bow, so an
    /// arrow deals 37; slash cools down 10 ticks, the shot 30. A lone hero stands at the arena's entry (1.5, 1.5).
    /// </summary>
    public sealed class WeaponAttackTests
    {
        private const string Arena = "arena";
        private const string Slash = "slash";
        private const string Sword = "rusty_sword";
        private const int MainHand = 0;
        private const int OffHand = 1;
        private const int ShotCooldown = 30;
        private const int ShotImpact = 4;
        private const int RatHealth = 100_000;
        /// <summary>The warrior's and the rat's.</summary>
        private const float BodyRadius = 0.3f;
        /// <summary>One tile from the entry, center to center: in reach of slash and of the shot.</summary>
        private static readonly float2 Near = new float2(2.5f, 1.5f);
        /// <summary>5 tiles from the entry, center to center: only the shot reaches it.</summary>
        private static readonly float2 Far = new float2(6.5f, 1.5f);

        [Test]
        public void Bow_AnyClass_Shoots([Values("warrior", "cleric")] string classKey, [Values(BowContent.ShortBow, BowContent.RuneBow)] string bow)
        {
            using var sim = NewAutobattle(Content());
            var hero = Solo(sim, bow, classKey);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Assert.That(AttackOf(sim, hero, classKey), Is.EqualTo(new ContentId(BowContent.Shot)));
            sim.Tick(3);

            var swing = sim.EntityManager.GetComponentData<Swing>(hero);
            Assert.That((swing.SkillId, swing.Target), Is.EqualTo((new ContentId(BowContent.Shot), rat)));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False, "it shoots from where it stands");
        }

        /// <summary>A spear's blow is its own, whoever holds it, and reaches farther than the class's slash: 0.9 tiles, edge to edge, and no more (a hair nearer: of the exact distance the rounding decides).</summary>
        [TestCase("warrior", TestContent.Spear, 0.899f, SkillUseResult.Used)]
        [TestCase("warrior", TestContent.Spear, 1f, SkillUseResult.OutOfRange)]
        [TestCase("cleric", TestContent.Spear, 0.899f, SkillUseResult.Used)]
        [TestCase("cleric", TestContent.Spear, 1f, SkillUseResult.OutOfRange)]
        [TestCase("warrior", Sword, 0.899f, SkillUseResult.OutOfRange)]
        public void Spear_AnyClass_JabsFromNineTenths(string classKey, string held, float gap, SkillUseResult expected)
        {
            var content = new TestContent().CreateWithGuardian();
            content.Classes.Find(c => c.Key == "cleric").IsStarter = true;
            using var sim = NewSim(content);
            var hero = Solo(sim, held, classKey);
            string attack = held == TestContent.Spear ? TestContent.SpearJab : Slash;
            Assert.That(AttackOf(sim, hero, classKey), Is.EqualTo(new ContentId(attack)));
            var rat = sim.SpawnEnemy("rat", Arena, sim.LocalPosition(hero) + new float2(gap + (2f * BodyRadius), 0f));
            int health = sim.EntityManager.HealthOf(rat);

            Assert.That(Use(sim, hero, attack, rat), Is.EqualTo(expected));
            sim.Tick(5);

            Assert.That(sim.EntityManager.HealthOf(rat), expected == SkillUseResult.Used ? Is.LessThan(health) : Is.EqualTo(health));
        }

        [Test]
        public void NoBow_ClassAttack([Values(null, Sword, "no_such_item")] string? held)
        {
            using var sim = NewAutobattle(Content());
            var hero = Solo(sim, held);
            sim.SpawnEnemy("rat", Arena, Near);

            Assert.That(AttackOf(sim, hero, "warrior"), Is.EqualTo(new ContentId(Slash)));
            sim.Tick(3);

            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).SkillId, Is.EqualTo(new ContentId(Slash)));
        }

        /// <summary>By orders too: the attack order's target and, idle, the nearest enemy in the shot's reach.</summary>
        [Test]
        public void Bow_ManualControl_Shoots([Values] bool isAttackOrdered)
        {
            using var sim = NewAutobattle(Content());
            var hero = Solo(sim, BowContent.ShortBow);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.SetAutoAttack(hero, !isAttackOrdered);
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            if (isAttackOrdered)
            {
                sim.OrderManualAttack(hero, rat);
            }

            sim.Tick(4);

            var swing = sim.EntityManager.GetComponentData<Swing>(hero);
            Assert.That((swing.SkillId, swing.Target), Is.EqualTo((new ContentId(BowContent.Shot), rat)));
        }

        /// <summary>The shot crits as a basic attack in the hands of a class whose own basic attack is another skill.</summary>
        [Test]
        public void Shot_UsesBasicCrit()
        {
            var content = Content();
            var warrior = content.Classes.Find(c => c.Key == "warrior");
            warrior.BaseStats.BasicCritChance = 1000;
            warrior.BaseStats.BasicCritPower = 200;
            using var sim = NewSim(content);
            var hero = Solo(sim, BowContent.ShortBow);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Use(sim, hero, BowContent.Shot, rat);
            sim.Tick(15);

            Assert.That(DamageTo(sim, rat), Is.EqualTo(75), "15 by 250%, doubled");
        }

        [Test]
        public void AttackSpeed_ShortensShot()
        {
            var content = Content();
            content.Classes.Find(c => c.Key == "warrior").BaseStats.AttackSpeed = 200;
            using var sim = NewSim(content);
            var hero = Solo(sim, BowContent.ShortBow);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Use(sim, hero, BowContent.Shot, rat);

            var swing = sim.EntityManager.GetComponentData<Swing>(hero);
            Assert.That(swing.ImpactTick - swing.StartTick, Is.EqualTo(ShotImpact / 2));
            Assert.That(ReadyTick(sim, hero, BowContent.Shot) - swing.StartTick, Is.EqualTo(ShotCooldown / 2));
        }

        /// <summary>A magic bow's shot counts its attack only: 12 + 4 by 250%, whatever its magic attack and the target's magic defense.</summary>
        [Test]
        public void MagicBow_BasicShotPhysical()
        {
            var content = Content();
            var rats = content.Enemies.Find(enemy => enemy.Key == "rat");
            rats.Stats.MagicDefense = 1000;
            rats.Stats.Defense = 200;
            using var sim = NewSim(content);
            var hero = Solo(sim, BowContent.RuneBow);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            Use(sim, hero, BowContent.Shot, rat);
            sim.Tick(15);

            Assert.That(sim.EntityManager.StatsInPoints(hero).MagicAttack, Is.EqualTo(8), "precondition");
            Assert.That(DamageTo(sim, rat), Is.EqualTo(40 / 2));
        }

        /// <summary>All basic attacks of a unit share one cooldown, so taking another weapon gives no extra blow; its other skills don't.</summary>
        [Test]
        public void SwapWeapon_CooldownKept([Values] bool isBowFirst)
        {
            using var sim = NewSim(Content());
            var (first, firstAttack, cooldown) = isBowFirst ? (BowContent.ShortBow, BowContent.Shot, ShotCooldown) : (Sword, Slash, 10);
            var (second, secondAttack) = isBowFirst ? (Sword, Slash) : (BowContent.ShortBow, BowContent.Shot);
            var hero = Solo(sim, first);
            var rat = sim.SpawnEnemy("rat", Arena, Near);
            Assert.That(Use(sim, hero, firstAttack, rat), Is.EqualTo(SkillUseResult.Used), "precondition");
            uint ready = sim.CurrentTick + (uint)cooldown;
            sim.Tick(ShotImpact + 1);

            sim.Equip(hero, second, MainHand);
            Assert.That(Use(sim, hero, secondAttack, rat), Is.EqualTo(SkillUseResult.OnCooldown));
            Assert.That(Use(sim, hero, "battle_cry", hero), Is.EqualTo(SkillUseResult.Used), "a skill has a cooldown of its own");
            sim.Tick((int)(ready - sim.CurrentTick) - 2);

            Assert.That(Use(sim, hero, secondAttack, rat), Is.EqualTo(SkillUseResult.OnCooldown), "a tick too early");
            Assert.That(Use(sim, hero, secondAttack, rat), Is.EqualTo(SkillUseResult.Used), "when the first one's cooldown ends");
        }

        /// <summary>Autobattle knows the shared cooldown too: with the weapon swapped every tick it starts no attack early and tries none.</summary>
        [Test]
        public void SwapWeapon_EveryTick_NoExtraBlow()
        {
            using var sim = NewAutobattle(Content());
            var hero = Solo(sim, BowContent.ShortBow);
            sim.SpawnEnemy("rat", Arena, Near);
            uint ready = 0;
            var used = new List<string>();
            for (int i = 0; i < 100; i++)
            {
                sim.Equip(hero, i % 2 == 0 ? Sword : BowContent.ShortBow, MainHand);
                sim.Tick();
                foreach (string key in new[] { Slash, BowContent.Shot })
                {
                    if (ReadyTick(sim, hero, key) > ready)
                    {
                        Assert.That(sim.CurrentTick, Is.GreaterThanOrEqualTo(ready), $"{key} early in tick {i}");
                        ready = ReadyTick(sim, hero, key);
                        used.Add(key);
                    }
                }

                Assert.That(Result(sim, hero), Is.Not.EqualTo(SkillUseResult.OnCooldown), $"tick {i}");
            }

            Assert.That(used.Count, Is.GreaterThan(2), "it keeps attacking");
        }

        /// <summary>The swing keeps the attack it began with; the stats are those of the release, without the bow's 3.</summary>
        [Test]
        public void BowTakenOffMidSwing_ShotStillLeaves()
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, BowContent.ShortBow);
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            Use(sim, hero, BowContent.Shot, rat);

            sim.MoveItem(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), -1);
            Assert.That(sim.EntityManager.GetBuffer<EquipmentSlot>(hero)[MainHand].IsEmpty, Is.True, "precondition");
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "precondition");
            sim.Tick(15);

            Assert.That(DamageTo(sim, rat), Is.EqualTo(30), "12 by 250%");
        }

        [Test]
        public void BowTakenMidSwing_BlowStillLands()
        {
            var content = Content();
            content.Skills.Find(skill => skill.Key == Slash).ImpactTicks = 5;
            using var sim = NewSim(content);
            var hero = Solo(sim, Sword);
            var rat = sim.SpawnEnemy("rat", Arena, Near);
            Use(sim, hero, Slash, rat);

            sim.Equip(hero, BowContent.ShortBow, MainHand);
            sim.Tick(5);

            Assert.That(sim.CountEntitiesWith<Projectile>(), Is.Zero);
            Assert.That(DamageTo(sim, rat), Is.EqualTo(15), "a slash of 100% with the bow's 3");
        }

        [Test]
        public void SwapWeapon_ArrowKeepsItsDamage()
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, BowContent.ShortBow);
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            Use(sim, hero, BowContent.Shot, rat);
            sim.Tick(ShotImpact);
            Assert.That(sim.CountEntitiesWith<Projectile>(), Is.EqualTo(1), "precondition: it flies");

            sim.Equip(hero, "great_axe", MainHand);
            sim.Tick(10);

            Assert.That(PointReads.Hundredths(RatHealth) - sim.EntityManager.HealthInHundredths(rat), Is.EqualTo(3750), "15 by 250%, as it left the bow");
        }

        /// <summary>From 7 tiles it walks into the shot's 6 (edge to edge) and no nearer, and shoots every 3 seconds from there.</summary>
        [Test]
        public void Autobattle_WithBow_StaysAtRange()
        {
            using var sim = NewAutobattle(Content());
            var hero = Solo(sim, BowContent.ShortBow);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.6f, 1.5f));
            var starts = new HashSet<uint>();
            for (int i = 0; i < 4 * ShotCooldown; i++)
            {
                sim.Tick();
                float gap = math.distance(sim.LocalPosition(hero), sim.LocalPosition(rat)) - 0.6f;
                Assert.That(gap, Is.GreaterThan(5.3f), $"tick {i}");
                if (sim.EntityManager.IsComponentEnabled<Swing>(hero))
                {
                    starts.Add(sim.EntityManager.GetComponentData<Swing>(hero).StartTick);
                }
            }

            Assert.That(starts.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(starts.OrderBy(tick => tick).Zip(starts.OrderBy(tick => tick).Skip(1), (a, b) => b - a), Is.All.EqualTo((uint)ShotCooldown));
            Assert.That(DamageTo(sim, rat), Is.GreaterThanOrEqualTo(3 * 37));
        }

        /// <summary>The looped Whirlwind, which needs a sword or an axe, waits for one; with the bow the warrior shoots on.</summary>
        [Test]
        public void WarriorWithBow_WhirlwindSkipped()
        {
            var content = Content();
            new TestContent().BindWhirlwind(content);
            using var sim = NewAutobattle(content);
            var hero = Solo(sim, BowContent.ShortBow);
            sim.SetKnownLevel(hero, "whirlwind", 1);
            sim.PutOnBar(hero, 0, "whirlwind", isLooped: true);
            sim.SpawnEnemy("rat", Arena, Near);

            var withBow = sim.SkillsSwung(hero, 2 * ShotCooldown);
            sim.Equip(hero, Sword, MainHand);
            var withSword = sim.SkillsSwung(hero, ShotCooldown);

            Assert.That(withBow.Distinct(), Is.EquivalentTo(new[] { new ContentId(BowContent.Shot) }));
            Assert.That(withSword, Does.Contain(new ContentId("whirlwind")));
        }

        /// <summary>A bow takes both hands by the rules of any two-handed weapon.</summary>
        [Test]
        public void Bow_AndShield_NeverTogether()
        {
            using var sim = NewSim(Content());
            var hero = sim.Hire("hero", "warrior");
            sim.Equip(hero, Sword, MainHand);
            sim.Equip(hero, "wooden_shield", OffHand);
            sim.Put(sim.InventoryOf(hero), 0, BowContent.ShortBow, 1);
            sim.Give(hero, "leather_cap", 19);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), MainHand);
            Assert.That(Hands(sim, hero), Is.EqualTo((new ContentId(Sword), new ContentId("wooden_shield"))), "no room for the shield: refused");

            sim.CreateItemContainers().Set(sim.InventoryOf(hero), 1, default);
            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), MainHand);
            Assert.That(Hands(sim, hero), Is.EqualTo((new ContentId(BowContent.ShortBow), default(ContentId))), "the shield went to the inventory");

            sim.MoveItem(sim.InventoryOf(hero), 1, sim.EquipmentOf(hero), OffHand);
            Assert.That(Hands(sim, hero), Is.EqualTo((default(ContentId), new ContentId("wooden_shield"))), "the shield puts the bow away");
        }

        /// <summary>The bow content with rats no test kills and a cleric that can be hired.</summary>
        private ContentDefinitions Content()
        {
            var content = new BowContent().Create();
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = RatHealth;
            content.Classes.Find(c => c.Key == "cleric").IsStarter = true;
            return content;
        }

        /// <summary>A world in which nobody decides: the test orders each use.</summary>
        private SimTestWorld NewSim(ContentDefinitions content)
        {
            return new SimTestWorld(content, decisions: false);
        }

        /// <summary>A world in which only the characters decide.</summary>
        private SimTestWorld NewAutobattle(ContentDefinitions content)
        {
            return new SimTestWorld(content, enemyDecisions: false);
        }

        /// <summary>A character sent alone to the arena with this in its main hand (null: nothing).</summary>
        private Entity Solo(SimTestWorld sim, string? held, string classKey = "warrior")
        {
            var hero = sim.Hire("hero", classKey);
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            if (held != null)
            {
                sim.Equip(hero, held, MainHand);
                sim.Tick();
            }

            return hero;
        }

        private ContentId AttackOf(SimTestWorld sim, Entity hero, string classKey)
        {
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            return default(WeaponAttack).Of(new ContentId(classKey), sim.EntityManager.GetBuffer<EquipmentSlot>(hero, true), ref content);
        }

        /// <summary>Orders the skill and runs the tick that takes the order.</summary>
        private SkillUseResult Use(SimTestWorld sim, Entity user, string skillKey, Entity target)
        {
            sim.OrderSkill(user, skillKey, target);
            sim.Tick();
            return Result(sim, user);
        }

        private SkillUseResult Result(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<LastSkillResult>(unit).Value;
        }

        private uint ReadyTick(SimTestWorld sim, Entity unit, string skillKey)
        {
            return new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(unit)).GetReadyTick(new ContentId(skillKey));
        }

        private int DamageTo(SimTestWorld sim, Entity rat)
        {
            return RatHealth - sim.EntityManager.HealthOf(rat);
        }

        private (ContentId Main, ContentId Off) Hands(SimTestWorld sim, Entity hero)
        {
            return (sim.SeenItem(sim.EquipmentOf(hero), MainHand), sim.SeenItem(sim.EquipmentOf(hero), OffHand));
        }
    }
}
