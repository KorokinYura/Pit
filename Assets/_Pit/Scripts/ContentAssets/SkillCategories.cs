using System.Collections.Generic;

namespace Pit.ContentAssets
{
    /// <summary>The skill categories of each kind in the skills window's order, and their headers' names.</summary>
    public sealed class SkillCategories
    {
        private readonly SkillCategory[] _active = { SkillCategory.Physical, SkillCategory.Magic, SkillCategory.Buff, SkillCategory.Debuff, SkillCategory.Toggle };
        private readonly SkillCategory[] _passive = { SkillCategory.Class, SkillCategory.Weapon, SkillCategory.Items };

        /// <summary>The active skills' categories, in order.</summary>
        public IReadOnlyList<SkillCategory> Active => _active;

        /// <summary>The passive skills' categories, in order.</summary>
        public IReadOnlyList<SkillCategory> Passive => _passive;

        public IReadOnlyList<SkillCategory> Of(bool isPassive)
        {
            return isPassive ? _passive : _active;
        }

        /// <summary>A header's name; "Other" for none of them.</summary>
        public string NameOf(SkillCategory category)
        {
            return category switch
            {
                SkillCategory.Physical => "Physical",
                SkillCategory.Magic => "Magic",
                SkillCategory.Buff => "Buffs",
                SkillCategory.Debuff => "Debuffs",
                SkillCategory.Toggle => "Toggles",
                SkillCategory.Class => "Class",
                SkillCategory.Weapon => "Weapon",
                SkillCategory.Items => "Items",
                _ => "Other",
            };
        }
    }
}
