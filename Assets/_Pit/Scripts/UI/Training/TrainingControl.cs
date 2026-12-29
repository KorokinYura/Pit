using System;
using UnityEngine;

namespace Pit.UI.Training
{
    /// <summary>A line of the quest plate: a key or a mouse button and what it does.</summary>
    [Serializable]
    public sealed class TrainingControl
    {
        [Tooltip("The input action as \"Map/Action\", such as World/Order; the plate shows its first binding.")]
        public string Action = "";
        [Tooltip("What it does, in a few words that fit the plate's width beside the key.")]
        public string Text = "";
        [Tooltip("It does nothing while the character is on autobattle: an order, or a skill used by hand. The plate then says how to end autobattle instead.")]
        public bool NeedsManual;
        [Tooltip("It only leads to the location of the quest's objective: the plate leaves it out while the watched group is there.")]
        public bool LeadsToObjective;
    }
}
