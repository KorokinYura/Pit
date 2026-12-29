using System;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>The part of an <see cref="AreaClip"/> that stands on one strip of ground.</summary>
    [Serializable]
    public sealed class AreaStrip
    {
        [Tooltip("Where it stands and sorts among the units: up the screen from the area's middle, in the view's units (the art's pixels by its pixels per unit).")]
        public float Place;
        [Tooltip("Pivot at the place above.")]
        public Sprite[] Frames = Array.Empty<Sprite>();
    }
}
