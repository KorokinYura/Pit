using System;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>A skill a class learns: free when it costs no gold and needs no book.</summary>
    [Serializable]
    public sealed class LearnableSkillEntry
    {
        public SkillAsset? Skill;
        [Min(1)]
        public int Level = 1;
        [Min(0)]
        public int GoldCost;
        [Tooltip("A skill book taken from the character's inventory, or from the stash in the hub; empty for none.")]
        public ItemAsset? Book;
    }
}
