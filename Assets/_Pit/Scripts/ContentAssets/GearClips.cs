using System;
using System.Collections.Generic;

namespace Pit.ContentAssets
{
    /// <summary>
    /// The four clips of a piece of gear drawn over a body. A gear layer plays the body's clip and frame, so each clip has
    /// exactly as many frames as the body's (its own frame rate is not used).
    /// </summary>
    [Serializable]
    public sealed class GearClips
    {
        public SpriteClip Idle = new SpriteClip();
        public SpriteClip Walk = new SpriteClip();
        public SpriteClip Attack = new SpriteClip();
        public SpriteClip Die = new SpriteClip();

        /// <summary>No frames in any clip: the gear has no look of this kind.</summary>
        public bool IsEmpty => IsBlank(Idle) && IsBlank(Walk) && IsBlank(Attack) && IsBlank(Die);

        /// <summary>
        /// Every clip complete and as long as the body's matching clip, so the gear can play the body's frames.
        /// </summary>
        public bool Fits(BodyLook body) => Misfits(body).Count == 0;

        /// <summary>The names of the clips that don't fit the body: missing, incomplete or of another frame count.</summary>
        public IReadOnlyList<string> Misfits(BodyLook body)
        {
            var misfits = new List<string>();
            AddIfMisfit(misfits, "Idle", Idle, body.Idle);
            AddIfMisfit(misfits, "Walk", Walk, body.Walk);
            AddIfMisfit(misfits, "Attack", Attack, body.Attack);
            AddIfMisfit(misfits, "Die", Die, body.Die);
            return misfits;
        }

        private bool IsBlank(SpriteClip? clip) => clip == null || (clip.Front.Length == 0 && clip.Back.Length == 0);

        private void AddIfMisfit(List<string> misfits, string name, SpriteClip? clip, SpriteClip body)
        {
            if (clip == null || !clip.IsComplete || clip.Front.Length != body.Front.Length)
            {
                misfits.Add(name);
            }
        }
    }
}
