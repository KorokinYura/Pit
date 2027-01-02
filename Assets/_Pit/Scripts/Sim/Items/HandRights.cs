using System;
using Pit.Sim.Content;
using Pit.Sim.Skills;

namespace Pit.Sim.Items
{
    /// <summary>
    /// What a character's known skills let its hands hold beside each other (EquipmentFit.AreHandsValid, EquipmentFit.RightsOf);
    /// <c>default</c> is a character without such a skill.
    /// </summary>
    public struct HandRights : IEquatable<HandRights>
    {
        /// <summary>A one-handed weapon in the off hand (SkillBlob.AllowsDualWield).</summary>
        public bool DualWield;
        /// <summary>The two-handed weapons that leave the off hand to a shield (SkillBlob.ShieldBeside); None for none.</summary>
        public WeaponType ShieldBeside;

        /// <summary>These rights and what one more known skill gives.</summary>
        public readonly HandRights With(ref SkillBlob skill)
        {
            return new HandRights { DualWield = DualWield || skill.AllowsDualWield, ShieldBeside = ShieldBeside | skill.ShieldBeside };
        }

        public readonly bool Equals(HandRights other)
        {
            return DualWield == other.DualWield && ShieldBeside == other.ShieldBeside;
        }

        public override readonly bool Equals(object obj)
        {
            return obj is HandRights other && Equals(other);
        }

        public override readonly int GetHashCode()
        {
            return HashCode.Combine(DualWield, (int)ShieldBeside);
        }
    }
}
