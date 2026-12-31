using System.Collections.Generic;
using Pit.Sim.Economy;

namespace Pit.UI.Tavern
{
    /// <summary>The tavern's read: the classes in the content's order, the economy's rules, how many characters exist and the wallet.</summary>
    public sealed class TavernSnapshot
    {
        internal readonly List<ClassFacts> ClassList = new List<ClassFacts>();

        public IReadOnlyList<ClassFacts> Classes => ClassList;

        /// <summary>Default before the rules are read.</summary>
        public EconomyRules Economy { get; internal set; }

        public bool HasEconomy { get; internal set; }

        /// <summary>Every character ever hired, the dead too: what the hire's cost and the starter rule count.</summary>
        public int HiredCount { get; internal set; }

        public long Gold { get; internal set; }

        /// <summary>The wallet's free hires, without the economy's own.</summary>
        public int FreeHires { get; internal set; }
    }
}
