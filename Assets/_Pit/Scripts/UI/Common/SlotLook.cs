using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>What a <see cref="SlotView"/> draws.</summary>
    public readonly struct SlotLook
    {
        /// <summary>A <see cref="Count"/> that is not drawn.</summary>
        public const int NoCount = -1;

        public readonly Sprite? Icon;
        public readonly Color Back;
        public readonly int Count;
        /// <summary>The share of the cooldown left: 1 just used, 0 ready.</summary>
        public readonly float CooldownLeft;
        public readonly bool IsDimmed;
        /// <summary>The player's lock.</summary>
        public readonly bool IsLocked;
        /// <summary>A recipe the player knows already.</summary>
        public readonly bool IsKnown;
        /// <summary>In place of the icon of an empty slot: what goes into it.</summary>
        public readonly Sprite? Silhouette;
        /// <summary>The item's enhancement level, drawn as +N in place of the count; 0 for none.</summary>
        public readonly int Level;
        /// <summary>A skill's level, drawn as N where an item's +N goes; 0 for none.</summary>
        public readonly int SkillLevel;

        public SlotLook(Sprite? icon, Color back, int count, float cooldownLeft, bool isDimmed, bool isLocked = false, Sprite? silhouette = null, int level = 0, int skillLevel = 0, bool isKnown = false)
        {
            SkillLevel = skillLevel;
            Icon = icon;
            Back = back;
            Count = count;
            CooldownLeft = cooldownLeft;
            IsDimmed = isDimmed;
            IsLocked = isLocked;
            IsKnown = isKnown;
            Silhouette = silhouette;
            Level = level;
        }
    }
}
