using System;
using System.Collections.Generic;
using Pit.Presentation.Units;

namespace Pit.UI.Common
{
    /// <summary>
    /// What an order went out for, held until a tick has run, which handles the order: a control held so takes no second
    /// order, so a double click sends one.
    /// </summary>
    public sealed class TickHold<TKey> where TKey : IEquatable<TKey>
    {
        private readonly TickClock _clock;
        private readonly List<TKey> _held = new List<TKey>();
        private uint _heldAt;
        private bool _hasLetGo;

        public TickHold(TickClock clock)
        {
            _clock = clock;
        }

        /// <summary>Whether anything is held.</summary>
        public bool IsAny
        {
            get
            {
                LetGo();
                return _held.Count > 0;
            }
        }

        public bool IsHeld(in TKey key)
        {
            LetGo();
            for (int i = 0; i < _held.Count; i++)
            {
                if (_held[i].Equals(key))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Holds a key until the next tick.</summary>
        public void Hold(in TKey key)
        {
            LetGo();
            _held.Add(key);
        }

        /// <summary>Whether it let go of anything held, a tick having run, since this was last asked.</summary>
        public bool HasLetGo()
        {
            LetGo();
            bool hasLetGo = _hasLetGo;
            _hasLetGo = false;
            return hasLetGo;
        }

        private void LetGo()
        {
            if (_clock.Tick == _heldAt)
            {
                return;
            }

            _heldAt = _clock.Tick;
            _hasLetGo |= _held.Count > 0;
            _held.Clear();
        }
    }
}
