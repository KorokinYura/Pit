using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Save;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Items
{
    /// <summary>
    /// What a character's hands hold gives its base attacks and speed, and base stats come from every permanent source and
    /// from effects. The test warrior has 12 attack with bare hands.
    /// </summary>
    public sealed class HeldWeaponsTests
    {
        /// <summary>The first roll fails (EnhancementTests).</summary>
        private const uint FailingSeed = 0x9E3779B9;
        private const int MainHand = 0;
        private const int OffHand = 1;
        private const int Ring = 6;
        private const string Ointment = "ointment_fx";

        [Test]
        public void Sword_ItsAttackNotTheBareHands()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Assert.That(Final(sim, hero).Attack, Is.EqualTo(1200), "precondition: bare hands");

            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Tick();

            var held = Held(sim, hero);
            Assert.That((held.MainHand.Attack, held.MainHand.MagicAttack, held.MainHand.AttackSpeed), Is.EqualTo((15, 1, 100)));
            Assert.That(held.OffHand.IsWeapon, Is.False);
            Assert.That((Final(sim, hero).Attack, Final(sim, hero).MagicAttack), Is.EqualTo((1500, 100)));
            foreach (var modifier in sim.EntityManager.GetBuffer<StatModifier>(hero, true))
            {
                Assert.That(modifier.Stat, Is.Not.EqualTo(StatType.Attack).And.Not.EqualTo(StatType.MagicAttack), "the weapon's own numbers are no modifiers");
            }
        }

        [Test]
        public void SwordTakenOff_BareHandsAgain()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Tick();

            sim.MoveItem(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);

            Assert.That((Held(sim, hero).MainHand.IsWeapon, Final(sim, hero).Attack, Final(sim, hero).AttackSpeed), Is.EqualTo((false, 1200, 100)));
        }

        [Test]
        public void ShieldAlone_CountsAsBareHands()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            sim.Equip(hero, "wooden_shield", OffHand);
            sim.Tick();

            Assert.That((Held(sim, hero).OffHand.IsWeapon, Final(sim, hero).Attack, Final(sim, hero).Defense, Final(sim, hero).BlockDefense), Is.EqualTo((false, 1200, 30000, 200)));
        }

        [Test]
        public void SwordAndShield_TheSword()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Equip(hero, "wooden_shield", OffHand);
            sim.Tick();

            Assert.That((Final(sim, hero).Attack, Final(sim, hero).Defense, Final(sim, hero).BlockDefense), Is.EqualTo((1500, 30000, 200)));
        }

        /// <summary>The level raises the weapon's own attack, so the base stats and the percents raise it with the rest.</summary>
        [Test]
        public void EnhancedSword_ItsLevelsAreInItsAttack()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var instance = new SaveStates().CreateInstance(sim, "iron_sword", 2);
            sim.Put(sim.EquipmentOf(hero), MainHand, "iron_sword", 1, instance: instance);
            sim.EntityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);

            sim.Tick();

            Assert.That((Held(sim, hero).MainHand.Attack, Final(sim, hero).Attack), Is.EqualTo((20, 2000)));
        }

        [Test]
        public void TwoSwords_BothHeld_TheirPairCounts()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Equip(hero, "iron_sword", OffHand);
            sim.Tick();

            Assert.That((Held(sim, hero).MainHand.Attack, Held(sim, hero).OffHand.Attack, Final(sim, hero).Attack), Is.EqualTo((15, 18, 2625)), "(18 + 20% of 15) × 125%");
        }

        /// <summary>Only a flat attack is the weapon's own: its percents raise everything its holder has, as another item's.</summary>
        [Test]
        public void WeaponsPercentAndOtherStats_StayModifiers()
        {
            var content = new TestContent().Create();
            content.Items.Find(item => item.Key == "rusty_sword").Modifiers.AddRange(new[]
            {
                new StatModifier { Stat = StatType.Attack, Percent = 10 },
                new StatModifier { Stat = StatType.MaxHp, Flat = 5 },
            });
            using var sim = new SimTestWorld(content);
            var hero = sim.Hire("a", "warrior");

            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Tick();

            Assert.That((Held(sim, hero).MainHand.Attack, Final(sim, hero).Attack, Final(sim, hero).MaxHp), Is.EqualTo((15, 1650, 10500)));
        }

        /// <summary>
        /// An axe of 80% speed swapped for a sword, taken off, and destroyed by a failed scroll in the middle of its blow: the
        /// blow keeps the tick fixed at its start and takes the attack held when it lands, once; the next one has the new speed.
        /// </summary>
        [TestCase("rusty_sword", 1500)]
        [TestCase("nothing", 1200)]
        [TestCase("broken", 1200)]
        public void WeaponChangedMidSwing_BlowLandsOnceWithWhatIsHeld(string change, int damage)
        {
            const int impactTicks = 8;
            const int cooldownTicks = 40;
            var content = new TestContent().Create();
            var slash = content.Skills.Find(skill => skill.Key == "slash");
            (slash.ImpactTicks, slash.CooldownTicks) = (impactTicks, cooldownTicks);
            content.Items.Find(item => item.Key == "great_axe").AttackSpeed = 80;
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = 1000;
            using var sim = new SimTestWorld(content, FailingSeed, decisions: false, enemyDecisions: false);
            var chances = new EnhancementRules();
            chances.SuccessChancePermille.Add(1);
            sim.SetSingleton(chances);
            var hero = sim.HireInArena();
            sim.Equip(hero, "great_axe", MainHand);
            sim.Give(hero, "weapon_scroll", 1);
            sim.Tick();
            var rat = sim.SpawnEnemy("rat", "arena", sim.LocalPosition(hero) + new float2(0.8f, 0f));
            sim.Tick();
            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "precondition: in the middle of the blow");
            var swing = sim.EntityManager.GetComponentData<Swing>(hero);
            Assert.That(swing.ImpactTick - swing.StartTick, Is.EqualTo(impactTicks * 100 / 80), "precondition: the axe's speed");
            Assert.That(ReadyTick(sim, hero) - swing.StartTick, Is.EqualTo(cooldownTicks * 100 / 80), "precondition");

            switch (change)
            {
                case "nothing":
                    sim.MoveItem(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 5);
                    break;
                case "broken":
                    sim.Enhance(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);
                    break;
                default:
                    sim.Equip(hero, change, MainHand);
                    break;
            }

            sim.Tick();
            Assert.That(Final(sim, hero).Attack, Is.EqualTo(damage), "precondition: the axe is gone");
            Assert.That(sim.CurrentTick, Is.LessThan(swing.ImpactTick), "precondition: before the blow");
            int full = sim.EntityManager.HealthInHundredths(rat);
            var landed = new List<uint>();
            int health = full;
            while (sim.CurrentTick < swing.StartTick + (cooldownTicks * 100 / 80) - 1)
            {
                sim.Tick();
                int now = sim.EntityManager.HealthInHundredths(rat);
                if (now != health)
                {
                    landed.Add(sim.CurrentTick);
                    health = now;
                }
            }

            Assert.That(landed, Is.EqualTo(new[] { swing.ImpactTick }));
            Assert.That(full - health, Is.EqualTo(damage));

            sim.Tick(2);
            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            var next = sim.EntityManager.GetComponentData<Swing>(hero);
            Assert.That(next.StartTick, Is.GreaterThan(swing.ImpactTick), "precondition: a new blow");
            Assert.That(next.ImpactTick - next.StartTick, Is.EqualTo(impactTicks), "the new speed");
            Assert.That(ReadyTick(sim, hero) - next.StartTick, Is.EqualTo(cooldownTicks), "the new speed");
        }

        [Test]
        public void BaseStatOfAnItem_CountsAndGoesWithIt()
        {
            var content = new TestContent().Create();
            content.Items.Find(item => item.Key == "copper_ring").Modifiers.Add(new StatModifier { Stat = StatType.Vitality, Flat = 10 });
            using var sim = new SimTestWorld(content);
            var hero = sim.Hire("a", "warrior");

            sim.Equip(hero, "copper_ring", Ring);
            sim.Tick();
            Assert.That(Final(sim, hero).MaxHp, Is.EqualTo(13000), "10 points of Vitality, 3% each");

            sim.MoveItem(sim.EquipmentOf(hero), Ring, sim.InventoryOf(hero), 0);
            Assert.That(Final(sim, hero).MaxHp, Is.EqualTo(10000));
        }

        [Test]
        public void BaseStatOfASet_CountsAndGoesWithIt()
        {
            var content = new ClothSetContent().Create();
            content.Sets.Find(set => set.Key == ClothSetContent.Set).Steps[0].Modifiers.Add(new StatModifier { Stat = StatType.Vitality, Flat = 10 });
            using var sim = new SimTestWorld(content);
            var hero = sim.Hire("a", "warrior");
            var layout = default(EquipmentLayout);

            sim.Equip(hero, "cloth_gloves", layout.SlotOf(EquipmentSlotKind.Gloves));
            sim.Equip(hero, "cloth_boots", layout.SlotOf(EquipmentSlotKind.Boots));
            sim.Tick();
            Assert.That(Final(sim, hero).MaxHp, Is.EqualTo(13000));

            sim.MoveItem(sim.EquipmentOf(hero), layout.SlotOf(EquipmentSlotKind.Boots), sim.InventoryOf(hero), 0);
            Assert.That(Final(sim, hero).MaxHp, Is.EqualTo(10000));
        }

        [Test]
        public void BaseStatOfAPassive_CountsAndGoesWithIt()
        {
            var content = new TestContent().Create();
            content.Skills.Find(skill => skill.Key == "toughness").PassiveModifiers = new List<StatModifier> { new StatModifier { Stat = StatType.Vitality, Percent = 50 } };
            using var sim = new SimTestWorld(content);
            var hero = sim.Hire("a", "warrior");

            sim.EntityManager.GetBuffer<KnownSkill>(hero).Add(new KnownSkill { SkillId = new ContentId("toughness"), Level = 1 });
            sim.EntityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            sim.Tick();
            Assert.That(Final(sim, hero).MaxHp, Is.EqualTo(14500), "15 points of Vitality");

            var known = sim.EntityManager.GetBuffer<KnownSkill>(hero);
            known.RemoveAt(known.Length - 1);
            sim.EntityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            sim.Tick();
            Assert.That(Final(sim, hero).MaxHp, Is.EqualTo(10000));
        }

        [Test]
        public void BaseStatOfAnEffect_CountsAndEndsWithIt()
        {
            var content = new TestContent().Create();
            content.Effects.Add(new EffectDefinition { Key = Ointment, DurationTicks = 5, Modifiers = { new StatModifier { Stat = StatType.Strength, Flat = 10 } } });
            using var sim = new SimTestWorld(content);
            sim.DisableDecisions();
            var hero = sim.HireInArena();

            sim.LandEffect(hero, Ointment);
            Assert.That(Final(sim, hero).Attack, Is.EqualTo(1560), "12 and 10 points of Strength, 3% each");

            sim.Tick(10);
            Assert.That(Final(sim, hero).Attack, Is.EqualTo(1200));
        }

        /// <summary>The fallen lose their effects and nothing else: the level, the weapon and the base stats still count.</summary>
        [Test]
        public void Fallen_KeepsWeaponAndBaseStats()
        {
            var content = new TestContent().Create();
            content.Classes.Find(definition => definition.Key == "warrior").CharacterStats.Strength = 40;
            using var sim = new SimTestWorld(content);
            sim.DisableDecisions();
            var hero = sim.HireInArena();
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.SetLevel(hero, 11);
            sim.Tick();
            var alive = Final(sim, hero);
            Assert.That(alive.Attack, Is.EqualTo(2145), "precondition: 15 × 1.1 × 1.3");
            sim.LandEffect(hero, "battle_cry_fx");

            sim.RequestDamage(hero, 100000);
            sim.Tick(2);

            Assert.That(sim.EntityManager.HasComponent<Fallen>(hero), Is.True, "precondition: it fell");
            Assert.That(Final(sim, hero), Is.EqualTo(alive));
        }

        private uint ReadyTick(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetBuffer<SkillCooldown>(character, true).AsNativeArray().ToArray().Single(cooldown => cooldown.SkillId == new ContentId("slash")).ReadyTick;
        }

        private StatBlock Final(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<FinalStats>(character).Value;
        }

        private HeldWeapons Held(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<HeldWeapons>(character);
        }
    }
}
