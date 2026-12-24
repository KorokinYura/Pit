using System;
using UnityEngine;

namespace Pit.Presentation.Follow
{
    /// <summary>How long the camera glides to another character of the same place, by how far it has to go (seconds of real time).</summary>
    [Serializable]
    public struct GlideTimes
    {
        [Tooltip("To a character right beside. This and the next 0: no glide of its own, the follow camera's damping brings it there.")]
        [Min(0f)]
        public float NearSeconds;
        [Tooltip("To one as far as the distance below, or farther.")]
        [Min(0f)]
        public float FarSeconds;
        [Tooltip("The distance the longest glide starts at, in cells; a shorter way takes a time in between.")]
        [Min(1f)]
        public float FarDistance;

        /// <summary>The time for a way of so many cells.</summary>
        public float SecondsFor(float cells)
        {
            return FarDistance > 0f ? Mathf.Lerp(NearSeconds, FarSeconds, cells / FarDistance) : FarSeconds;
        }
    }
}
