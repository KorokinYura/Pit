using NUnit.Framework;
using Pit.Presentation.Map;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Presentation
{
    public sealed class WatchedLocationTests
    {
        [Test]
        public void IsLivingMember_OnlyALivingUnitOfTheWatchedGroupInItsLocation()
        {
            using var sim = new SimTestWorld(decisions: false);
            var watched = new WatchedLocation(sim.World);
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var stranger = sim.Hire("stranger", "warrior");
            var group = sim.CreateGroup(a, b);
            sim.SendGroup(sim.CreateGroup(stranger), "arena");
            sim.Observe(group);
            watched.Refresh();
            Assert.That(watched.IsLivingMember(a), Is.False, "in the hub");

            sim.SendGroup(group, "arena");
            watched.Refresh();
            Assert.That(watched.IsLivingMember(a), Is.True);
            Assert.That(watched.IsLivingMember(stranger), Is.False, "another group's");
            Assert.That(watched.IsLivingMember(Entity.Null), Is.False);

            sim.RequestDamage(b, 100000);
            sim.Tick();
            watched.Refresh();
            Assert.That(watched.IsLivingMember(b), Is.False, "dead");

            sim.Observe(Entity.Null);
            watched.Refresh();
            Assert.That(watched.IsLivingMember(a), Is.False, "the hub view");
        }
    }
}
