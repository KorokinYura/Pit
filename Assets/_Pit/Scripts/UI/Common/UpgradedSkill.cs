using Pit.Sim.Content;
using Pit.Sim.Skills;

namespace Pit.UI.Common
{
    /// <summary>A skill, what a character's working upgrades add to it and which of them names it (<see cref="SkillUser"/>).</summary>
    public struct UpgradedSkill
    {
        public ContentId Skill;
        public SkillBonus Bonus;
        /// <summary>The upgrade whose name the skill has now (ContentAssetIndex.UpgradedName); None: the skill keeps its own.</summary>
        public ContentId NamedBy;
    }
}
