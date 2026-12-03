using System.Collections.Generic;

namespace Pit.Save.Records
{
    /// <summary>A taken quest.</summary>
    public sealed class QuestRecord
    {
        public int QuestId;
        /// <summary>The progress of each objective, in the quest's objective order.</summary>
        public List<int> Progress = new List<int>();
    }
}
