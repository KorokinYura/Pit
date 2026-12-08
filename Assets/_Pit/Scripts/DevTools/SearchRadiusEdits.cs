using System.Collections.Generic;
using Pit.Commands;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>
    /// Search distances the debug panel's sliders asked for that the world does not show yet. Only a character's latest
    /// wanted value is sent, at most once per simulation tick, so two values for one character never meet in one tick
    /// (SetSearchRadiusSystem would keep the larger, not the last). While a value is unsent or sent but not yet applied,
    /// the panel leaves that character's slider alone, so a refresh does not snap it back.
    /// </summary>
    public sealed class SearchRadiusEdits
    {
        private readonly ICharacterCommandSender _commands;
        private readonly Dictionary<Entity, Edit> _edits = new Dictionary<Entity, Edit>();
        private readonly List<Entity> _toSend = new List<Entity>();

        public SearchRadiusEdits(ICharacterCommandSender commands)
        {
            _commands = commands;
        }

        /// <summary>The slider moved: this value replaces any unsent one.</summary>
        public void Want(Entity character, float radius)
        {
            _edits.TryGetValue(character, out var edit);
            edit.Value = radius;
            edit.IsSent = false;
            _edits[character] = edit;
        }

        /// <summary>Call every frame with the world's current tick: sends each unsent value not already sent this tick.</summary>
        public void Send(uint tick)
        {
            _toSend.Clear();
            foreach (var (character, edit) in _edits)
            {
                if (!edit.IsSent && !(edit.HasSent && edit.SentTick == tick))
                {
                    _toSend.Add(character);
                }
            }

            foreach (var character in _toSend)
            {
                var edit = _edits[character];
                _commands.SetSearchRadius(character, edit.Value);
                edit.IsSent = true;
                edit.HasSent = true;
                edit.SentTick = tick;
                _edits[character] = edit;
            }
        }

        /// <summary>
        /// Whether the character's slider still shows a value the world read at <paramref name="tick"/> does not: one is
        /// unsent, or was sent at that tick or later (a request applies in the next tick). A finished edit is dropped.
        /// </summary>
        public bool IsEditing(Entity character, uint tick)
        {
            if (!_edits.TryGetValue(character, out var edit))
            {
                return false;
            }

            if (!edit.IsSent || tick <= edit.SentTick)
            {
                return true;
            }

            _edits.Remove(character);
            return false;
        }

        private struct Edit
        {
            public float Value;
            public bool IsSent;
            public bool HasSent;
            public uint SentTick;
        }
    }
}
