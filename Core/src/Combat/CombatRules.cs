using System;
using Pit.Core.Content;
using Pit.Core.Sim;

namespace Pit.Core.Combat
{
    public static class CombatRules
    {
        /// <summary>max(1, attack * pct / 100 - defense); 0 when pct == 0.</summary>
        public static int Damage(int attack, int damagePercent, int defense)
        {
            if (damagePercent <= 0) return 0;
            return Math.Max(1, attack * damagePercent / 100 - defense);
        }

        /// <summary>Basic attacks scale with attack speed (percent, 100 = normal); other skills use the raw cooldown.
        /// A non-positive attack speed is treated as normal (100).</summary>
        public static int CooldownTicks(SkillDef s, bool isBasicAttack, int attackSpeed)
        {
            if (!isBasicAttack) return s.CooldownTicks;
            if (attackSpeed <= 0) attackSpeed = 100;
            return s.CooldownTicks * 100 / attackSpeed;
        }

        /// <summary>Ticks per move step, at least 1. A non-positive move speed is treated as normal (100).</summary>
        public static int MoveIntervalTicks(int moveSpeed)
        {
            if (moveSpeed <= 0) moveSpeed = 100;
            return Math.Max(1, SimConstants.BaseMoveIntervalTicks * 100 / moveSpeed);
        }
    }
}
