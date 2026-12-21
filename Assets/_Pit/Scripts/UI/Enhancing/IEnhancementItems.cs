using Pit.Presentation.Items;
using Pit.Sim.Items;
using Unity.Collections;

namespace Pit.UI.Enhancing
{
    /// <summary>The items an enhancement window takes its item and its scrolls from: a character's, or the stash's.</summary>
    public interface IEnhancementItems
    {
        /// <summary>What the window's title names: the character, or the stash.</summary>
        FixedString64Bytes Name { get; }

        /// <summary>A dead character enhances nothing; the stash is never dead.</summary>
        bool IsDead { get; }

        /// <summary>Changes only with what is in it: the scrolls are looked for again only then.</summary>
        uint Version { get; }

        /// <summary>The slots a scroll may be offered from (a character's bag, the stash's filled slots).</summary>
        int ScrollPlaces { get; }

        /// <summary>
        /// The set pieces their owner wears, which the item's text counts: the character's; the default value for the stash's,
        /// an item of no one's, which counts the selected character's.
        /// </summary>
        WornSets Sets { get; }

        /// <summary>Why an item of elsewhere can't go into the window's places.</summary>
        string OthersRefusal { get; }

        /// <summary>Reads them, if they may have changed. Call after the roster's read of the same frame.</summary>
        void Read();

        /// <summary>What a slot of a container of theirs holds now; empty for none.</summary>
        SlotItem Find(ContainerKind kind, int slot);

        /// <summary>The container slot of one of <see cref="ScrollPlaces"/>, and what it holds.</summary>
        int SlotAt(int place, out SlotItem item);
    }
}
