using System;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>How far the tall grass gives way around a figure, past what is drawn of it (units).</summary>
    [Serializable]
    public struct PressReach
    {
        [Tooltip("How far the pressed patch reaches past the figure on each side.")]
        [Min(0f)]
        public float Aside;
        [Tooltip("How far it reaches up the screen, from the feet of who stands and from the top of what lies: the grass there too may be drawn over it (GrassWideZoom).")]
        [Min(0.01f)]
        public float Behind;
        [Tooltip("How far it reaches down the screen, toward the viewer.")]
        [Min(0.01f)]
        public float Before;
    }
}
