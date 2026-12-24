using System;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>How long the field takes to go dark and to come back when the watch goes to another place (seconds of real time).</summary>
    [Serializable]
    public struct FadeTimes
    {
        [Tooltip("From the last place's picture to black; 0 is black at once.")]
        [Min(0f)]
        public float OutSeconds;
        [Tooltip("From black to the new place; 0 shows it at once.")]
        [Min(0f)]
        public float InSeconds;

        /// <summary>Both 0: the new place is there in the frame of the switch, as without a fade.</summary>
        public bool IsCut => OutSeconds <= 0f && InSeconds <= 0f;
    }
}
