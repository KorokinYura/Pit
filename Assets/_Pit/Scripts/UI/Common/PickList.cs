using System;
using System.Collections.Generic;
using Pit.Presentation.Items;

namespace Pit.UI.Common
{
    /// <summary>
    /// A list the player picks items into before one deal (the shop's tabs, the forge's Dismantle tab): only the window's
    /// until its confirm. Lines in the order they were listed. Without a stack size a key has one line (an item listed again
    /// grows it); with one, the lines are the slots the units will take (the shop's Buy list, [Yura, 2026-12-13]): the
    /// key's last line fills up to the stack size, the rest spills into new lines. New lines only up to its capacity, at
    /// most the room it was made with (a capacity set later, as the shop's Buyback from BuybackCapacity, never goes past
    /// it). Its version changes with every edit; it names the line the last add changed, so the window can show it. No
    /// allocation once its lines' room is made.
    /// </summary>
    public sealed class PickList
    {
        private readonly List<PickLine> _lines;

        // A key's last line, and the units listed under it over all its lines.
        private readonly Dictionary<ulong, int> _lineOf;
        private readonly Dictionary<ulong, int> _countOf;
        // The lines it was made with room for; the capacity never goes past it.
        private readonly int _room;

        public PickList(int capacity)
        {
            Capacity = capacity;
            _room = capacity;
            _lines = new List<PickLine>(capacity);
            _lineOf = new Dictionary<ulong, int>(capacity);
            _countOf = new Dictionary<ulong, int>(capacity);
        }

        /// <summary>How many lines it takes.</summary>
        public int Capacity { get; private set; }

        /// <summary>The line the last add changed: the key's last line; -1 after a take, a drop or a clear.</summary>
        public int Touched { get; private set; } = -1;

        public IReadOnlyList<PickLine> Lines => _lines;

        /// <summary>Changes with every edit.</summary>
        public uint Version { get; private set; } = 1;

        public bool IsFull => _lines.Count >= Capacity;

        /// <summary>
        /// Units under a key. A stack size of 0 merges them into the key's one line; a stack size above 0 fills the key's
        /// last line up to it and spills the rest into new lines of at most a stack. New lines go at the end; when they
        /// don't all fit the capacity, nothing is added.
        /// </summary>
        public PickAdd Add(ulong key, in SlotItem seen, int count, long worth, int stackSize = 0)
        {
            if (count <= 0)
            {
                return PickAdd.Nothing;
            }

            bool isListed = _lineOf.TryGetValue(key, out int last);
            int room = !isListed ? 0 : stackSize <= 0 ? count : Math.Max(0, stackSize - _lines[last].Count);
            int intoLast = Math.Min(room, count);
            int spill = count - intoLast;
            int newLines = spill == 0 ? 0 : stackSize <= 0 ? 1 : (spill + stackSize - 1) / stackSize;
            if (_lines.Count + newLines > Capacity)
            {
                return PickAdd.Full;
            }

            if (intoLast > 0)
            {
                _lines[last] = _lines[last].WithCount(_lines[last].Count + intoLast);
            }

            while (spill > 0)
            {
                int units = stackSize <= 0 ? spill : Math.Min(spill, stackSize);
                _lineOf[key] = _lines.Count;
                _lines.Add(new PickLine(key, seen, units, worth));
                spill -= units;
            }

            _countOf[key] = CountOf(key) + count;
            Touched = _lineOf[key];
            Version++;
            return PickAdd.Added;
        }

        /// <summary>
        /// Its capacity from now, at most the room it was made with; lines past a smaller one are cut from the end. The same
        /// capacity again changes nothing, so it can be set every frame.
        /// </summary>
        public void SetCapacity(int capacity)
        {
            Capacity = Math.Min(capacity, _room);
            while (_lines.Count > Capacity)
            {
                Drop(_lines.Count - 1);
            }
        }

        /// <summary>Units out of a line; the line goes at its count.</summary>
        public void Take(int line, int count)
        {
            int left = _lines[line].Count - count;
            if (left <= 0)
            {
                Drop(line);
                return;
            }

            ulong key = _lines[line].Key;
            _countOf[key] -= count;
            _lines[line] = _lines[line].WithCount(left);
            Touched = -1;
            Version++;
        }

        /// <summary>A whole line out; the lines after it move up.</summary>
        public void Drop(int line)
        {
            ulong key = _lines[line].Key;
            int left = _countOf[key] - _lines[line].Count;
            _lines.RemoveAt(line);
            if (left > 0)
            {
                _countOf[key] = left;
            }
            else
            {
                _countOf.Remove(key);
            }

            // Every key's last line again, the dropped key's only if it still has one.
            _lineOf.Remove(key);
            for (int i = 0; i < _lines.Count; i++)
            {
                _lineOf[_lines[i].Key] = i;
            }

            Touched = -1;
            Version++;
        }

        public void Clear()
        {
            _lines.Clear();
            _lineOf.Clear();
            _countOf.Clear();
            Touched = -1;
            Version++;
        }

        /// <summary>The units listed under a key, over all its lines; 0 for none.</summary>
        public int CountOf(ulong key)
        {
            return _countOf.TryGetValue(key, out int count) ? count : 0;
        }
    }
}
