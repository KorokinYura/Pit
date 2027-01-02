using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// The clips of a piece of gear drawn over a body. A gear layer plays the body's clip and frame, so each clip has
    /// exactly as many frames as the body's (its own frame rate is not used). Whoever wears a piece without the clip of a motion
    /// strikes instead.
    /// </summary>
    [Serializable]
    public sealed class GearClips
    {
        public SpriteClip Idle = new SpriteClip();
        [Tooltip("Empty: whoever wears it stands idle between strikes.")]
        public SpriteClip Ready = new SpriteClip();
        [Tooltip("Empty: whoever wears it shows no block and no parry.")]
        public SpriteClip Block = new SpriteClip();
        public SpriteClip Walk = new SpriteClip();
        public SpriteClip Die = new SpriteClip();
        [Tooltip("One clip for each motion; Strike is needed. Their hit frames are the body's.")]
        public List<SwingClip> Swings = new List<SwingClip>();

        /// <summary>No frames in any clip: the gear has no look of this kind.</summary>
        public bool IsEmpty => IsBlank(Idle) && IsBlank(Ready) && IsBlank(Block) && IsBlank(Walk) && IsBlank(Die) && Swings.TrueForAll(swing => IsBlank(swing.Clip));

        /// <summary>The clip of a motion; null when the gear has none.</summary>
        public SpriteClip? SwingOf(SwingMotion motion)
        {
            foreach (var swing in Swings)
            {
                if (swing.Motion == motion && !IsBlank(swing.Clip))
                {
                    return swing.Clip;
                }
            }

            return null;
        }

        /// <summary>
        /// The names of the clips that don't fit the body: missing, incomplete or of another frame count. Only idle, walk, die and
        /// the strike can't be missing; a clip the body lacks is never played, so it always fits.
        /// </summary>
        public IReadOnlyList<string> Misfits(BodyLook body)
        {
            var misfits = new List<string>(VillagerMisfits(body));
            AddIfMisfit(misfits, nameof(Die), Die, body.Die);
            if (!IsBlank(Ready) && !IsBlank(body.Ready))
            {
                AddIfMisfit(misfits, nameof(Ready), Ready, body.Ready);
            }

            if (!IsBlank(Block) && !IsBlank(body.Block))
            {
                AddIfMisfit(misfits, nameof(Block), Block, body.Block);
            }

            foreach (var swing in body.Swings)
            {
                var clip = SwingOf(swing.Motion);
                if (clip != null || swing.Motion == SwingMotion.Strike)
                {
                    AddIfMisfit(misfits, swing.Motion.ToString(), clip, swing.Clip);
                }
            }

            return misfits;
        }

        /// <summary>The same for a villager, who only stands and walks: its idle and walk.</summary>
        public IReadOnlyList<string> VillagerMisfits(BodyLook body)
        {
            var misfits = new List<string>();
            AddIfMisfit(misfits, nameof(Idle), Idle, body.Idle);
            AddIfMisfit(misfits, nameof(Walk), Walk, body.Walk);
            return misfits;
        }

        private bool IsBlank(SpriteClip clip) => clip.Frames.Length == 0;

        private void AddIfMisfit(List<string> misfits, string name, SpriteClip? clip, SpriteClip body)
        {
            if (clip == null || !clip.IsComplete || clip.Frames.Length != body.Frames.Length)
            {
                misfits.Add(name);
            }
        }
    }
}
