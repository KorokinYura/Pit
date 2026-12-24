using System;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Where a water ends and how high its bank is. Not its cells decide, or their corners would show, but at each point the share
    /// of water among the cells around it, the nearer the more, plus some noise: above a half there is water.
    /// </summary>
    [Serializable]
    public struct WaterEdge
    {
        [Tooltip("How far around a point cells count (in cells). The farther, the rounder the corners, and the farther from the shore the water still gets darker; a water one cell wide falls apart into puddles.")]
        [Range(1f, 3f)]
        public float Reach;
        [Tooltip("The same for how shallow the water is: wider, so a ford goes over into the deep slowly.")]
        [Range(1f, 6f)]
        public float ShallowReach;
        [Tooltip("The noise that frays the shore in patches: the most it adds to the share or takes from it.")]
        [Range(0f, 0.4f)]
        public float PatchNoise;
        [Tooltip("The size of those patches (art pixels along the screen and up it), at least 1.")]
        public Vector2 PatchSize;
        [Tooltip("The finer noise that frays the shore pixel by pixel: the most it adds or takes.")]
        [Range(0f, 0.2f)]
        public float OwnNoise;
        [Tooltip("How high the earth bank stands over the water under the far shore (art pixels).")]
        [Range(1f, 12f)]
        public float BankHeight;
    }
}
