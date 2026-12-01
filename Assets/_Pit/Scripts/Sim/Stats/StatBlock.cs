using System;

namespace Pit.Sim.Stats
{
    /// <summary>One value per <see cref="StatType"/>. Used for base stats, growth and final stats.</summary>
    [Serializable]
    public struct StatBlock
    {
        public int MaxHp;
        public int Attack;
        public int Defense;
        public int DebuffResist;
        public int AttackSpeed;
        public int MoveSpeed;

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
                default: throw new ArgumentOutOfRangeException(nameof(stat));
            }
        }
    }
}
