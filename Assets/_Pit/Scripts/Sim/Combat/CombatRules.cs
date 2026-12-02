using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Combat
{
    /// <summary>Singleton with combat balance values and formulas.</summary>
    public struct CombatRules : IComponentData
    {
        /// <summary>Lowest damage a hit with a non-zero damage percent deals, however high the defense.</summary>
        public int MinDamage;

        /// <summary>attack * damagePercent / 100 - defense, at least MinDamage; a skill without damage deals 0.</summary>
        public int CalculateDamage(int attack, int damagePercent, int defense)
        {
            if (damagePercent == 0)
            {
                return 0;
            }

            return math.max(MinDamage, attack * damagePercent / 100 - defense);
        }

        /// <summary>maxHp * healPercent / 100, at least 1 for a skill that heals; 0 for one that doesn't.</summary>
        public int CalculateHeal(int maxHp, int healPercent)
        {
            return healPercent <= 0 ? 0 : math.max(1, maxHp * healPercent / 100);
        }

        /// <summary>
        /// Basic attacks speed up with AttackSpeed (percent, 100 = base, never below StatRules.MinSpeedPercent);
        /// other skills keep their base cooldown.
        /// </summary>
        public int CalculateCooldownTicks(int baseCooldownTicks, bool isBasicAttack, int attackSpeed)
        {
            return isBasicAttack ? baseCooldownTicks * 100 / attackSpeed : baseCooldownTicks;
        }
    }
}
