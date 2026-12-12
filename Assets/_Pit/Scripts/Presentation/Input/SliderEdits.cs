using System;
using System.Collections.Generic;
using Unity.Entities;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// The values sliders asked for one setting of the characters that the world does not show yet. Only a character's
    /// latest wanted value is sent, at most once per simulation tick, so two values for one character never meet in one
    /// tick (the simulation would keep the larger, not the last). While a value is unsent or sent but not yet applied, a
    /// slider keeps showing it, so a refresh does not snap it back.
    /// </summary>
    public class SliderEdits<T> where T : struct
    {
        private readonly Action<Entity, T> _send;
        private readonly Dictionary<Entity, Edit> _edits = new Dictionary<Entity, Edit>();
        private readonly List<Entity> _toSend = new List<Entity>();
        private readonly List<Entity> _finished = new List<Entity>();

        public SliderEdits(Action<Entity, T> send)
        {
            _send = send;
        }

        /// <summary>The slider moved: this value replaces any unsent one.</summary>
        public void Want(Entity character, T value)
        {
            _edits.TryGetValue(character, out var edit);
            edit.Value = value;
            edit.IsSent = false;
            _edits[character] = edit;
        }

        /// <summary>Call every frame with the world's current tick: sends each unsent value not
        /// already sent this tick, and drops the applied ones.</summary>
        public void Send(uint tick)
        {
            _toSend.Clear();
            _finished.Clear();
            foreach (var (character, edit) in _edits)
            {
                if (!edit.IsSent && !(edit.HasSent && edit.SentTick == tick))
                {
                    _toSend.Add(character);
                }
                else if (edit.IsFinishedAt(tick))
                {
                    _finished.Add(character);
                }
            }

            foreach (var character in _finished)
            {
                _edits.Remove(character);
            }

            foreach (var character in _toSend)
            {
                var edit = _edits[character];
                _send(character, edit.Value);
                edit.IsSent = true;
                edit.HasSent = true;
                edit.SentTick = tick;
                _edits[character] = edit;
            }
        }

        /// <summary>
        /// Whether the character's slider still shows a value the world read at <paramref name="tick"/> does not: one is
        /// unsent, or was sent at that tick or later (a request applies in the next tick).
        /// </summary>
        public bool IsEditing(Entity character, uint tick)
        {
            return _edits.TryGetValue(character, out var edit) && !edit.IsFinishedAt(tick);
        }

        private struct Edit
        {
            public T Value;
            public bool IsSent;
            public bool HasSent;
            public uint SentTick;

            public bool IsFinishedAt(uint tick)
            {
                return IsSent && tick > SentTick;
            }
        }
    }
}
