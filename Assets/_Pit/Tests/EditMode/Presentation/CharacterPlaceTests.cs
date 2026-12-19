using NUnit.Framework;
using Pit.Presentation.Roster;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Presentation
{
    public sealed class CharacterPlaceTests
    {
        private SimTestWorld _sim = null!;
        private CharacterPlace _place = null!;

        [SetUp]
        public void SetUp()
        {
            _sim = new SimTestWorld(decisions: false);
            _place = new CharacterPlace(_sim.World);
        }

        [TearDown]
        public void TearDown()
        {
            _sim.Dispose();
        }

        [Test]
        public void IsInHub_PoolCharacter_True()
        {
            Assert.That(_place.IsInHub(_sim.Hire("a", "warrior")), Is.True);
        }

        [Test]
        public void IsInHub_GroupInHub_True()
        {
            var character = _sim.Hire("a", "warrior");
            _sim.CreateGroup(character);

            Assert.That(_place.IsInHub(character), Is.True);
        }

        [Test]
        public void IsInHub_GroupInLocation_False()
        {
            var character = _sim.Hire("a", "warrior");
            _sim.SendGroup(_sim.CreateGroup(character), "arena");

            Assert.That(_place.IsInHub(character), Is.False);
        }

        [Test]
        public void IsInHub_DestroyedGroup_False()
        {
            var character = _sim.Hire("a", "warrior");
            var group = _sim.CreateGroup(character);
            _sim.EntityManager.DestroyEntity(group);
            Assert.That(_sim.EntityManager.GetComponentData<GroupMember>(character).Group, Is.EqualTo(group), "precondition: it still names the group");

            Assert.That(_place.IsInHub(character), Is.False);
        }

        [Test]
        public void IsInHub_NoCharacter_False()
        {
            var group = _sim.CreateGroup(_sim.Hire("a", "warrior"));

            Assert.That(_place.IsInHub(group), Is.False, "a group");
            Assert.That(_place.IsInHub(Entity.Null), Is.False);
        }
    }
}
