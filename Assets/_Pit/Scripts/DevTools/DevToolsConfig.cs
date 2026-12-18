using Pit.UI.Windowing;
using UnityEngine;

namespace Pit.DevTools
{
    /// <summary>The dev tools' window and the values of its controls.</summary>
    [CreateAssetMenu(menuName = "Pit/Dev Tools Config")]
    public sealed class DevToolsConfig : ScriptableObject
    {
        [Tooltip("The Debug window; only this config names it, so a release build ships without it.")]
        public WindowView DebugWindowPrefab = null!;
        [Tooltip("The game's speeds to choose from: how many times faster than real time. The first is 1, the speed of a new session, and each is above the last; at most as many as the window has buttons.")]
        public int[] Speeds = { 1 };
        [Tooltip("How many of the newest rejected commands the window lists; at most as many as it has rows.")]
        public int RejectionCount;
        [Tooltip("The most items one Add item gives (at least 1); a bigger count is clamped to it.")]
        public int MaxGiveCount;
        [Tooltip("The most gold one Add gold gives (at least 1); a bigger number is clamped to it.")]
        public int MaxGiveGold;

        /// <summary>What is wrong with <see cref="Speeds"/>, naming this asset; "" when nothing is.</summary>
        public string CheckSpeeds()
        {
            if (Speeds.Length == 0 || Speeds[0] != 1)
            {
                return $"{name}: the first of Speeds must be 1, the speed of a new session.";
            }

            for (int i = 1; i < Speeds.Length; i++)
            {
                if (Speeds[i] <= Speeds[i - 1])
                {
                    return $"{name}: each of Speeds must be above the one before it; {Speeds[i]} follows {Speeds[i - 1]}.";
                }
            }

            return "";
        }

        private void OnValidate()
        {
            string problem = CheckSpeeds();
            if (problem.Length > 0)
            {
                Debug.LogError(problem, this);
            }
        }
    }
}
