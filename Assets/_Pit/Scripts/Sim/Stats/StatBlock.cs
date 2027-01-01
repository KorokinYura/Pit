using System;

namespace Pit.Sim.Stats
{
    /// <summary>
    /// One value per <see cref="StatType"/> but the six base stats (<see cref="BaseStatBlock"/>), which it refuses. Used for base stats and growth, in whole points, and for final stats, whose MaxHp,
    /// both attacks, both defenses and BlockDefense are in hundredths of a point (<see cref="FinalStats"/>).
    /// </summary>
    [Serializable]
    public struct StatBlock : IEquatable<StatBlock>
    {
        public int MaxHp;
        public int Attack;
        public int Defense;
        public int DebuffResist;
        public int AttackSpeed;
        public int MoveSpeed;
        /// <summary>Permille; see <see cref="StatType.BasicCritChance"/>.</summary>
        public int BasicCritChance;
        /// <summary>Percent of a normal hit; see <see cref="StatType.BasicCritPower"/>.</summary>
        public int BasicCritPower;
        public int PhysicalCritChance;
        public int PhysicalCritPower;
        public int MagicCritChance;
        public int MagicCritPower;
        /// <summary>Percent, 100 = base; see <see cref="StatType.CastSpeed"/>.</summary>
        public int CastSpeed;
        /// <summary>See <see cref="StatType.MagicAttack"/>.</summary>
        public int MagicAttack;
        /// <summary>See <see cref="StatType.MagicDefense"/>.</summary>
        public int MagicDefense;
        /// <summary>See <see cref="StatType.MaxMana"/>.</summary>
        public int MaxMana;
        /// <summary>
        /// See <see cref="StatType.HpRegen"/>. Only final stats have it, never a class's or an enemy's own; an enemy's final
        /// stats have one too, which nothing applies.
        /// </summary>
        public int HpRegen;
        /// <summary>See <see cref="StatType.ManaRegen"/>; only final stats have it, as <see cref="HpRegen"/>.</summary>
        public int ManaRegen;
        /// <summary>See <see cref="StatType.ShotRange"/>; only final stats have it, as <see cref="HpRegen"/>.</summary>
        public int ShotRange;
        /// <summary>See <see cref="StatType.DamageDealt"/>; only final stats have it, as <see cref="HpRegen"/>.</summary>
        public int DamageDealt;
        /// <summary>Percent; see <see cref="StatType.Resistance"/>.</summary>
        public int Resistance;
        /// <summary>Percent; see <see cref="StatType.ShotMagic"/>; only final stats have it, as <see cref="ShotRange"/>.</summary>
        public int ShotMagic;
        /// <summary>See <see cref="StatType.HealDealt"/>; only final stats have it, as <see cref="DamageDealt"/>.</summary>
        public int HealDealt;
        /// <summary>Permille; see <see cref="StatType.BlockChance"/>.</summary>
        public int BlockChance;
        /// <summary>See <see cref="StatType.BlockDefense"/>.</summary>
        public int BlockDefense;

        public int Get(StatType stat)
        {
            switch (stat)
            {
                case StatType.MaxHp: return MaxHp;
                case StatType.Attack: return Attack;
                case StatType.Defense: return Defense;
                case StatType.DebuffResist: return DebuffResist;
                case StatType.AttackSpeed: return AttackSpeed;
                case StatType.MoveSpeed: return MoveSpeed;
                case StatType.BasicCritChance: return BasicCritChance;
                case StatType.BasicCritPower: return BasicCritPower;
                case StatType.PhysicalCritChance: return PhysicalCritChance;
                case StatType.PhysicalCritPower: return PhysicalCritPower;
                case StatType.MagicCritChance: return MagicCritChance;
                case StatType.MagicCritPower: return MagicCritPower;
                case StatType.CastSpeed: return CastSpeed;
                case StatType.MagicAttack: return MagicAttack;
                case StatType.MagicDefense: return MagicDefense;
                case StatType.MaxMana: return MaxMana;
                case StatType.HpRegen: return HpRegen;
                case StatType.ManaRegen: return ManaRegen;
                case StatType.ShotRange: return ShotRange;
                case StatType.DamageDealt: return DamageDealt;
                case StatType.Resistance: return Resistance;
                case StatType.ShotMagic: return ShotMagic;
                case StatType.HealDealt: return HealDealt;
                case StatType.BlockChance: return BlockChance;
                case StatType.BlockDefense: return BlockDefense;
                default: throw new ArgumentOutOfRangeException(nameof(stat));
            }
        }

        public void Set(StatType stat, int value)
        {
            switch (stat)
            {
                case StatType.MaxHp: MaxHp = value; break;
                case StatType.Attack: Attack = value; break;
                case StatType.Defense: Defense = value; break;
                case StatType.DebuffResist: DebuffResist = value; break;
                case StatType.AttackSpeed: AttackSpeed = value; break;
                case StatType.MoveSpeed: MoveSpeed = value; break;
                case StatType.BasicCritChance: BasicCritChance = value; break;
                case StatType.BasicCritPower: BasicCritPower = value; break;
                case StatType.PhysicalCritChance: PhysicalCritChance = value; break;
                case StatType.PhysicalCritPower: PhysicalCritPower = value; break;
                case StatType.MagicCritChance: MagicCritChance = value; break;
                case StatType.MagicCritPower: MagicCritPower = value; break;
                case StatType.CastSpeed: CastSpeed = value; break;
                case StatType.MagicAttack: MagicAttack = value; break;
                case StatType.MagicDefense: MagicDefense = value; break;
                case StatType.MaxMana: MaxMana = value; break;
                case StatType.HpRegen: HpRegen = value; break;
                case StatType.ManaRegen: ManaRegen = value; break;
                case StatType.ShotRange: ShotRange = value; break;
                case StatType.DamageDealt: DamageDealt = value; break;
                case StatType.Resistance: Resistance = value; break;
                case StatType.ShotMagic: ShotMagic = value; break;
                case StatType.HealDealt: HealDealt = value; break;
                case StatType.BlockChance: BlockChance = value; break;
                case StatType.BlockDefense: BlockDefense = value; break;
                default: throw new ArgumentOutOfRangeException(nameof(stat));
            }
        }

        public bool Equals(StatBlock other)
        {
            return MaxHp == other.MaxHp
                && Attack == other.Attack
                && Defense == other.Defense
                && DebuffResist == other.DebuffResist
                && AttackSpeed == other.AttackSpeed
                && MoveSpeed == other.MoveSpeed
                && BasicCritChance == other.BasicCritChance
                && BasicCritPower == other.BasicCritPower
                && PhysicalCritChance == other.PhysicalCritChance
                && PhysicalCritPower == other.PhysicalCritPower
                && MagicCritChance == other.MagicCritChance
                && MagicCritPower == other.MagicCritPower
                && CastSpeed == other.CastSpeed
                && MagicAttack == other.MagicAttack
                && MagicDefense == other.MagicDefense
                && MaxMana == other.MaxMana
                && HpRegen == other.HpRegen
                && ManaRegen == other.ManaRegen
                && ShotRange == other.ShotRange
                && DamageDealt == other.DamageDealt
                && Resistance == other.Resistance
                && ShotMagic == other.ShotMagic
                && HealDealt == other.HealDealt
                && BlockChance == other.BlockChance
                && BlockDefense == other.BlockDefense;
        }

        public override bool Equals(object obj)
        {
            return obj is StatBlock other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(HashCode.Combine(MaxHp, Attack, Defense, DebuffResist, AttackSpeed, MoveSpeed, CastSpeed, Resistance), MagicAttack, MagicDefense, MaxMana, HpRegen, ManaRegen, ShotRange, DamageDealt);
        }
    }
}
