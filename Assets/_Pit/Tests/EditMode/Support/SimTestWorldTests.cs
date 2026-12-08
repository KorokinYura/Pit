using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Tests.Support
{
    public sealed class SimTestWorldTests
    {
        [Test]
        public void Constructor_ContentFailsTheBake_LeavesNoWorldBehind()
        {
            var definitions = new TestContent().Create();
            definitions.Shops.Add(new ShopDefinition { Key = "bad_store", Items = new List<string> { "no_such_item" } });
            int worldsBefore = World.All.Count;

            Assert.That(() => new SimTestWorld(definitions), Throws.TypeOf<KeyNotFoundException>());

            Assert.That(World.All.Count, Is.EqualTo(worldsBefore));
        }

        [Test]
        public void Constructor_DecisionsOff_KeepsTheAiSystemsFromUpdating()
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 1);

            Assert.That(sim.CurrentTick, Is.EqualTo(1u));
            Assert.That(sim.World.Unmanaged.ResolveSystemStateRef(sim.World.GetExistingSystem<CharacterDecisionSystem>()).Enabled, Is.False);
            Assert.That(sim.World.Unmanaged.ResolveSystemStateRef(sim.World.GetExistingSystem<EnemyDecisionSystem>()).Enabled, Is.False);
        }
    }
}
