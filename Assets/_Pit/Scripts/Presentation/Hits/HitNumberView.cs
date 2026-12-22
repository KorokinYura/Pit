using Pit.Presentation.PixelFont;
using UnityEngine;

namespace Pit.Presentation.Hits
{
    /// <summary>
    /// The drawn object of one damage or heal number: a <see cref="PixelText"/> on its root. Plain data:
    /// <see cref="HitNumbers"/> styles, moves and fades it.
    /// </summary>
    public sealed class HitNumberView : IView
    {
        public HitNumberView(GameObject root, PixelText text)
        {
            Root = root;
            Text = text;
        }

        /// <summary>Stands in the view root's space; scaled to the number's size.</summary>
        public GameObject Root { get; }

        public PixelText Text { get; }

        /// <summary>Where the number appeared, in the view root's space.</summary>
        public Vector3 Start { get; set; }

        /// <summary>The time (scaled seconds) the number appeared.</summary>
        public float StartTime { get; set; }

        /// <summary>The alpha of the number's color; the fade scales it down to 0.</summary>
        public float Alpha { get; set; }

        /// <summary>Switching damage or heal numbers off releases only the numbers of that kind.</summary>
        public NumberKind Kind { get; set; }
    }
}
