using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>A set bonus: the stat changes while at least <see cref="Pieces"/> of the set's items are worn.</summary>
    [Serializable]
    public sealed class SetStepEntry
    {
        [Min(1)]
        public int Pieces = 2;
        public List<StatModifierEntry> Modifiers = new List<StatModifierEntry>();
    }
}
