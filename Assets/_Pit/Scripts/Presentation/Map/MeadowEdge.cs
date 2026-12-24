using System;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Where a kind of grass ends. Not its cells decide, or their corners would show, but at each clump's own foot the share of
    /// that grass among the cells around it, plus some noise: above a half the clump stands.
    /// </summary>
    [Serializable]
    public struct MeadowEdge
    {
        [Tooltip("How far around a foot cells count (in cells), the nearer the more. The farther, the rounder the corners and the wider the slope of the heights; at 0.75 only the cell itself and its next neighbor count, so the sides are straight.")]
        [Range(0.75f, 3f)]
        public float Reach;
        [Tooltip("The noise that frays the edge in patches (PresentationConfig.GrassPatchSize): the most it adds to the share or takes from it.")]
        [Range(0f, 0.4f)]
        public float PatchNoise;
        [Tooltip("The most each clump's own noise adds to the share or takes from it.")]
        [Range(0f, 0.4f)]
        public float OwnNoise;
        [Tooltip("The share of its height a clump has at the very edge; it grows from there to the whole height where nothing else is within reach.")]
        [Range(0.1f, 1f)]
        public float EdgeHeight;
    }
}
