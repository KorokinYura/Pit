namespace Pit.UI.Wiki
{
    /// <summary>What the content gives an enemy type, in whole points.</summary>
    public readonly struct EnemyNumbers
    {
        public readonly int Health;
        public readonly int Attack;
        public readonly int MagicAttack;
        public readonly int Defense;
        public readonly int MagicDefense;
        public readonly int Experience;
        public readonly int GoldMin;
        public readonly int GoldMax;
        public readonly bool AttacksFirst;

        public EnemyNumbers(int health, int attack, int magicAttack, int defense, int magicDefense, int experience, int goldMin, int goldMax, bool attacksFirst)
        {
            Health = health;
            Attack = attack;
            MagicAttack = magicAttack;
            Defense = defense;
            MagicDefense = magicDefense;
            Experience = experience;
            GoldMin = goldMin;
            GoldMax = goldMax;
            AttacksFirst = attacksFirst;
        }
    }
}
