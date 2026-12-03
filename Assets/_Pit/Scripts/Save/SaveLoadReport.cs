using System.Collections.Generic;

namespace Pit.Save
{
    /// <summary>What a load had to leave out or change, one line per problem; empty when the save loaded as it was.</summary>
    public sealed class SaveLoadReport
    {
        public SaveLoadReport(IReadOnlyList<string> warnings)
        {
            Warnings = warnings;
        }

        public IReadOnlyList<string> Warnings { get; }
    }
}
