using System;
using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Presentation.Hits
{
    /// <summary>
    /// One drawn effect, or one part of an area's or of a light's on a unit (<see cref="AreaClip"/>), and the frames it plays;
    /// <see cref="HitEffects"/> plays it.
    /// </summary>
    public sealed class HitEffectView : IView
    {
        public HitEffectView(GameObject root, SpriteRenderer renderer)
        {
            Root = root;
            Renderer = renderer;
            OwnMaterial = renderer.sharedMaterial;
        }

        public GameObject Root { get; }

        public SpriteRenderer Renderer { get; }

        /// <summary>The material the renderer came with, for every effect over the units.</summary>
        public Material OwnMaterial { get; }

        /// <summary>The frames it plays, or played last in the pool; empty until it is first shown.</summary>
        public Sprite[] Frames { get; set; } = Array.Empty<Sprite>();

        /// <summary>How fast it plays them.</summary>
        public float FramesPerSecond { get; set; }

        /// <summary>Whether it stands for its effect in the count: of an area's parts one does.</summary>
        public bool IsCounted { get; set; }

        /// <summary>When the frames started, in the presentation's (scaled) seconds.</summary>
        public float StartTime { get; set; }

        /// <summary>Which of the frames was last written to the renderer.</summary>
        public int Frame { get; set; }
    }
}
