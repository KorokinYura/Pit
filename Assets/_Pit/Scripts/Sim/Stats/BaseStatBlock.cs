using System;

namespace Pit.Sim.Stats
{
    /// <summary>
    /// The six base stats of a character (docs/design/stats-and-damage.md), one value per base stat of <see cref="StatType"/>.
    /// Each only multiplies stats of a <see cref="StatBlock"/> (StatRules); an enemy has none.
    /// </summary>
    [Serializable]
    public struct BaseStatBlock : IEquatable<BaseStatBlock>
    {
        public int Strength;
        public int Dexterity;
        public int Vitality;
        public int Intelligence;
        public int Wisdom;
        public int Willpower;

        /// <summary>Whether the stat is one of the six; <c>default(BaseStatBlock)</c> is enough to ask.</summary>
        public bool Holds(StatType stat)
        {
            switch (stat)
            {
                case StatType.Strength:
                case StatType.Dexterity:
                case StatType.Vitality:
                case StatType.Intelligence:
                case StatType.Wisdom:
                case StatType.Willpower:
                    return true;
                default:
                    return false;
            }
        }

        public int Get(StatType stat)
        {
            switch (stat)
            {
                case StatType.Strength: return Strength;
                case StatType.Dexterity: return Dexterity;
                case StatType.Vitality: return Vitality;
                case StatType.Intelligence: return Intelligence;
                case StatType.Wisdom: return Wisdom;
                case StatType.Willpower: return Willpower;
                default: throw new ArgumentOutOfRangeException(nameof(stat));
            }
        }

        public void Set(StatType stat, int value)
        {
            switch (stat)
            {
                case StatType.Strength: Strength = value; break;
                case StatType.Dexterity: Dexterity = value; break;
                case StatType.Vitality: Vitality = value; break;
                case StatType.Intelligence: Intelligence = value; break;
                case StatType.Wisdom: Wisdom = value; break;
                case StatType.Willpower: Willpower = value; break;
                default: throw new ArgumentOutOfRangeException(nameof(stat));
            }
        }

        public bool Equals(BaseStatBlock other)
        {
            return Strength == other.Strength
                && Dexterity == other.Dexterity
                && Vitality == other.Vitality
                && Intelligence == other.Intelligence
                && Wisdom == other.Wisdom
                && Willpower == other.Willpower;
        }

        public override bool Equals(object obj)
        {
            return obj is BaseStatBlock other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Strength, Dexterity, Vitality, Intelligence, Wisdom, Willpower);
        }
    }
}
