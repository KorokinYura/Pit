using Pit.Sim.Content;
using Pit.Sim.Skills;

namespace Pit.UI.Common
{
    /// <summary>A skill and what a character's working upgrades add to it (<see cref="SkillUser"/>).</summary>
    public struct UpgradedSkill
    {
        public ContentId Skill;
        public SkillBonus Bonus;
    }
}
