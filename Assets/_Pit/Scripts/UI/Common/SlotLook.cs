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

        public SlotLook(Sprite? icon, Color back, int count, float cooldownLeft, bool isDimmed)
        {
            Icon = icon;
            Back = back;
            Count = count;
            CooldownLeft = cooldownLeft;
            IsDimmed = isDimmed;
        }
    }
}
