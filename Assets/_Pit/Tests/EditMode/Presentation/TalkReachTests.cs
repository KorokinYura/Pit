using NUnit.Framework;
using Pit.Presentation.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Presentation
{
    /// <summary>TalkReach answers as the simulation decides: a quest is taken from the guard exactly when it said yes.</summary>
    public sealed class TalkReachTests
    {
        private NpcContent _npcs = null!;
        private SimTestWorld _sim = null!;
        private TalkReach _reach = null!;
        private Entity _guard;
        private Entity _hero;

        [SetUp]
        public void CreateWorld()
        {
            _npcs = new NpcContent();
            _sim = new SimTestWorld(_npcs.Create(), decisions: false);
            _reach = new TalkReach(_sim.World);
            _hero = _npcs.Crew(_sim)[0];
            _guard = _npcs.Find(_sim);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
        }

        [TestCase(1f, true)]
        [TestCase(3f, false)]
        public void ByDistance_AsTheSimulation(float distance, bool canTalk)
        {
            _sim.Teleport(_hero, NpcContent.Place - new float2(distance, 0f));

            Assert.That(_reach.CanTalk(_hero, _guard), Is.EqualTo(canTalk));

            _sim.TakeQuest(NpcContent.Quest, _hero);
            Assert.That(_sim.ActiveQuests.Length, Is.EqualTo(canTalk ? 1 : 0));
        }

        [Test]
        public void DeadCharacter_False()
        {
            _sim.Teleport(_hero, NpcContent.Place - new float2(1f, 0f));
            _sim.RequestDamage(_hero, 100_000);
            _sim.Tick();

            Assert.That(_reach.CanTalk(_hero, _guard), Is.False);
        }

        /// <summary>Not for the distance: it stands on the very same point of the world.</summary>
        [Test]
        public void AnotherLocation_False()
        {
            var other = _sim.Hire("other", "warrior");
            _sim.SendGroup(_sim.CreateGroup(other), "field");
            _sim.EntityManager.SetComponentData(other, _sim.EntityManager.GetComponentData<LocalTransform>(_guard));

            Assert.That(_reach.CanTalk(other, _guard), Is.False);
        }

        [Test]
        public void NobodyThere_False()
        {
            var gone = _sim.EntityManager.CreateEntity();
            _sim.EntityManager.DestroyEntity(gone);

            Assert.That(_reach.CanTalk(gone, _guard), Is.False);
            Assert.That(_reach.CanTalk(_hero, gone), Is.False);
            Assert.That(_reach.CanTalk(Entity.Null, Entity.Null), Is.False);
        }
    }
}
