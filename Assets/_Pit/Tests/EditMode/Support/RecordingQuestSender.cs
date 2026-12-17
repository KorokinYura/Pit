using System.Collections.Generic;
using Pit.Commands;
using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>An <see cref="IQuestCommandSender"/> that only writes down what it was asked to send, in order.</summary>
    public sealed class RecordingQuestSender : IQuestCommandSender
    {
        public List<ContentId> Takes { get; } = new List<ContentId>();

        public List<ContentId> Abandons { get; } = new List<ContentId>();

        public List<ContentId> TurnIns { get; } = new List<ContentId>();

        /// <summary>Everything sent, in order.</summary>
        public int Count => Takes.Count + Abandons.Count + TurnIns.Count;

        public void Take(ContentId questId)
        {
            Takes.Add(questId);
        }

        public void Abandon(ContentId questId)
        {
            Abandons.Add(questId);
        }

        public void TurnIn(ContentId questId)
        {
            TurnIns.Add(questId);
        }

        public void Clear()
        {
            Takes.Clear();
            Abandons.Clear();
            TurnIns.Clear();
        }
    }
}
