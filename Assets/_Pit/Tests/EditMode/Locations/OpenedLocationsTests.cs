using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Locations
{
    /// <summary>Which locations a new game has open, and what a closed one refuses.</summary>
    public sealed class OpenedLocationsTests
    {
        private static readonly string[] Everything = { "field", "cellar", "arena", "hub" };

        [Test]
        public void NewGame_WithAStartLocation_OnlyThatOneOpen()
        {
            using var sim = new SimTestWorld(ticks: 1, startLocation: "arena");

            Assert.That(sim.OpenOf(Everything), Is.EqualTo(new[] { "arena" }));
        }

        [Test]
        public void NewGame_WithoutAStartLocation_AllOpen()
        {
            using var sim = new SimTestWorld(ticks: 1);

            Assert.That(sim.OpenOf(Everything), Is.EqualTo(Everything));
        }

        [Test]
        public void ClosedHub_RecallRefused_GroupStays()
        {
            using var sim = Begun(out var hero);
            var group = GroupOf(sim, hero);

            sim.Recall(group);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { LocationRefusals.HubClosed }));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
        }

        [Test]
        public void ClosedHub_HubViewRefused_GroupStaysWatched()
        {
            using var sim = Begun(out var hero);

            sim.Observe(Entity.Null);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { LocationRefusals.HubClosed }));
            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(GroupOf(sim, hero)));
        }

        /// <summary>In the one tick a new group waits in the hub, nothing takes its character out of it: it would be stuck there.</summary>
        [Test]
        public void ClosedHub_LeavingTheGroupOnItsWay_Refused([Values] bool isDisband)
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 1, startLocation: "arena");
            var hero = sim.StartGame("Bran", "warrior");
            var group = GroupOf(sim, hero);
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null), "precondition: on its way");

            if (isDisband)
            {
                sim.Disband(group);
            }
            else
            {
                sim.MoveMember(hero, Entity.Null);
            }

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { LocationRefusals.HubClosed }));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
        }

        [Test]
        public void ClosedLocation_SendRefused()
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 1, startLocation: "arena");
            var group = sim.CreateGroup(sim.Hire("Bran", "warrior"));

            sim.SendGroup(group, "field");

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { LocationRefusals.LocationClosed }));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));

            sim.SendGroup(group, "arena");

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
        }

        /// <summary>A wiped-out group is never stuck: with no gold, no potions and no way home it rejoins where it fell.</summary>
        [Test]
        public void ClosedHub_WipedGroup_Rejoins()
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false, ticks: 1, startLocation: "outpost");
            var hero = sim.StartGame("Bran", "warrior");
            sim.Tick();
            var group = GroupOf(sim, hero);
            sim.RequestDamage(hero, 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: wiped out");
            Assert.That(sim.Gold, Is.Zero);
            sim.Recall(group);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { LocationRefusals.HubClosed }));

            sim.Rejoin(group);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.GreaterThan(0));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("outpost")));
        }

        /// <summary>Quick start's request: what it opens is open for the commands of the same tick.</summary>
        [Test]
        public void OpenLocationsRequest_OpensAll_InTheSameTick()
        {
            using var sim = Begun(out var hero);
            var group = GroupOf(sim, hero);

            sim.Queue(new OpenLocationsRequest());
            sim.Recall(group);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.OpenOf(Everything), Is.EqualTo(Everything));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(sim.CountEntitiesWith<OpenLocationsRequest>(), Is.Zero);
        }

        /// <summary>Opened twice, a location is listed once.</summary>
        [Test]
        public void OpenLocationsRequest_Again_ListsNoneTwice()
        {
            using var sim = new SimTestWorld(ticks: 1, startLocation: "arena");
            for (int i = 0; i < 2; i++)
            {
                sim.Queue(new OpenLocationsRequest());
                sim.Tick();
            }

            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<OpenedLocation>());
            Assert.That(query.GetSingletonBuffer<OpenedLocation>(true).Length, Is.EqualTo(sim.GetSingleton<ContentDatabase>().Blob.Value.Locations.Length));
        }

        /// <summary>A new game in the arena, its first character standing there.</summary>
        private SimTestWorld Begun(out Entity hero)
        {
            var sim = new SimTestWorld(decisions: false, ticks: 1, startLocation: "arena");
            hero = sim.StartGame("Bran", "warrior");
            sim.Tick();
            return sim;
        }

        private Entity GroupOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(character).Group;
        }
    }
}
