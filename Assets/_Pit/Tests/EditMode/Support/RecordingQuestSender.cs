using System.Collections.Generic;
using Pit.Commands;
using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>An <see cref="IQuestCommandSender"/> that only writes down what it was asked to send, in order.</summary>
    public sealed class RecordingQuestSender : IQuestCommandSender
    {
        public List<ContentId> Takes { get; } = new List<ContentId>();

        public List<ContentId> Abandons { get; } = new List<ContentId>();

        public List<ContentId> TurnIns { get; } = new List<ContentId>();

        /// <summary>Who was named by each take and claim beside an NPC, in order.</summary>
        public List<Entity> Characters { get; } = new List<Entity>();

        /// <summary>Everything sent, in order.</summary>
        public int Count => Takes.Count + Abandons.Count + TurnIns.Count;

        public void Take(ContentId questId, Entity character = default)
        {
            Takes.Add(questId);
            Name(character);
        }

        public void Abandon(ContentId questId)
        {
            Abandons.Add(questId);
        }

        public void TurnIn(ContentId questId, Entity character = default)
        {
            TurnIns.Add(questId);
            Name(character);
        }

        public void Clear()
        {
            Takes.Clear();
            Abandons.Clear();
            TurnIns.Clear();
            Characters.Clear();
        }

        private void Name(Entity character)
        {
            if (character != Entity.Null)
            {
                Characters.Add(character);
            }
        }
    }
}
