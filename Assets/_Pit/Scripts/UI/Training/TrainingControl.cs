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
        [Tooltip("It only leads to the village: the plate leaves it out while a living character is there.")]
        public bool LeadsToVillage;
        [Tooltip("It works only with a living character in the village: the plate leaves it out until one is there.")]
        public bool WorksInVillage;
        [Tooltip("It does nothing with nobody selected: the plate leaves it out until somebody is.")]
        public bool NeedsSelected;
        [Tooltip("It selects a character: the plate leaves it out while one is selected.")]
        public bool UntilSelected;
        [Tooltip("It brings into the stash what the quest before this one gave: the plate leaves it out once the stash holds all of it.")]
        public bool UntilMaterialsStored;
        [Tooltip("It recalls who is out: the plate leaves it out unless one of the player's groups is in a location, watched or not, a wiped-out one too.")]
        public bool WhileGroupIsOut;
        [Tooltip("The quest's objective it serves, counted from 1: the plate leaves it out once that is met. 0: the whole step.")]
        [Min(0)]
        public int Objective;
    }
}
