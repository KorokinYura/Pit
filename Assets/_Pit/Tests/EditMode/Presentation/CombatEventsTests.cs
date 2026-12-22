using NUnit.Framework;
using Pit.Presentation.Hits;
using Pit.Sim.Combat;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    public sealed class CombatEventsTests
    {
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private CombatEvents _events = null!;
        private Entity _hero;
        private float _now;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld(decisions: false);
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _events = _frame.Events;
            _now = 100f;
            _hero = _sim.Hire("hero", "warrior");
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _frame?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            _frame = null!;
            _rig = null!;
            _sim = null!;
        }

        [Test]
        public void NewTick_EventsOfWatchedLocation()
        {
            RequestEveryKind(_hero);
            _sim.Tick();

            Frame();

            Assert.That(_events.Hits, Has.Count.EqualTo(1));
            Assert.That(_events.Hits[0].Target, Is.EqualTo(_hero));
            Assert.That(_events.Hits[0].Amount, Is.EqualTo(4));
            Assert.That(_events.Heals, Has.Count.EqualTo(1));
            Assert.That(_events.Heals[0].Target, Is.EqualTo(_hero));
            Assert.That(_events.Heals[0].Amount, Is.EqualTo(10));
            Assert.That(_events.Restores, Has.Count.EqualTo(1));
            Assert.That(_events.Restores[0].Target, Is.EqualTo(_hero));
            Assert.That(_events.Restores[0].Amount, Is.EqualTo(40));
        }

        [Test]
        public void SameTickNextFrame_Empty()
        {
            RequestEveryKind(_hero);
            _sim.Tick();
            Frame();
            AssertCounts(1, "precondition: the tick's first frame");

            Frame();

            Assert.That(_sim.CountEntitiesWith<HitEvent>(), Is.EqualTo(1), "precondition: the event is still in the world");
            AssertCounts(0, "read once");
        }

        /// <summary>Of several ticks in one frame only the newest one's events still exist; none of an earlier frame's stay.</summary>
        [Test]
        public void SeveralTicksInOneFrame_OnlyNewestTicksEvents()
        {
            RequestEveryKind(_hero);
            _sim.Tick();
            Frame();
            AssertCounts(1, "precondition: an earlier frame's events");

            // Two ticks before the next frame, as at a sped-up game.
            RequestEveryKind(_hero);
            _sim.Tick();
            Assert.That(_sim.CountEntitiesWith<HealEvent>(), Is.EqualTo(1), "precondition: the skipped tick had events");
            _sim.RequestDamage(_hero, 7);
            _sim.Tick();
            Frame();

            Assert.That(_events.Hits, Has.Count.EqualTo(1));
            Assert.That(_events.Hits[0].Amount, Is.EqualTo(7));
            Assert.That(_events.Heals, Is.Empty);
            Assert.That(_events.Restores, Is.Empty);
        }

        [Test]
        public void OtherLocation_LeftOut()
        {
            var other = _sim.Hire("other", "warrior");
            _sim.SendGroup(_sim.CreateGroup(other), "cellar");
            RequestEveryKind(other);
            RequestEveryKind(_hero);
            _sim.Tick();
            Assert.That(_sim.CountEntitiesWith<HitEvent>(), Is.EqualTo(2), "precondition: a hit in each location");
            Assert.That(_sim.CountEntitiesWith<HealEvent>(), Is.EqualTo(2), "precondition: a heal in each location");
            Assert.That(_sim.CountEntitiesWith<ManaEvent>(), Is.EqualTo(2), "precondition: a restore in each location");

            Frame();

            AssertCounts(1, "the watched location's");
            Assert.That(_events.Hits[0].Target, Is.EqualTo(_hero));
            Assert.That(_events.Heals[0].Target, Is.EqualTo(_hero));
            Assert.That(_events.Restores[0].Target, Is.EqualTo(_hero));
        }

        [Test]
        public void WatchedLocationChanged_EventsOfTheNewOne()
        {
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "cellar");
            _sim.Tick();
            Frame();

            _sim.Observe(otherGroup);
            RequestEveryKind(other);
            RequestEveryKind(_hero);
            _sim.Tick();
            Frame();

            Assert.That(_frame.Watched.Changed, Is.True, "precondition");
            AssertCounts(1, "the new location's");
            Assert.That(_events.Hits[0].Target, Is.EqualTo(other));
        }

        [Test]
        public void HubView_Empty()
        {
            RequestEveryKind(_hero);
            _sim.Tick();
            Frame();
            AssertCounts(1, "precondition: the field is watched");

            _sim.Observe(Entity.Null);
            RequestEveryKind(_hero);
            _sim.Tick();
            Frame();

            Assert.That(_sim.CountEntitiesWith<HitEvent>(), Is.EqualTo(1), "precondition: the hit happened");
            Assert.That(_frame.Clock.IsNewTick, Is.True, "precondition: a new tick");
            AssertCounts(0, "nothing of a location acts in the hub view");
        }

        [Test]
        public void NoEvents_NoAllocation()
        {
            RequestEveryKind(_hero);
            _sim.Tick();
            Frame();
            AssertCounts(1, "precondition: a tick with events before");

            _sim.Tick();
            Assert.That(_sim.CountEntitiesWith<HitEvent>(), Is.Zero, "precondition: a quiet tick");
            _frame.Observe(++_now);

            // The clock's tick stays new until it observes again, so each sync reads the tick anew.
            Assert.That(_frame.Clock.IsNewTick, Is.True, "precondition: a new tick");
            Assert.That(() => _events.Sync(), Is.Not.AllocatingGCMemory());
            AssertCounts(0, "a quiet tick");
        }

        [Test]
        public void EventsAgain_ListsReused_NoAllocation()
        {
            RequestEveryKind(_hero);
            _sim.Tick();
            Frame();
            var hits = _events.Hits;

            RequestEveryKind(_hero);
            _sim.Tick();
            Frame();

            Assert.That(_frame.Clock.IsNewTick, Is.True, "precondition: a new tick");
            Assert.That(() => _events.Sync(), Is.Not.AllocatingGCMemory());
            AssertCounts(1, "the tick's events, once");
            Assert.That(_events.Hits, Is.SameAs(hits));
        }

        private void Frame()
        {
            _frame.Observe(++_now);
        }

        /// <summary>One hit, one heal and one mana restore on the character in the next tick.</summary>
        private void RequestEveryKind(Entity character)
        {
            _sim.EntityManager.SetComponentData(character, new Health { Current = 50 });
            _sim.SetMana(character, 10);
            _sim.RequestDamage(character, 4);
            _sim.RequestHeal(character, 10);
            _sim.RequestMana(character, 40);
        }

        private void AssertCounts(int count, string because)
        {
            Assert.That(_events.Hits, Has.Count.EqualTo(count), because);
            Assert.That(_events.Heals, Has.Count.EqualTo(count), because);
            Assert.That(_events.Restores, Has.Count.EqualTo(count), because);
        }
    }
}
