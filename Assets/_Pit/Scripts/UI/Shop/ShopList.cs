using System.Collections.Generic;
using Pit.Presentation.Items;

namespace Pit.UI.Shop
{
    /// <summary>
    /// A shop tab's list (decision 14): only the window's until its confirm. Lines in the order they were listed, one per key
    /// (an item listed again grows its line); a new line only while below its capacity, which may go down under the lines
    /// listed (they stay). Its version changes with every edit. No allocation once its lines' room is made.
    /// </summary>
    public sealed class ShopList
    {
        private readonly List<ListLine> _lines;
        private readonly Dictionary<ulong, int> _lineOf;

        public ShopList(int capacity)
        {
            Capacity = capacity;
            _lines = new List<ListLine>(capacity);
            _lineOf = new Dictionary<ulong, int>(capacity);
        }

        /// <summary>How many lines it takes; lowered under its lines, it keeps them and takes no new one.</summary>
        public int Capacity { get; set; }

        public IReadOnlyList<ListLine> Lines => _lines;

        /// <summary>Changes with every edit.</summary>
        public uint Version { get; private set; } = 1;

        public bool IsFull => _lines.Count >= Capacity;

        /// <summary>Units into the key's line, a new one at the end when it has none and the list has room.</summary>
        public ListAdd Add(ulong key, in SlotItem seen, int count, long price)
        {
            if (count <= 0)
            {
                return ListAdd.Nothing;
            }

            if (_lineOf.TryGetValue(key, out int line))
            {
                _lines[line] = _lines[line].WithCount(_lines[line].Count + count);
            }
            else if (IsFull)
            {
                return ListAdd.Full;
            }
            else
            {
                _lineOf.Add(key, _lines.Count);
                _lines.Add(new ListLine(key, seen, count, price));
            }

            Version++;
            return ListAdd.Added;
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

            _lines[line] = _lines[line].WithCount(left);
            Version++;
        }

        /// <summary>A whole line out; the lines after it move up.</summary>
        public void Drop(int line)
        {
            _lineOf.Remove(_lines[line].Key);
            _lines.RemoveAt(line);
            for (int i = line; i < _lines.Count; i++)
            {
                _lineOf[_lines[i].Key] = i;
            }

            Version++;
        }

        public void Clear()
        {
            _lines.Clear();
            _lineOf.Clear();
            Version++;
        }

        /// <summary>The units listed under a key; 0 for none.</summary>
        public int CountOf(ulong key)
        {
            return _lineOf.TryGetValue(key, out int line) ? _lines[line].Count : 0;
        }
    }
}
