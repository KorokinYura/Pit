using UnityEngine;

namespace Pit.App
{
    /// <summary>The autosave's clock: <see cref="Time.unscaledTime"/>.</summary>
    public sealed class UnityTime : ISaveClock
    {
        public float Now => Time.unscaledTime;
    }
}
