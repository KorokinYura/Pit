using UnityEngine;

namespace Pit.DevTools
{
    /// <summary>Unity's own time scale.</summary>
    public sealed class UnityTimeScale : ITimeScale
    {
        public void Set(float scale)
        {
            Time.timeScale = scale;
        }
    }
}
