using System;
using UnityEngine;

namespace Pit.UI
{
    /// <summary>The colors of a skill's tooltip lines by what a line says, so the eye finds one among them.</summary>
    [Serializable]
    public struct SkillLineColors
    {
        [Tooltip("\"Level 2\".")]
        public Color Level;
        [Tooltip("What it does: whom it hits, damage, healing, effects, a passive's bonuses.")]
        public Color Gain;
        [Tooltip("How long its effect lasts.")]
        public Color Duration;
        [Tooltip("How it is used: its range or radius, that it is aimed, that it stays on.")]
        public Color Use;
        [Tooltip("What it costs or drains, and at how much mana a sleeping toggle wakes.")]
        public Color Mana;
        public Color Cooldown;
    }
}
