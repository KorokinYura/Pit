using System.Collections.Generic;
using UnityEngine;

namespace Pit.Tests.Balance
{
    /// <summary>
    /// The scenarios the balance report plays with the shipped content and config, and how long and with which seeds.
    /// Test-only: nothing in the game reads it.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Balance Scenarios")]
    public sealed class BalanceScenarioSet : ScriptableObject
    {
        [Min(0.01f)]
        public float Hours = 2f;
        public List<int> Seeds = new List<int> { 1, 2, 3 };
        [Min(1)]
        [Tooltip("Every this many game minutes every character unloads its inventory into the stash.")]
        public int UnloadEveryMinutes = 10;
        public List<BalanceScenario> Scenarios = new List<BalanceScenario>();
    }
}
