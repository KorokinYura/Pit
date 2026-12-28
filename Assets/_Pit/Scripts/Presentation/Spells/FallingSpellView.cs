using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Spells
{
    /// <summary>The drawn objects of one cast whose area falls from above. Plain data: <see cref="FallingSpells"/> builds, moves and plays it.</summary>
    public sealed class FallingSpellView : IView
    {
        public FallingSpellView(GameObject root, SpriteRenderer circle, SpriteRenderer fall)
        {
            Root = root;
            Circle = circle;
            Fall = fall;
        }

        /// <summary>On the ground in the middle of the area.</summary>
        public GameObject Root { get; }

        /// <summary>The mark on the ground (SkillAsset.CastCircle).</summary>
        public SpriteRenderer Circle { get; }

        /// <summary>What falls (SkillAsset.FallClip); off until its first frame is due.</summary>
        public SpriteRenderer Fall { get; }

        /// <summary>The circle's frames, spread over the cast; null for a skill without them.</summary>
        public Sprite[]? CircleClip { get; set; }

        /// <summary>Null for a skill from which nothing falls.</summary>
        public SpriteClip? FallClip { get; set; }

        /// <summary>The swing it shows (Swing.StartTick): another one starts it anew.</summary>
        public uint SwingStart { get; set; }

        /// <summary>When the cast began, in the presentation's (scaled) seconds.</summary>
        public float CastStart { get; set; }

        /// <summary>From the cast's start to its impact.</summary>
        public float CastSeconds { get; set; }

        /// <summary>The frame last written to <see cref="Circle"/>; -1 for none.</summary>
        public int CircleFrame { get; set; }

        /// <summary>The frame last written to <see cref="Fall"/>; -1 while it is off.</summary>
        public int FallFrame { get; set; }

        /// <summary>Where the area would have fallen a tick before <see cref="Current"/>, local to the location.</summary>
        public float2 Previous { get; set; }

        /// <summary>Where the area would fall now, local to the location.</summary>
        public float2 Current { get; set; }

        /// <summary>The tick <see cref="Current"/> was read in.</summary>
        public uint Tick { get; set; }

        /// <summary>The root's place last written, in the view root's space.</summary>
        public Vector3 Position { get; set; }
    }
}
