using NUnit.Framework;
using Unity.Entities;

namespace Pit.Tests.Core
{
    public sealed class ProjectSmokeTests
    {
        [Test]
        public void World_CanBeCreatedAndDisposed()
        {
            using var world = new World("Smoke");
            Assert.That(world.IsCreated, Is.True);
        }
    }
}
