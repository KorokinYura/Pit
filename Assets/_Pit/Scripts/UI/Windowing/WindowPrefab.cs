using System;
using UnityEngine;

namespace Pit.UI.Windowing
{
    /// <summary>The prefab of one window id.</summary>
    [Serializable]
    public struct WindowPrefab
    {
        public WindowId Id;
        [Tooltip("The window, anchored and sized on the canvas in art pixels.")]
        public WindowView Prefab;
    }
}
