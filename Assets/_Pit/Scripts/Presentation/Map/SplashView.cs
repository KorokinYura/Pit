using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>One splash in the shallows and the clip it plays; <see cref="WaterSteps"/> plays it.</summary>
    public sealed class SplashView : IView
    {
        public SplashView(GameObject root, SpriteRenderer renderer)
        {
            Root = root;
            Renderer = renderer;
        }

        public GameObject Root { get; }

        public SpriteRenderer Renderer { get; }

        /// <summary>The clip it plays, or played last in the pool; null until it is first shown.</summary>
        public SpriteClip? Clip { get; set; }

        /// <summary>When the clip started, in the presentation's (scaled) seconds.</summary>
        public float StartTime { get; set; }

        /// <summary>The frame of the clip last written to the renderer.</summary>
        public int Frame { get; set; }
    }
}
