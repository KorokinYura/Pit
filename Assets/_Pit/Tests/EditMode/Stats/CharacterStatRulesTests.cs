using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Stats
{
    /// <summary>The one formula of a character's stats: level, base stats, hands and percents, rounded down once at the end.</summary>
    public sealed class CharacterStatRulesTests
    {
        private static readonly HeldWeapons BareHands = default;

        /// <summary>TestConfig's percents: 3 a point for both attacks and health, half a one for move speed, 1 for the rest.</summary>
        [TestCase(StatType.Strength, StatType.Attack, 30)]
        [TestCase(StatType.Strength, StatType.BasicCritPower, 10)]
        [TestCase(StatType.Strength, StatType.PhysicalCritPower, 10)]
        [TestCase(StatType.Dexterity, StatType.MoveSpeed, 5)]
        [TestCase(StatType.Dexterity, StatType.AttackSpeed, 10)]
        [TestCase(StatType.Dexterity, StatType.BasicCritChance, 10)]
        [TestCase(StatType.Dexterity, StatType.PhysicalCritChance, 10)]
        [TestCase(StatType.Vitality, StatType.MaxHp, 30)]
        [TestCase(StatType.Intelligence, StatType.MagicAttack, 30)]
        [TestCase(StatType.Intelligence, StatType.MagicCritPower, 10)]
        [TestCase(StatType.Wisdom, StatType.CastSpeed, 10)]
        [TestCase(StatType.Wisdom, StatType.MagicCritChance, 10)]
        [TestCase(StatType.Willpower, StatType.MaxMana, 10)]
        public void BaseStat_MultipliesItsStat(StatType baseStat, StatType stat, int permille)
        {
            int neutral = Calc(Hundreds(), Neutral(), BareHands, 1).Get(stat);

            Assert.That(Calc(Hundreds(), With(baseStat, 40), BareHands, 1).Get(stat), Is.EqualTo(neutral + (neutral * 10 * permille / 1000)), "10 points above");
            Assert.That(Calc(Hundreds(), With(baseStat, 20), BareHands, 1).Get(stat), Is.EqualTo(neutral - (neutral * 10 * permille / 1000)), "10 points below");
        }

        /// <summary>A stat missing from the table above would be a bonus nobody asked for.</summary>
        [TestCase(StatType.Strength, StatType.Attack, StatType.BasicCritPower, StatType.PhysicalCritPower)]
        [TestCase(StatType.Dexterity, StatType.MoveSpeed, StatType.AttackSpeed, StatType.BasicCritChance, StatType.PhysicalCritChance)]
        [TestCase(StatType.Vitality, StatType.MaxHp)]
        [TestCase(StatType.Intelligence, StatType.MagicAttack, StatType.MagicCritPower)]
        [TestCase(StatType.Wisdom, StatType.CastSpeed, StatType.MagicCritChance)]
        [TestCase(StatType.Willpower, StatType.MaxMana)]
        public void BaseStat_MultipliesNoOther(StatType baseStat, params StatType[] multiplied)
        {
            var neutral = Calc(Hundreds(), Neutral(), BareHands, 1);
            var raised = Calc(Hundreds(), With(baseStat, 40), BareHands, 1);

            var changed = new List<StatType>();
            foreach (StatType stat in Enum.GetValues(typeof(StatType)))
            {
                if (!default(BaseStatBlock).Holds(stat) && raised.Get(stat) != neutral.Get(stat))
                {
                    changed.Add(stat);
                }
            }

            Assert.That(changed, Is.EquivalentTo(multiplied));
        }

        [Test]
        public void NeutralBaseStats_LevelOne_BareHands_AsWithoutThem()
        {
            var rules = Rules();

            Assert.That(Calc(Hundreds(), Neutral(), BareHands, 1), Is.EqualTo(rules.CalculateFinalStats(Hundreds())));
            Assert.That(rules.CalculateFinalStats(Hundreds(), Neutral(), 1), Is.EqualTo(rules.CalculateFinalStats(Hundreds())));
        }

        /// <summary>However low, a tenth of the stat is left.</summary>
        [Test]
        public void BaseStatFarBelowNeutral_KeepsATenth()
        {
            var rules = Rules();
            rules.NeutralBaseStat = 100;
            var stats = Calc(rules, Hundreds(), With(StatType.Vitality, 1), BareHands, 1);

            Assert.That(stats.MaxHp, Is.EqualTo(1000), "10% of 100, not 1 - 99 * 3%");
        }

        [Test]
        public void Level_RaisesBothAttacksAndBothDefenses_NothingElse()
        {
            var first = Calc(Hundreds(), Neutral(), BareHands, 1);
            var tenth = Calc(Hundreds(), Neutral(), BareHands, 10);

            foreach (StatType stat in Enum.GetValues(typeof(StatType)))
            {
                if (default(BaseStatBlock).Holds(stat))
                {
                    continue;
                }

                bool isRaised = stat == StatType.Attack || stat == StatType.MagicAttack || stat == StatType.Defense || stat == StatType.MagicDefense;
                Assert.That(tenth.Get(stat), Is.EqualTo(isRaised ? first.Get(stat) * 109 / 100 : first.Get(stat)), stat.ToString());
            }
        }

        /// <summary>(15 + 2) × 1.04 × 1.21 × 1.05 = 22.4624…, cut to a hundredth once; cut after every step it is 22.45.</summary>
        [Test]
        public void EveryFactor_RoundedDownOnceAtTheEnd()
        {
            var stats = Calc(new StatBlock { Attack = 3 }, With(StatType.Strength, 37), OneSword(15, 1, 100), 5, (StatType.Attack, 2, 0), (StatType.Attack, 0, 5));

            Assert.That(stats.Attack, Is.EqualTo(1700L * 104 * 1210 * 105 / (100L * 1000 * 100)));
            Assert.That(stats.Attack, Is.EqualTo(2246));
        }

        /// <summary>Whole stats keep no hundredths, so a step's rounding would show most: 101 × 0.93 × 1.1 = 103.3, not 102 (93 × 1.1).</summary>
        [Test]
        public void AttackSpeed_EveryFactor_RoundedDownOnceAtTheEnd()
        {
            var stats = Calc(new StatBlock { AttackSpeed = 101 }, With(StatType.Dexterity, 23), BareHands, 1, (StatType.AttackSpeed, 0, 10));

            Assert.That(stats.AttackSpeed, Is.EqualTo(103));
        }

        /// <summary>Every factor at its largest at once clamps instead of wrapping into a small or negative number.</summary>
        [Test]
        public void HugeStats_ClampInsteadOfOverflowing([Values(StatType.MaxHp, StatType.Attack, StatType.MagicAttack, StatType.Defense, StatType.MagicDefense, StatType.MaxMana, StatType.AttackSpeed, StatType.MoveSpeed, StatType.CastSpeed)] StatType stat)
        {
            var baseStats = Hundreds();
            baseStats.Set(stat, int.MaxValue);
            var huge = default(BaseStatBlock);
            foreach (var baseStat in BaseStats())
            {
                huge.Set(baseStat, int.MaxValue);
            }

            var weapon = new HeldWeapon { Attack = int.MaxValue, MagicAttack = int.MaxValue, AttackSpeed = int.MaxValue };
            var weapons = new HeldWeapons { MainHand = weapon, OffHand = weapon };

            Assert.That(Calc(baseStats, huge, weapons, int.MaxValue, (stat, int.MaxValue, int.MaxValue)).Get(stat), Is.EqualTo(int.MaxValue));
        }

        /// <summary>The factors are only large, not the result: the numerator goes past long, and the answer is still exact or the ceiling.</summary>
        [Test]
        public void LargeFactorsWithTinyBase_NeverNegative()
        {
            var stats = Calc(new StatBlock { Attack = 1 }, With(StatType.Strength, 1_000_000), BareHands, 1_000_000, (StatType.Attack, 0, 1_000_000));

            Assert.That(stats.Attack, Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void Zero_StaysZero_WhateverMultipliesIt()
        {
            var stats = Calc(new StatBlock { MaxHp = 100 }, With(StatType.Intelligence, int.MaxValue), BareHands, int.MaxValue, (StatType.MagicAttack, -5, int.MaxValue));

            Assert.That(stats.MagicAttack, Is.EqualTo(0));
        }

        [Test]
        public void Weapon_TakesThePlaceOfBareHands()
        {
            var baseStats = new StatBlock { Attack = 3, MagicAttack = 2, AttackSpeed = 100 };

            var armed = Calc(baseStats, Neutral(), OneSword(15, 5, 80), 1);
            var bare = Calc(baseStats, Neutral(), BareHands, 1);

            Assert.That((armed.Attack, armed.MagicAttack, armed.AttackSpeed), Is.EqualTo((1500, 500, 80)));
            Assert.That((bare.Attack, bare.MagicAttack, bare.AttackSpeed), Is.EqualTo((300, 200, 100)));
        }

        [Test]
        public void Weapon_InTheOffHandAlone_CountsInFull()
        {
            var weapons = new HeldWeapons { OffHand = new HeldWeapon { Attack = 15, MagicAttack = 5, AttackSpeed = 80 } };

            var stats = Calc(new StatBlock { Attack = 3, AttackSpeed = 100 }, Neutral(), weapons, 1);

            Assert.That((stats.Attack, stats.MagicAttack, stats.AttackSpeed), Is.EqualTo((1500, 500, 80)));
        }

        /// <summary>A haste of 50% on an axe of 80% is 120%, not 130%.</summary>
        [Test]
        public void WeaponSpeed_MultipliesHaste()
        {
            var baseStats = new StatBlock { AttackSpeed = 100, CastSpeed = 100 };

            var stats = Calc(baseStats, Neutral(), OneSword(15, 5, 80), 1, (StatType.AttackSpeed, 0, 50));

            Assert.That((stats.AttackSpeed, stats.CastSpeed), Is.EqualTo((120, 100)), "a cast is as fast with any weapon");
        }

        [Test]
        public void WeaponSpeed_MinSpeedPercentHolds()
        {
            Assert.That(Calc(new StatBlock { AttackSpeed = 100 }, Neutral(), OneSword(15, 5, 1), 1).AttackSpeed, Is.EqualTo(10));
        }

        /// <summary>
        /// Until two weapons have rules of their own: the one with more attack × speed gives its attack and its speed, the
        /// main hand's at a tie, and the magic attack is the higher of the two.
        /// </summary>
        [TestCase(20, 100, 15, 100, 2000, 100)]
        [TestCase(15, 100, 20, 100, 2000, 100)]
        [TestCase(30, 50, 20, 100, 2000, 100)]
        [TestCase(20, 50, 10, 100, 2000, 50)]
        public void TwoWeapons_TheStrongerOneAlone(int mainAttack, int mainSpeed, int offAttack, int offSpeed, int attack, int speed)
        {
            var weapons = new HeldWeapons
            {
                MainHand = new HeldWeapon { Attack = mainAttack, MagicAttack = 4, AttackSpeed = mainSpeed },
                OffHand = new HeldWeapon { Attack = offAttack, MagicAttack = 9, AttackSpeed = offSpeed },
            };

            var stats = Calc(new StatBlock { Attack = 3, AttackSpeed = 100 }, Neutral(), weapons, 1);

            Assert.That((stats.Attack, stats.AttackSpeed, stats.MagicAttack), Is.EqualTo((attack, speed, 900)));

            weapons.MainHand.MagicAttack = 11;
            Assert.That(Calc(new StatBlock(), Neutral(), weapons, 1).MagicAttack, Is.EqualTo(1100), "the main hand's when it is higher");
        }

        [Test]
        public void BaseStatModifiers_FlatThenPercent_RaiseWhatItMultiplies()
        {
            using var world = new World("CharacterStatRulesTest");
            var stats = Calc(Hundreds(), Neutral(), BareHands, 1, (StatType.Vitality, 6, 0), (StatType.Vitality, 0, 25));

            var characterStats = Rules().CalculateCharacterStats(Neutral(), Modifiers(world, (StatType.Vitality, 6, 0), (StatType.Vitality, 0, 25), (StatType.MaxHp, 50, 0)));
            Assert.That((characterStats.Vitality, characterStats.Strength), Is.EqualTo((45, 30)), "(30 + 6) * 125%");
            Assert.That(stats.MaxHp, Is.EqualTo(14500), "15 points above neutral");
        }

        [Test]
        public void BaseStatModifiers_NeverBelowZero()
        {
            using var world = new World("CharacterStatRulesTest");

            var stats = Rules().CalculateCharacterStats(Neutral(), Modifiers(world, (StatType.Wisdom, -90, -500)));

            Assert.That((stats.Wisdom, stats.Vitality), Is.EqualTo((0, 30)));
        }

        /// <summary>The regeneration is a share of the raised maximum, and the base stat doesn't multiply it once more.</summary>
        [Test]
        public void Regeneration_IsAShareOfTheRaisedMaximum()
        {
            var rules = Rules();
            rules.HpRegenPermille = 10;
            rules.ManaRegenPermille = 10;
            var characterStats = Neutral();
            characterStats.Vitality = 40;
            characterStats.Willpower = 40;

            var stats = Calc(rules, Hundreds(), characterStats, BareHands, 1);

            Assert.That((stats.MaxHp, stats.HpRegen), Is.EqualTo((13000, 130)));
            Assert.That((stats.MaxMana, stats.ManaRegen), Is.EqualTo((110, 110)));
        }

        /// <summary>An enemy has no base stats: neither the level nor a modifier of one it can't have changes it.</summary>
        [Test]
        public void WithoutBaseStats_AModifierOfOne_ChangesNothing()
        {
            using var world = new World("CharacterStatRulesTest");

            Assert.That(Rules().CalculateFinalStats(Hundreds(), Modifiers(world, (StatType.Strength, 50, 50))), Is.EqualTo(Rules().CalculateFinalStats(Hundreds())));
        }

        private StatRules Rules()
        {
            return new TestConfig().CreateStatRules();
        }

        /// <summary>100 of everything a character's class has, crit powers 200 to stay above their floor.</summary>
        private StatBlock Hundreds()
        {
            var block = default(StatBlock);
            foreach (StatType stat in Enum.GetValues(typeof(StatType)))
            {
                if (!default(BaseStatBlock).Holds(stat))
                {
                    block.Set(stat, stat == StatType.HpRegen || stat == StatType.ManaRegen ? 0 : 100);
                }
            }

            block.BasicCritPower = 200;
            block.PhysicalCritPower = 200;
            block.MagicCritPower = 200;
            block.Resistance = 10;
            return block;
        }

        private BaseStatBlock Neutral()
        {
            return new TestContent().NeutralStats();
        }

        private BaseStatBlock With(StatType baseStat, int points)
        {
            var block = Neutral();
            block.Set(baseStat, points);
            return block;
        }

        private IEnumerable<StatType> BaseStats()
        {
            foreach (StatType stat in Enum.GetValues(typeof(StatType)))
            {
                if (default(BaseStatBlock).Holds(stat))
                {
                    yield return stat;
                }
            }
        }

        private HeldWeapons OneSword(int attack, int magicAttack, int speed)
        {
            return new HeldWeapons { MainHand = new HeldWeapon { Attack = attack, MagicAttack = magicAttack, AttackSpeed = speed } };
        }

        private StatBlock Calc(in StatBlock baseStats, in BaseStatBlock characterStats, in HeldWeapons weapons, int level, params (StatType stat, int flat, int percent)[] modifiers)
        {
            return Calc(Rules(), baseStats, characterStats, weapons, level, modifiers);
        }

        private StatBlock Calc(StatRules rules, in StatBlock baseStats, in BaseStatBlock characterStats, in HeldWeapons weapons, int level, params (StatType stat, int flat, int percent)[] modifiers)
        {
            using var world = new World("CharacterStatRulesTest");
            return rules.CalculateFinalStats(baseStats, characterStats, weapons, level, Modifiers(world, modifiers));
        }

        // CalculateFinalStats reads a DynamicBuffer, so the modifiers live on an entity in a throwaway world.
        private DynamicBuffer<StatModifier> Modifiers(World world, params (StatType stat, int flat, int percent)[] modifiers)
        {
            var buffer = world.EntityManager.AddBuffer<StatModifier>(world.EntityManager.CreateEntity());
            foreach (var (stat, flat, percent) in modifiers)
            {
                buffer.Add(new StatModifier { Stat = stat, Flat = flat, Percent = percent });
            }

            return buffer;
        }
    }
}
