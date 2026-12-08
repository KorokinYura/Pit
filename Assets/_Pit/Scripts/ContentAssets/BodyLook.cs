using System;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>How a class or an enemy is drawn: its body's clips, the attack frame the hit lands on and a tint.</summary>
    [Serializable]
    public sealed class BodyLook
    {
        public SpriteClip Idle = new SpriteClip();
        public SpriteClip Walk = new SpriteClip();
        public SpriteClip Attack = new SpriteClip();
        public SpriteClip Die = new SpriteClip();
        [Tooltip("The frame of the attack clip (from 0) shown when the hit lands; inside the attack clip.")]
        [Min(0)]
        public int AttackHitFrame;
        [Tooltip("Multiplies the body's colors; white draws the sprites as they are.")]
        public Color Tint = Color.white;

        /// <summary>The attack clip is complete and <see cref="AttackHitFrame"/> is one of its frames.</summary>
        public bool IsAttackComplete => Attack.IsComplete && AttackHitFrame >= 0 && AttackHitFrame < Attack.Frames.Length;
    }
}
