using System.Collections.Generic;
using Pit.UI.Common;
using Unity.Entities;

namespace Pit.UI.Enhancing
{
    /// <summary>What a character's enhancement window should show next, set by whoever opens it and taken by the window.</summary>
    public sealed class EnhancementChoice
    {
        private readonly Dictionary<Entity, DragPayload> _scrolls = new Dictionary<Entity, DragPayload>();

        /// <summary>A scroll of its own character.</summary>
        public void SetScroll(in DragPayload scroll)
        {
            _scrolls[scroll.Character] = scroll;
        }

        /// <summary>The scroll set last for a character and not taken yet.</summary>
        public bool TryTakeScroll(Entity character, out DragPayload scroll)
        {
            return _scrolls.Remove(character, out scroll);
        }
    }
}
