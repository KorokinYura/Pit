using System;
using UnityEngine;

namespace Pit.UI
{
    /// <summary>
    /// The colors of the lines a skill or an item gives by what a line says, the same in both (Yura, 2026-12-26), so the eye
    /// finds one among them.
    /// </summary>
    [Serializable]
    public struct LineColors
    {
        [Tooltip("\"Level 2\".")]
        public Color Level;
        [Tooltip("What it does: whom it hits, damage, healing, effects, a passive's bonuses, an item's stats.")]
        public Color Gain;
        [Tooltip("How long its effect lasts.")]
        public Color Duration;
        [Tooltip("How far it reaches: its range or radius.")]
        public Color Use;
        [Tooltip("What it costs or drains, and at how much mana a sleeping toggle wakes.")]
        public Color Mana;
        [Tooltip("How long it is cast, and its cooldown.")]
        public Color Cooldown;
    }
}
