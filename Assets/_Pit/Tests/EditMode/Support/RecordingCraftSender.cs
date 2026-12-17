using System.Collections.Generic;
using Pit.Commands;
using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>An <see cref="ICraftCommandSender"/> that only writes down what it was asked to send, in order.</summary>
    public sealed class RecordingCraftSender : ICraftCommandSender
    {
        public List<(ContentId Recipe, int Times)> Crafts { get; } = new List<(ContentId Recipe, int Times)>();

        public void Craft(ContentId recipeId, int times)
        {
            Crafts.Add((recipeId, times));
        }

        public void Clear()
        {
            Crafts.Clear();
        }
    }
}
