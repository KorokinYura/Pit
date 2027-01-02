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
        /// <summary>Whoever keeps texts or numbers made by the rules asks this for a change: no field may be left out.</summary>
        [Test]
        public void Rules_AnyFieldChanged_NotEqual()
        {
            var fields = typeof(StatRules).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            Assert.That(fields, Is.Not.Empty, "precondition");
            Assert.That(default(StatRules).Equals(default), Is.True);
            foreach (var field in fields)
            {
                object changed = default(StatRules);
                field.SetValue(changed, 1);
                Assert.That(default(StatRules).Equals((StatRules)changed), Is.False, field.Name);
            }
        }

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

        /// <summary>What the tooltips say a base stat gives is what it gives.</summary>
        [Test]
        public void TryFindBaseStat_AsTheFormulaMultiplies()
        {
            var neutral = Calc(Hundreds(), Neutral(), BareHands, 1);
            foreach (StatType stat in Enum.GetValues(typeof(StatType)))
            {
                if (default(BaseStatBlock).Holds(stat))
                {
                    Assert.That(Rules().TryFindBaseStat(stat, out _, out _), Is.False, $"{stat} itself");
                    continue;
                }

                bool isFound = Rules().TryFindBaseStat(stat, out var found, out int permille);
                foreach (var baseStat in BaseStats())
                {
                    int expected = isFound && baseStat == found ? neutral.Get(stat) * 10 * permille / 1000 : 0;
                    Assert.That(Calc(Hundreds(), With(baseStat, 40), BareHands, 1).Get(stat) - neutral.Get(stat), Is.EqualTo(expected), $"{stat} by 10 points of {baseStat}");
                }
            }
        }

        /// <summary>Of two weapons the basic attack's own speed: the pair's percent of the final one, rounded down.</summary>
        [Test]
        public void BasicAttackSpeed_OfAPair_HasThePairsPercent()
        {
            var rules = Rules();
            var pair = Pair(10, 100, 10, 100);

            Assert.That((rules.CalculateBasicAttackSpeed(100, pair), rules.CalculateBasicAttackSpeed(97, pair)), Is.EqualTo((80, 77)));
            Assert.That(rules.CalculateBasicAttackSpeed(97, OneSword(10, 1, 100)), Is.EqualTo(97), "one weapon");
            Assert.That(rules.CalculateBasicAttackSpeed(97, BareHands), Is.EqualTo(97));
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
        public void Level_RaisesBothAttacksAndEveryDefense_NothingElse()
        {
            var first = Calc(Hundreds(), Neutral(), BareHands, 1);
            var tenth = Calc(Hundreds(), Neutral(), BareHands, 10);

            foreach (StatType stat in Enum.GetValues(typeof(StatType)))
            {
                if (default(BaseStatBlock).Holds(stat))
                {
                    continue;
                }

                bool isRaised = stat == StatType.Attack || stat == StatType.MagicAttack || stat == StatType.Defense || stat == StatType.MagicDefense || stat == StatType.BlockDefense;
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
        public void HugeStats_ClampInsteadOfOverflowing([Values(StatType.MaxHp, StatType.Attack, StatType.MagicAttack, StatType.Defense, StatType.MagicDefense, StatType.BlockDefense, StatType.MaxMana, StatType.AttackSpeed, StatType.MoveSpeed, StatType.CastSpeed)] StatType stat)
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
        /// (The stronger + 20% of the weaker) × 125%, whichever hand holds the stronger. The stronger is the one with more
        /// attack × speed, the main hand's at a tie, and its speed counts: the pair's own percent is not in the stat.
        /// </summary>
        [TestCase(20, 100, 20, 100, 3000, 100)]
        [TestCase(20, 100, 5, 100, 2625, 100)]
        [TestCase(5, 100, 20, 100, 2625, 100)]
        [TestCase(30, 50, 20, 100, 3250, 100)]
        [TestCase(20, 50, 10, 100, 2750, 50)]
        [TestCase(10, 100, 20, 50, 1750, 100)]
        public void TwoWeapons_TheStrongerAndAShareOfTheWeaker(int mainAttack, int mainSpeed, int offAttack, int offSpeed, int attack, int speed)
        {
            var stats = Calc(new StatBlock { Attack = 3, AttackSpeed = 100 }, Neutral(), Pair(mainAttack, mainSpeed, offAttack, offSpeed), 1);

            Assert.That((stats.Attack, stats.AttackSpeed), Is.EqualTo((attack, speed)));
        }

        /// <summary>The weapon with the higher magic attack, though the other is the stronger in blows: (9 + 20% of 4) × 125%.</summary>
        [Test]
        public void TwoWeapons_MagicAttack_ItsOwnStrongerWeapon()
        {
            var weapons = Pair(20, 100, 5, 100);
            (weapons.MainHand.MagicAttack, weapons.OffHand.MagicAttack) = (4, 9);
            Assert.That(Calc(new StatBlock(), Neutral(), weapons, 1).MagicAttack, Is.EqualTo(1225));

            (weapons.MainHand.MagicAttack, weapons.OffHand.MagicAttack) = (9, 4);
            Assert.That(Calc(new StatBlock(), Neutral(), weapons, 1).MagicAttack, Is.EqualTo(1225));
        }

        /// <summary>The other flat attack is in the pair's percent as a weapon is: (20 + 1 + 4) × 125% × 104% × 110%, rounded down once.</summary>
        [Test]
        public void TwoWeapons_FlatLevelAndPercent_MultiplyThePair()
        {
            var stats = Calc(new StatBlock(), Neutral(), Pair(20, 100, 5, 100), 5, (StatType.Attack, 4, 0), (StatType.Attack, 0, 10));

            Assert.That(stats.Attack, Is.EqualTo(3575));
        }

        /// <summary>
        /// The promise: attack ÷ cooldown ticks of a pair is never below that of its stronger weapon alone, which is the one with the
        /// higher attack × speed as StatRules defines it. The sweep doesn't ask whether the other weapon alone would do better: with
        /// weapons of different speeds and a large flat bonus a faster one could. It counts the cooldown only: with slash's shipped times
        /// the two blows outlast it from an attack speed of 334% on, which nothing shipped reaches.
        /// </summary>
        [Test]
        public void TwoWeapons_NeverWeakerASecondThanTheStrongerAlone([Values(15, 20, 23, 31)] int strongerAttack, [Values(100, 80, 50)] int strongerSpeed)
        {
            var rules = Rules();
            var combat = new TestConfig().CreateCombatRules();
            var modifierSets = new[]
            {
                new (StatType, int, int)[0],
                new[] { (StatType.Attack, 7, 0) },
                new[] { (StatType.Attack, 0, 33) },
                new[] { (StatType.Attack, 13, 20) },
                new[] { (StatType.Attack, -4, -55) },
            };
            int compared = 0;
            foreach (var modifiers in modifierSets)
            {
                foreach (int weakerSpeed in new[] { 100, 80, 50 })
                {
                    for (int weakerAttack = 1; weakerAttack * weakerSpeed <= strongerAttack * strongerSpeed; weakerAttack++)
                    {
                        foreach (int level in new[] { 1, 7 })
                        {
                            var baseStats = new StatBlock { Attack = 3, AttackSpeed = 100 };
                            var alone = Calc(rules, baseStats, Neutral(), OneSword(strongerAttack, 1, strongerSpeed), level, modifiers);
                            var pair = Calc(rules, baseStats, Neutral(), Pair(strongerAttack, strongerSpeed, weakerAttack, weakerSpeed), level, modifiers);
                            string held = $"{strongerAttack} at {strongerSpeed}% with {weakerAttack} at {weakerSpeed}%, modifiers {string.Join(" ", modifiers)}, level {level}";
                            Assert.That(pair.AttackSpeed, Is.EqualTo(alone.AttackSpeed), held);
                            for (int speed = rules.MinSpeedPercent; speed <= 250; speed++)
                            {
                                foreach (int cooldown in new[] { 7, 10, 13, 30 })
                                {
                                    int aloneTicks = combat.CalculateCooldownTicks(cooldown, true, speed);
                                    int pairTicks = rules.CalculatePairTicks(aloneTicks);
                                    compared++;
                                    if ((long)pair.Attack * aloneTicks < (long)alone.Attack * pairTicks)
                                    {
                                        Assert.Fail($"{held}, attack speed {speed}, cooldown {cooldown}: {pair.Attack} in {pairTicks} ticks, alone {alone.Attack} in {aloneTicks}");
                                    }
                                }
                            }
                        }
                    }
                }
            }

            Assert.That(compared, Is.GreaterThan(100_000), "precondition: a sweep");
        }

        /// <summary>Whole ticks lengthened by the pair's 80%, rounded down; what has a length keeps one, and nothing stays nothing.</summary>
        [TestCase(10, 12)]
        [TestCase(4, 5)]
        [TestCase(3, 3)]
        [TestCase(1, 1)]
        [TestCase(0, 0)]
        public void PairTicks_TheStrongerWeaponsLengthened(int alone, int pair)
        {
            Assert.That(Rules().CalculatePairTicks(alone), Is.EqualTo(pair));
        }

        [Test]
        public void PairTicks_FasterPair_AtLeastOneTick()
        {
            var rules = Rules();
            rules.DualWieldSpeedPercent = 300;

            Assert.That(rules.CalculatePairTicks(1), Is.EqualTo(1));
        }

        /// <summary>As the two attacks stand to each other; however far apart they are, each hand keeps a part.</summary>
        [TestCase(20, 20, 500_000)]
        [TestCase(20, 5, 800_000)]
        [TestCase(5, 20, 200_000)]
        [TestCase(15, 18, 454_545)]
        [TestCase(int.MaxValue, int.MaxValue, 500_000)]
        [TestCase(1, int.MaxValue, 1)]
        [TestCase(int.MaxValue, 1, 999_999)]
        public void MainHandShare_AsTheAttacksStand(int mainAttack, int offAttack, int share)
        {
            Assert.That(Rules().MainHandShareOf(Pair(mainAttack, 100, offAttack, 100)), Is.EqualTo(share));
        }

        [Test]
        public void MainHandShare_NoPair_None()
        {
            var weapons = Pair(20, 100, 5, 100);
            Assert.That(Rules().MainHandShareOf(new HeldWeapons { MainHand = weapons.MainHand }), Is.Zero);
            Assert.That(Rules().MainHandShareOf(new HeldWeapons { OffHand = weapons.OffHand }), Is.Zero);
            Assert.That(Rules().MainHandShareOf(BareHands), Is.Zero);
        }

        /// <summary>The first blow is the main hand's, the second the off hand's, together the whole; without a share every hit is whole.</summary>
        [Test]
        public void ShareOfBlow_TheHandsParts_ElseTheWhole()
        {
            var rules = Rules();
            Assert.That((rules.ShareOfBlow(800_000, 0), rules.ShareOfBlow(800_000, 1)), Is.EqualTo((800_000, 200_000)));
            Assert.That((rules.ShareOfBlow(0, 0), rules.ShareOfBlow(0, 1)), Is.EqualTo((StatRules.WholeAttack, StatRules.WholeAttack)));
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

        private HeldWeapons Pair(int mainAttack, int mainSpeed, int offAttack, int offSpeed)
        {
            return new HeldWeapons
            {
                MainHand = new HeldWeapon { Attack = mainAttack, MagicAttack = 1, AttackSpeed = mainSpeed },
                OffHand = new HeldWeapon { Attack = offAttack, MagicAttack = 1, AttackSpeed = offSpeed },
            };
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
