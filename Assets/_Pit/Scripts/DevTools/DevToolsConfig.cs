using Pit.Sim.Progression;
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
        [Tooltip("How many of the newest rejected commands the window lists (at least 1); at most as many as it has rows.")]
        public int RejectionCount;
        [Tooltip("The most items one click on an item gives (at least 1); a bigger count is clamped to it.")]
        public int MaxGiveCount;
        [Tooltip("The most gold one Add gold gives (at least 1); a bigger number is clamped to it.")]
        public int MaxGiveGold;
        [Tooltip("The most experience one Add XP gives (at least 1, at most what the simulation takes at once, GiveXpRules.MaxAmount); a bigger number is clamped to it. To next level gives what the level still takes, up to GiveXpRules.MaxAmount; above it the command is refused.")]
        public int MaxGiveXp;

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

        /// <summary>The first thing wrong with the rejected commands' count and the gives' caps, naming this asset; "" when nothing is.</summary>
        public string CheckCaps()
        {
            if (RejectionCount < 1)
            {
                return TooLow(nameof(RejectionCount), RejectionCount);
            }

            if (MaxGiveCount < 1)
            {
                return TooLow(nameof(MaxGiveCount), MaxGiveCount);
            }

            if (MaxGiveGold < 1)
            {
                return TooLow(nameof(MaxGiveGold), MaxGiveGold);
            }

            return MaxGiveXp < 1 || MaxGiveXp > GiveXpRules.MaxAmount
                ? $"{name}: MaxGiveXp must be from 1 to {GiveXpRules.MaxAmount}, what one request gives; it is {MaxGiveXp}."
                : "";
        }

        private void OnValidate()
        {
            Report(CheckSpeeds());
            Report(CheckCaps());
        }

        private string TooLow(string field, int value)
        {
            return $"{name}: {field} must be at least 1; it is {value}.";
        }

        private void Report(string problem)
        {
            if (problem.Length > 0)
            {
                Debug.LogError(problem, this);
            }
        }
    }
}
