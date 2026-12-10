using System;
using UnityEngine;

namespace Pit.UI
{
    /// <summary>The background color of a skill's slot by the skill's role (not by its kind, physical or magic).</summary>
    [Serializable]
    public struct SkillRoleColors
    {
        [Tooltip("It targets an enemy.")]
        public Color Attack;
        [Tooltip("It targets its user or the user's group.")]
        public Color Buff;
        [Tooltip("It targets an ally.")]
        public Color Support;
        [Tooltip("A passive skill, whatever its target.")]
        public Color Passive;

        public readonly Color Of(SkillRole role)
        {
            return role switch
            {
                SkillRole.Attack => Attack,
                SkillRole.Buff => Buff,
                SkillRole.Support => Support,
                SkillRole.Passive => Passive,
                _ => throw new ArgumentOutOfRangeException(nameof(role), role, "No color for the role."),
            };
        }
    }
}
