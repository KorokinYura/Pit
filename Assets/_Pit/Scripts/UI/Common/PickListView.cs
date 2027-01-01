using System;
using Pit.Presentation.Items;
using TMPro;

namespace Pit.UI.Common
{
    /// <summary>
    /// The drawing of a <see cref="PickList"/> (the shop's tabs, the forge's Dismantle tab): its scrolled
    /// <see cref="SlotGrid"/> of pooled slots and its "N/M" count. Decision 26's places: the lines, then empty slots to the
    /// end of the row holding the next line's place, at least the slots shown at once, at most the capacity, so the bar
    /// scrolls only over lines and the room for one more. It writes only what changed and decides nothing.
    /// </summary>
    public sealed class PickListView
    {
        private readonly TMP_Text _count;
        private readonly UiConfig _config;
        private readonly SlotLooks _looks;
        private readonly int _columns;
        // As last drawn; -1 for nothing since it was made or forgotten.
        private int _lines = -1;
        private int _capacity = -1;

        /// <param name="grid">Attached with <paramref name="columns"/> columns.</param>
        public PickListView(SlotGrid grid, TMP_Text count, int columns, UiConfig config, SlotLooks looks)
        {
            Grid = grid;
            _count = count;
            _columns = columns;
            _config = config;
            _looks = looks;
            count.color = config.TextColor;
        }

        public SlotGrid Grid { get; }

        /// <summary>Its lines from the first slot, then empty slots up to its places' end; only when they or their looks changed.</summary>
        public void Draw(PickList list, ItemPlace place)
        {
            // Both versions only grow, so their sum changes when either did.
            if (!Grid.Place(Places(list), list.Version + _looks.Version))
            {
                return;
            }

            for (int i = 0; i < Grid.ViewCount; i++)
            {
                int line = Grid.PlaceOf(i);
                if (line < 0)
                {
                    continue;
                }

                if (line < list.Lines.Count)
                {
                    var listed = list.Lines[line];
                    var seen = listed.Seen;
                    Grid.ViewAt(i).ShowAt(new SlotItem(seen.Id, listed.Count, seen.Instance, seen.Level, false), place, false);
                }
                else
                {
                    Grid.ViewAt(i).ShowAt(default, place, false);
                }
            }
        }

        /// <summary>Scrolls by the fewest whole rows that show a line (decision 27).</summary>
        public void Reveal(PickList list, int line)
        {
            Grid.Reveal(line, Places(list));
        }

        /// <summary>The lines of the capacity, in the warning color while full (never at capacity 0: nothing to warn of).</summary>
        public void DrawCount(int lines, int capacity)
        {
            if (lines == _lines && capacity == _capacity)
            {
                return;
            }

            _lines = lines;
            _capacity = capacity;
            _count.SetText("{0}/{1}", (float)lines, (float)capacity);
            _count.color = capacity > 0 && lines >= capacity ? _config.WarningColor : _config.TextColor;
        }

        /// <summary>The grid forgotten and the count drawn again at the next draw.</summary>
        public void Forget()
        {
            Grid.Forget();
            _lines = -1;
            _capacity = -1;
        }

        private int Places(PickList list)
        {
            int room = (list.Lines.Count + _columns) / _columns * _columns;
            return Math.Min(list.Capacity, Math.Max(Grid.ViewCount, room));
        }
    }
}
