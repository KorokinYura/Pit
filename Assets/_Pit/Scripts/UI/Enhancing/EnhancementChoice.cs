using System.Collections.Generic;
using Pit.UI.Common;
using Unity.Entities;

namespace Pit.UI.Enhancing
{
    /// <summary>What a character's enhancement window should show, set by whoever opens it. The window takes it and clears it (Plan 05 Task 14).</summary>
    public sealed class EnhancementChoice
    {
        private readonly Dictionary<Entity, DragPayload> _scrolls = new Dictionary<Entity, DragPayload>();

        /// <summary>The scroll chosen last for a character; the default value for none.</summary>
        public DragPayload ScrollOf(Entity character)
        {
            return _scrolls.GetValueOrDefault(character);
        }

        /// <summary>A scroll of its own character.</summary>
        public void SetScroll(in DragPayload scroll)
        {
            _scrolls[scroll.Character] = scroll;
        }
    }
}
