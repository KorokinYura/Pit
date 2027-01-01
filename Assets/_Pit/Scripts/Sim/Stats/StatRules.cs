using System;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Stats
{
    /// <summary>Singleton with stat balance values and the final stat formula.</summary>
    public struct StatRules : IComponentData, IEquatable<StatRules>
    {
        /// <summary>Lowest AttackSpeed, CastSpeed and MoveSpeed any amount of slowing can reach.</summary>
        public int MinSpeedPercent;

        /// <summary>The share of the final MaxHp a unit regains at every regeneration step, in permille.</summary>
        public int HpRegenPermille;

        /// <summary>The share of the final MaxMana a unit regains at every regeneration step, in permille.</summary>
        public int ManaRegenPermille;

        /// <summary>A base stat of this many points changes nothing.</summary>
        public int NeutralBaseStat;

        /// <summary>Percent added to both attacks, both defenses and the block defense by every level above 1.</summary>
        public int LevelBonusPercent;

        // What a point of a base stat above NeutralBaseStat adds to a stat, and one below takes off, in permille of the stat
        // (30 = 3%): half a percent has no whole percent.
        public int StrengthAttackPermille;
        /// <summary>Of basic attacks and physical skills, as the crit chance of Dexterity.</summary>
        public int StrengthCritPowerPermille;
        public int DexterityMoveSpeedPermille;
        public int DexterityAttackSpeedPermille;
        public int DexterityCritChancePermille;
        public int VitalityMaxHpPermille;
        public int IntelligenceMagicAttackPermille;
        /// <summary>Of magic skills, as the crit chance of Wisdom.</summary>
        public int IntelligenceCritPowerPermille;
        public int WisdomCastSpeedPermille;
        public int WisdomCritChancePermille;
        public int WillpowerMaxManaPermille;

        /// <summary>The share of the weaker weapon's attack that a pair of weapons adds to the stronger one's, in percent.</summary>
        public int DualWieldWeakerPercent;

        /// <summary>What a pair of weapons makes of both attacks, in percent.</summary>
        public int DualWieldAttackPercent;

        /// <summary>
        /// The speed of a pair's basic attack, in percent of the stronger weapon's (<see cref="CalculatePairTicks"/>). The final
        /// AttackSpeed leaves it out.
        /// </summary>
        public int DualWieldSpeedPercent;

        /// <summary>The most that all a holder's chances to block add up to, in permille.</summary>
        public int MaxBlockChance;

        public readonly bool Equals(StatRules other)
        {
            return MinSpeedPercent == other.MinSpeedPercent
                && HpRegenPermille == other.HpRegenPermille
                && ManaRegenPermille == other.ManaRegenPermille
                && NeutralBaseStat == other.NeutralBaseStat
                && LevelBonusPercent == other.LevelBonusPercent
                && StrengthAttackPermille == other.StrengthAttackPermille
                && StrengthCritPowerPermille == other.StrengthCritPowerPermille
                && DexterityMoveSpeedPermille == other.DexterityMoveSpeedPermille
                && DexterityAttackSpeedPermille == other.DexterityAttackSpeedPermille
                && DexterityCritChancePermille == other.DexterityCritChancePermille
                && VitalityMaxHpPermille == other.VitalityMaxHpPermille
                && IntelligenceMagicAttackPermille == other.IntelligenceMagicAttackPermille
                && IntelligenceCritPowerPermille == other.IntelligenceCritPowerPermille
                && WisdomCastSpeedPermille == other.WisdomCastSpeedPermille
                && WisdomCritChancePermille == other.WisdomCritChancePermille
                && WillpowerMaxManaPermille == other.WillpowerMaxManaPermille
                && DualWieldWeakerPercent == other.DualWieldWeakerPercent
                && DualWieldAttackPercent == other.DualWieldAttackPercent
                && DualWieldSpeedPercent == other.DualWieldSpeedPercent
                && MaxBlockChance == other.MaxBlockChance;
        }

        public override readonly bool Equals(object obj)
        {
            return obj is StatRules other && Equals(other);
        }

        public override readonly int GetHashCode()
        {
            return HashCode.Combine(NeutralBaseStat, LevelBonusPercent, StrengthAttackPermille, VitalityMaxHpPermille, DualWieldAttackPercent, DualWieldSpeedPercent);
        }

        /// <summary>Crit chances are permille, so they never go above this.</summary>
        public const int MaxCritChance = 1000;

        /// <summary>A crit never hits weaker than a normal hit.</summary>
        public const int MinCritPower = 100;

        /// <summary>DamageDealt takes at most all of a hit's damage, HealDealt all of a heal's magic part.</summary>
        public const int MinDamageDealt = -100;

        /// <summary>Percent: at this Resistance no control or debuff lands at all.</summary>
        public const int MaxResistance = 100;

        /// <summary>However low a base stat is, this much of what it multiplies is left, in permille.</summary>
        public const int MinBaseStatPermille = 100;

        /// <summary>
        /// One point in the hundredths that health, damage, heals and the final MaxHp, attacks, defenses and BlockDefense are counted in.
        /// Base stats, modifiers and content assets are in whole points: only this struct, the content builders and
        /// SimConfigAuthoring turn them into hundredths.
        /// </summary>
        public const int Point = 100;

        /// <summary>The whole of an attack in the parts a pair's blows share it by (<see cref="ShareOfBlow"/>).</summary>
        public const int WholeAttack = 1_000_000;

        /// <summary>
        /// MaxHp never drops to 0: health is clamped to MaxHp, so a MaxHp of 0 would kill the unit with no damage and
        /// credit the kill to whoever hit it last.
        /// </summary>
        public const int MinMaxHp = Point;

        /// <summary>A hit is divided by its defense (CombatRules.CalculateDamage), so no modifiers take a defense to 0.</summary>
        public const int MinDefense = Point;

        /// <summary>
        /// Per stat: (base + sum of flat) * level * base stats * hands * (100 + sum of percent) / 100, each factor from 0 up, so
        /// two debuffs never multiply into a gain (only DamageDealt's and HealDealt's first may be negative: it is a cut), rounded down once at
        /// the end (<see cref="Apply"/>), and never below 0 (MaxHp: MinMaxHp, so modifiers alone never kill; defenses: MinDefense;
        /// speeds: MinSpeedPercent; crit powers: MinCritPower; DamageDealt and HealDealt: MinDamageDealt); crit chances never above
        /// MaxCritChance, BlockChance never above MaxBlockChance, Resistance never above MaxResistance. BlockDefense has Defense's
        /// percents, so that a bonus to the defense leaves the share of a blocked hit as it was. MaxHp, both attacks, both defenses
        /// and BlockDefense come out in hundredths (<see cref="Point"/>). The regenerations have no base: they start from their share of the final maximum
        /// (<see cref="ApplyRegen"/>). An enemy's: it has no level, base stats or weapon of its own, so those three change nothing,
        /// and neither does a modifier of a base stat.
        /// </summary>
        public StatBlock CalculateFinalStats(in StatBlock baseStats, DynamicBuffer<StatModifier> modifiers)
        {
            SumModifiers(modifiers.AsNativeArray(), out var flat, out var percent, out _, out _);
            return Combine(baseStats, flat, percent, NoBonus());
        }

        /// <summary>The final stats of an enemy without modifiers: what it has until they are first counted (StatsDirty).</summary>
        public StatBlock CalculateFinalStats(in StatBlock baseStats)
        {
            return Combine(baseStats, default, default, NoBonus());
        }

        /// <summary>
        /// A character's: the level raises both attacks and all three defenses by LevelBonusPercent, each base stat multiplies its
        /// stats, and a held weapon's attacks take the place of the bare hands' (the class's own) while its speed multiplies the
        /// attack speed. A shield is no weapon. Of a pair each attack is the stronger weapon's plus DualWieldWeakerPercent of the
        /// weaker one's, all with the flat attack times DualWieldAttackPercent; its speed is the stronger weapon's alone, since the
        /// pair's own percent lengthens only basic attacks (<see cref="CalculatePairTicks"/>).
        /// </summary>
        /// <param name="classStats">The six base stats before modifiers.</param>
        public StatBlock CalculateFinalStats(in StatBlock baseStats, in BaseStatBlock classStats, in HeldWeapons weapons, int level, DynamicBuffer<StatModifier> modifiers)
        {
            return CalculateFinalStats(baseStats, classStats, weapons, level, modifiers.AsNativeArray());
        }

        /// <summary>The same with modifiers no character has yet (a hire's, HireStats).</summary>
        public StatBlock CalculateFinalStats(in StatBlock baseStats, in BaseStatBlock classStats, in HeldWeapons weapons, int level, NativeArray<StatModifier> modifiers)
        {
            SumModifiers(modifiers, out var flat, out var percent, out var characterFlat, out var characterPercent);
            return CombineCharacter(baseStats, flat, percent, CombineCharacterStats(classStats, characterFlat, characterPercent), weapons, level);
        }

        /// <summary>The final stats of a character with bare hands and no modifiers.</summary>
        public StatBlock CalculateFinalStats(in StatBlock baseStats, in BaseStatBlock classStats, int level)
        {
            return CombineCharacter(baseStats, default, default, classStats, default, level);
        }

        /// <summary>A character's six base stats after modifiers, each (class's + sum of flat) * (100 + sum of percent) / 100, never below 0.</summary>
        public BaseStatBlock CalculateCharacterStats(in BaseStatBlock classStats, DynamicBuffer<StatModifier> modifiers)
        {
            return CalculateCharacterStats(classStats, modifiers.AsNativeArray());
        }

        /// <summary>The same with modifiers no character has yet (a hire's, HireStats).</summary>
        public BaseStatBlock CalculateCharacterStats(in BaseStatBlock classStats, NativeArray<StatModifier> modifiers)
        {
            SumModifiers(modifiers, out _, out _, out var flat, out var percent);
            return CombineCharacterStats(classStats, flat, percent);
        }

        /// <summary>
        /// The attack speed that times a character's basic attack, in percent: the final AttackSpeed, of a pair of weapons
        /// DualWieldSpeedPercent of it, rounded down. For the screen; the ticks of a swing come from <see cref="CalculatePairTicks"/>.
        /// </summary>
        public int CalculateBasicAttackSpeed(int attackSpeed, in HeldWeapons weapons)
        {
            return weapons.IsPair ? (int)((long)attackSpeed * DualWieldSpeedPercent / 100) : attackSpeed;
        }

        /// <summary>
        /// The base stat that multiplies a stat (no stat has two), and what a point of it adds, in permille of the stat; false for a
        /// stat that none multiplies.
        /// </summary>
        public bool TryFindBaseStat(StatType stat, out StatType baseStat, out int permille)
        {
            (baseStat, permille) = stat switch
            {
                StatType.Attack => (StatType.Strength, StrengthAttackPermille),
                StatType.BasicCritPower => (StatType.Strength, StrengthCritPowerPermille),
                StatType.PhysicalCritPower => (StatType.Strength, StrengthCritPowerPermille),
                StatType.MoveSpeed => (StatType.Dexterity, DexterityMoveSpeedPermille),
                StatType.AttackSpeed => (StatType.Dexterity, DexterityAttackSpeedPermille),
                StatType.BasicCritChance => (StatType.Dexterity, DexterityCritChancePermille),
                StatType.PhysicalCritChance => (StatType.Dexterity, DexterityCritChancePermille),
                StatType.MaxHp => (StatType.Vitality, VitalityMaxHpPermille),
                StatType.MagicAttack => (StatType.Intelligence, IntelligenceMagicAttackPermille),
                StatType.MagicCritPower => (StatType.Intelligence, IntelligenceCritPowerPermille),
                StatType.CastSpeed => (StatType.Wisdom, WisdomCastSpeedPermille),
                StatType.MagicCritChance => (StatType.Wisdom, WisdomCritChancePermille),
                StatType.MaxMana => (StatType.Willpower, WillpowerMaxManaPermille),
                _ => (stat, 0),
            };
            return baseStat != stat;
        }

        /// <summary>
        /// A length of the stronger weapon's basic attack (its cooldown, the time to a blow), in the whole ticks it takes alone, made
        /// the pair's: longer by DualWieldSpeedPercent and rounded down, so that rounding never takes from the pair what its
        /// attack makes up for. What takes a tick alone takes at least one.
        /// </summary>
        public int CalculatePairTicks(int ticks)
        {
            return ticks == 0 ? 0 : (int)math.clamp(ticks * 100L / DualWieldSpeedPercent, 1, int.MaxValue);
        }

        /// <summary>
        /// The main hand's part of a pair's basic attack, of <see cref="WholeAttack"/>, as the two weapons' physical attacks stand
        /// to each other: at least one part, and one left for the off hand. 0 for anything but a pair.
        /// </summary>
        public int MainHandShareOf(in HeldWeapons weapons)
        {
            if (!weapons.IsPair)
            {
                return 0;
            }

            long whole = (long)weapons.MainHand.Attack + weapons.OffHand.Attack;
            return (int)math.clamp((long)weapons.MainHand.Attack * WholeAttack / whole, 1, WholeAttack - 1);
        }

        /// <summary>
        /// The part of the attack that a hit of a swing counts, of <see cref="WholeAttack"/>: of a pair's basic attack the main hand's
        /// for the first blow and the rest for the second, else the whole.
        /// </summary>
        /// <param name="mainHandShare">Swing.MainHandShare.</param>
        /// <param name="hitIndex">Swing.HitIndex.</param>
        public int ShareOfBlow(int mainHandShare, int hitIndex)
        {
            if (mainHandShare == 0)
            {
                return WholeAttack;
            }

            return hitIndex == 0 ? mainHandShare : WholeAttack - mainHandShare;
        }

        private void SumModifiers(NativeArray<StatModifier> modifiers, out StatBlock flat, out StatBlock percent, out BaseStatBlock characterFlat, out BaseStatBlock characterPercent)
        {
            flat = default;
            percent = default;
            characterFlat = default;
            characterPercent = default;
            for (int i = 0; i < modifiers.Length; i++)
            {
                var modifier = modifiers[i];
                if (characterFlat.Holds(modifier.Stat))
                {
                    characterFlat.Set(modifier.Stat, characterFlat.Get(modifier.Stat) + modifier.Flat);
                    characterPercent.Set(modifier.Stat, characterPercent.Get(modifier.Stat) + modifier.Percent);
                    continue;
                }

                flat.Set(modifier.Stat, flat.Get(modifier.Stat) + modifier.Flat);
                percent.Set(modifier.Stat, percent.Get(modifier.Stat) + modifier.Percent);
            }
        }

        private BaseStatBlock CombineCharacterStats(in BaseStatBlock classStats, in BaseStatBlock flat, in BaseStatBlock percent)
        {
            return new BaseStatBlock
            {
                Strength = Apply(classStats.Strength, flat.Strength, percent.Strength, 0),
                Dexterity = Apply(classStats.Dexterity, flat.Dexterity, percent.Dexterity, 0),
                Vitality = Apply(classStats.Vitality, flat.Vitality, percent.Vitality, 0),
                Intelligence = Apply(classStats.Intelligence, flat.Intelligence, percent.Intelligence, 0),
                Wisdom = Apply(classStats.Wisdom, flat.Wisdom, percent.Wisdom, 0),
                Willpower = Apply(classStats.Willpower, flat.Willpower, percent.Willpower, 0),
            };
        }

        private StatBlock CombineCharacter(in StatBlock baseStats, in StatBlock flat, in StatBlock percent, in BaseStatBlock characterStats, in HeldWeapons weapons, int level)
        {
            var inHands = baseStats;
            var bonus = BonusOf(characterStats, level);
            bool isOffHandStronger = IsOffHandStronger(weapons);
            var weapon = isOffHandStronger ? weapons.OffHand : weapons.MainHand;
            if (weapon.IsWeapon)
            {
                inHands.Attack = weapon.Attack;
                // Its own stronger weapon: a pair may have the blows from one hand and the magic from the other.
                inHands.MagicAttack = math.max(weapons.MainHand.MagicAttack, weapons.OffHand.MagicAttack);
                bonus.WeaponSpeedPercent = weapon.AttackSpeed;
            }

            if (weapons.IsPair)
            {
                int weakerAttack = isOffHandStronger ? weapons.MainHand.Attack : weapons.OffHand.Attack;
                // A percent of whole points is hundredths.
                bonus.SecondAttack = (long)weakerAttack * DualWieldWeakerPercent;
                bonus.SecondMagicAttack = (long)math.min(weapons.MainHand.MagicAttack, weapons.OffHand.MagicAttack) * DualWieldWeakerPercent;
                bonus.PairAttackPercent = DualWieldAttackPercent;
            }

            return Combine(inHands, flat, percent, bonus);
        }

        /// <summary>
        /// Which weapon is the stronger: the one with the higher physical attack × speed, the main hand's at a tie and with both
        /// hands bare.
        /// </summary>
        private bool IsOffHandStronger(in HeldWeapons weapons)
        {
            long mainHand = (long)weapons.MainHand.Attack * weapons.MainHand.AttackSpeed;
            long offHand = (long)weapons.OffHand.Attack * weapons.OffHand.AttackSpeed;
            return offHand > mainHand;
        }

        private Bonus NoBonus()
        {
            return new Bonus
            {
                LevelPercent = 100,
                WeaponSpeedPercent = 100,
                PairAttackPercent = 100,
                Attack = 1000,
                MagicAttack = 1000,
                MaxHp = 1000,
                MaxMana = 1000,
                AttackSpeed = 1000,
                CastSpeed = 1000,
                MoveSpeed = 1000,
                CritChance = 1000,
                CritPower = 1000,
                MagicCritChance = 1000,
                MagicCritPower = 1000,
            };
        }

        private Bonus BonusOf(in BaseStatBlock stats, int level)
        {
            return new Bonus
            {
                LevelPercent = 100 + (long)LevelBonusPercent * math.max(0, level - 1),
                WeaponSpeedPercent = 100,
                PairAttackPercent = 100,
                Attack = FactorOf(stats, StatType.Attack),
                CritPower = FactorOf(stats, StatType.BasicCritPower),
                MoveSpeed = FactorOf(stats, StatType.MoveSpeed),
                AttackSpeed = FactorOf(stats, StatType.AttackSpeed),
                CritChance = FactorOf(stats, StatType.BasicCritChance),
                MaxHp = FactorOf(stats, StatType.MaxHp),
                MagicAttack = FactorOf(stats, StatType.MagicAttack),
                MagicCritPower = FactorOf(stats, StatType.MagicCritPower),
                CastSpeed = FactorOf(stats, StatType.CastSpeed),
                MagicCritChance = FactorOf(stats, StatType.MagicCritChance),
                MaxMana = FactorOf(stats, StatType.MaxMana),
            };
        }

        /// <summary>What the base stats make of a stat, in permille.</summary>
        private long FactorOf(in BaseStatBlock stats, StatType stat)
        {
            return TryFindBaseStat(stat, out var baseStat, out int permille)
                ? math.max(MinBaseStatPermille, 1000 + (long)permille * (stats.Get(baseStat) - NeutralBaseStat))
                : 1000;
        }

        private StatBlock Combine(in StatBlock baseStats, in StatBlock flat, in StatBlock percent, in Bonus bonus)
        {
            int maxHp = ApplyInHundredths(baseStats.MaxHp, flat.MaxHp, percent.MaxHp, MinMaxHp, bonus.MaxHp, 100);
            int maxMana = Apply(baseStats.MaxMana, flat.MaxMana, percent.MaxMana, 0, bonus.MaxMana);
            return new StatBlock
            {
                MaxHp = maxHp,
                Attack = ApplyAttack(baseStats.Attack, bonus.SecondAttack, flat.Attack, percent.Attack, bonus.Attack, bonus),
                Defense = ApplyInHundredths(baseStats.Defense, flat.Defense, percent.Defense, MinDefense, 1000, bonus.LevelPercent),
                DebuffResist = Apply(baseStats.DebuffResist, flat.DebuffResist, percent.DebuffResist, 0),
                AttackSpeed = Apply(baseStats.AttackSpeed, flat.AttackSpeed, percent.AttackSpeed, MinSpeedPercent, bonus.AttackSpeed, bonus.WeaponSpeedPercent),
                CastSpeed = Apply(baseStats.CastSpeed, flat.CastSpeed, percent.CastSpeed, MinSpeedPercent, bonus.CastSpeed),
                MoveSpeed = Apply(baseStats.MoveSpeed, flat.MoveSpeed, percent.MoveSpeed, MinSpeedPercent, bonus.MoveSpeed),
                BasicCritChance = ApplyChance(baseStats.BasicCritChance, flat.BasicCritChance, percent.BasicCritChance, bonus.CritChance),
                BasicCritPower = Apply(baseStats.BasicCritPower, flat.BasicCritPower, percent.BasicCritPower, MinCritPower, bonus.CritPower),
                PhysicalCritChance = ApplyChance(baseStats.PhysicalCritChance, flat.PhysicalCritChance, percent.PhysicalCritChance, bonus.CritChance),
                PhysicalCritPower = Apply(baseStats.PhysicalCritPower, flat.PhysicalCritPower, percent.PhysicalCritPower, MinCritPower, bonus.CritPower),
                MagicCritChance = ApplyChance(baseStats.MagicCritChance, flat.MagicCritChance, percent.MagicCritChance, bonus.MagicCritChance),
                MagicCritPower = Apply(baseStats.MagicCritPower, flat.MagicCritPower, percent.MagicCritPower, MinCritPower, bonus.MagicCritPower),
                MagicAttack = ApplyAttack(baseStats.MagicAttack, bonus.SecondMagicAttack, flat.MagicAttack, percent.MagicAttack, bonus.MagicAttack, bonus),
                MagicDefense = ApplyInHundredths(baseStats.MagicDefense, flat.MagicDefense, percent.MagicDefense, MinDefense, 1000, bonus.LevelPercent),
                MaxMana = maxMana,
                HpRegen = ApplyRegen(maxHp, HpRegenPermille, flat.HpRegen, percent.HpRegen),
                ManaRegen = ApplyRegen((long)maxMana * Point, ManaRegenPermille, flat.ManaRegen, percent.ManaRegen),
                ShotRange = Apply(baseStats.ShotRange, flat.ShotRange, percent.ShotRange, 0),
                DamageDealt = ApplyCut(baseStats.DamageDealt, flat.DamageDealt, percent.DamageDealt),
                Resistance = math.min(MaxResistance, Apply(baseStats.Resistance, flat.Resistance, percent.Resistance, 0)),
                ShotMagic = Apply(baseStats.ShotMagic, flat.ShotMagic, percent.ShotMagic, 0),
                HealDealt = ApplyCut(baseStats.HealDealt, flat.HealDealt, percent.HealDealt),
                BlockChance = math.min(MaxBlockChance, Apply(baseStats.BlockChance, flat.BlockChance, percent.BlockChance, 0)),
                BlockDefense = ApplyInHundredths(baseStats.BlockDefense, flat.BlockDefense, percent.Defense, 0, 1000, bonus.LevelPercent),
            };
        }

        private int ApplyChance(int baseValue, int flat, int percent, long permille)
        {
            return math.min(MaxCritChance, Apply(baseValue, flat, percent, 0, permille));
        }

        /// <summary>
        /// A regeneration in hundredths of a point per step, so 1% of 105 is not lost: (the share of the maximum + the sum of
        /// flat, in whole points) * (100 + sum of percent) / 100, never below 0.
        /// </summary>
        /// <param name="max">In hundredths; in long, as a huge MaxMana in them is above int.MaxValue.</param>
        private int ApplyRegen(long max, int permille, int flat, int percent)
        {
            long hundredths = math.max(0L, max * permille / 1000 + (long)flat * Point);
            return (int)math.min(Multiply(hundredths, PercentFactor(percent)) / 100, int.MaxValue);
        }

        /// <summary><see cref="Apply"/> of whole points, in hundredths.</summary>
        private int ApplyInHundredths(int baseValue, int flat, int percent, int floor, long permille, long otherPercent)
        {
            return Scale(Multiply(math.max(0L, (long)baseValue + flat), Point), percent, floor, permille, otherPercent);
        }

        /// <summary>Either attack, in hundredths; one after another it has the level's and the pair's percent.</summary>
        /// <param name="second">What a pair's weaker weapon adds, in hundredths.</param>
        private int ApplyAttack(int baseValue, long second, int flat, int percent, long permille, in Bonus bonus)
        {
            long hundredths = math.max(0L, (((long)baseValue + flat) * Point) + second);
            return Scale(hundredths, percent, 0, permille, Multiply(bonus.LevelPercent, bonus.PairAttackPercent), 100 * 100);
        }

        /// <param name="permille">What the base stats make of it.</param>
        /// <param name="otherPercent">The level's or the weapon's factor.</param>
        private int Apply(int baseValue, int flat, int percent, int floor, long permille = 1000, long otherPercent = 100)
        {
            return Scale(math.max(0L, (long)baseValue + flat), percent, floor, permille, otherPercent);
        }

        /// <summary>
        /// Every factor is multiplied before the one division, so the stat is rounded down once. A product beyond long stops at its
        /// largest value: divided by the 10^7 to 10^9 below, that is still above int.MaxValue, where the stat stops anyway.
        /// </summary>
        /// <param name="otherWhole">What <paramref name="otherPercent"/> is of: 100, or 100 × 100 for the product of two percents.</param>
        private int Scale(long value, int percent, int floor, long permille, long otherPercent, long otherWhole = 100)
        {
            long product = Multiply(Multiply(Multiply(value, otherPercent), permille), PercentFactor(percent));
            return (int)math.clamp(product / (otherWhole * 1000 * 100), floor, int.MaxValue);
        }

        /// <summary>DamageDealt and HealDealt, the stats that may be negative.</summary>
        private int ApplyCut(int baseValue, int flat, int percent)
        {
            return (int)math.clamp(((long)baseValue + flat) * PercentFactor(percent) / 100, MinDamageDealt, int.MaxValue);
        }

        private long PercentFactor(int percent)
        {
            return math.max(0L, 100L + percent);
        }

        /// <summary>The product of two numbers from 0 up, or long.MaxValue when it is larger.</summary>
        private long Multiply(long value, long factor)
        {
            return factor == 0 || value <= long.MaxValue / factor ? value * factor : long.MaxValue;
        }

        /// <summary>What a character's level, base stats and weapon multiply its stats by.</summary>
        private struct Bonus
        {
            /// <summary>Of both attacks, both defenses and the block defense.</summary>
            public long LevelPercent;
            /// <summary>Of the attack speed.</summary>
            public long WeaponSpeedPercent;
            /// <summary>Of both attacks: DualWieldAttackPercent for a pair of weapons, else 100.</summary>
            public long PairAttackPercent;
            /// <summary>What the weaker weapon of a pair adds to the attacks before every factor, in hundredths.</summary>
            public long SecondAttack;
            public long SecondMagicAttack;

            // The base stats' factors in permille.
            public long Attack;
            public long MagicAttack;
            public long MaxHp;
            public long MaxMana;
            public long AttackSpeed;
            public long CastSpeed;
            public long MoveSpeed;
            /// <summary>Of basic attacks and physical skills.</summary>
            public long CritChance;
            public long CritPower;
            public long MagicCritChance;
            public long MagicCritPower;
        }
    }
}
