using System;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The rings a fish leaves on deep water. No script runs for them: the shader takes them from chance and the clock, at most one
    /// on each piece of the map, 128 by 64 art pixels.
    /// </summary>
    [Serializable]
    public struct WaterRings
    {
        [Tooltip("How many times each piece of the map may get a ring until the wind's clock starts again (Wind.ClockPeriod, about 63 seconds): a whole number, so nothing jumps then.")]
        [Range(1, 26)]
        public int Rounds;
        [Tooltip("The chance that it gets one in a round.")]
        [Range(0f, 1f)]
        public float Chance;
        [Tooltip("How long a ring grows until it is gone (seconds); longer than its round is cut to it.")]
        [Range(0.5f, 5f)]
        public float Seconds;
        [Tooltip("How far it grows along the screen (art pixels), up it half as far. Farther ones would leave their piece of the map.")]
        [Range(8f, 30f)]
        public float Reach;
    }
}
