using System;
using UnityEngine;

namespace Pit.Authoring.ContentAssets
{
    /// <summary>A skill a class learns in the hub: free when it costs no gold and needs no book.</summary>
    [Serializable]
    public sealed class LearnableSkillEntry
    {
        public SkillAsset? Skill;
        [Min(1)]
        public int Level = 1;
        [Min(0)]
        public int GoldCost;
        [Tooltip("A skill book taken from the stash; empty for none.")]
        public ItemAsset? Book;
    }
}
