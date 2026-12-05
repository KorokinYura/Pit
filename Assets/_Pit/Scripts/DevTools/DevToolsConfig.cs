using UnityEngine;
using UnityEngine.UIElements;

namespace Pit.DevTools
{
    /// <summary>Every tuning and look-and-feel value of the debug panel.</summary>
    [CreateAssetMenu(menuName = "Pit/Dev Tools Config")]
    public sealed class DevToolsConfig : ScriptableObject
    {
        [Tooltip("How many times a second the panel reads the world and refreshes its texts.")]
        public int RefreshPerSecond;
        [Tooltip("How many of the newest rejected commands the panel lists.")]
        public int RejectionCount;
        [Tooltip("The panel's look: position, size, colors, spacing.")]
        public StyleSheet Style = null!;
    }
}
