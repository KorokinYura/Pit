using NUnit.Framework;
using Pit.Commands;
using Pit.DevTools;
using Pit.Sim.Combat;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.DevTools
{
    public sealed class QuickStartTests
    {
        private const int MaxSteps = 10;

        private SimTestWorld _sim = null!;
        private SimRequestWriter _requests = null!;
        private QuickStart _quickStart = null!;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _sim.Tick();
            _requests = new SimRequestWriter(_sim.World);
            var commands = new SimCommandSender(_requests);
            _quickStart = new QuickStart(_sim.World, commands, new Recruiter(_sim.World, commands));
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
        }

        [Test]
        public void QuickStart_EmptyRoster_HiresGroupsSendsWatches()
        {
            _quickStart.Start();
            Assert.That(_quickStart.IsRunning, Is.True);

            Run();

            Assert.That(_quickStart.IsRunning, Is.False);
            var watched = _sim.GetSingleton<ObservedGroup>().Group;
            Assert.That(watched, Is.Not.EqualTo(Entity.Null));
            Assert.That(_sim.EntityManager.GetComponentData<Group>(watched).Location, Is.EqualTo(_sim.GetLocation("field")));
            var members = _sim.EntityManager.GetBuffer<GroupMemberEntry>(watched);
            Assert.That(members.Length, Is.EqualTo(1));
            Assert.That(_sim.EntityManager.GetComponentData<CharacterName>(members[0].Character).Value.ToString(), Is.EqualTo("Hero 1"));
        }

        /// <summary>Started before the save loads (commands held): it waits for the load, then runs as usual.</summary>
        [Test]
        public void QuickStart_WhileCommandsAreHeld_WaitsForTheRelease()
        {
            _requests.Hold();
            _quickStart.Start();
            for (int i = 0; i < MaxSteps; i++)
            {
                _quickStart.Advance();
                _sim.Tick();
            }

            Assert.That(_quickStart.IsRunning, Is.True, "still waiting");
            _requests.Release();
            Run();

            Assert.That(_quickStart.IsRunning, Is.False);
            Assert.That(_sim.CountEntitiesWith<Character>(), Is.EqualTo(1), "one hire");
            var watched = _sim.GetSingleton<ObservedGroup>().Group;
            Assert.That(watched, Is.Not.EqualTo(Entity.Null));
            Assert.That(_sim.EntityManager.GetComponentData<Group>(watched).Location, Is.EqualTo(_sim.GetLocation("field")));
        }

        [Test]
        public void QuickStart_PoolCharacterExists_NoNewHire()
        {
            var a = _sim.Hire("a", "warrior");
            long gold = _sim.Gold;

            _quickStart.Start();
            Run();

            Assert.That(_quickStart.IsRunning, Is.False);
            Assert.That(_sim.CountEntitiesWith<Character>(), Is.EqualTo(1));
            Assert.That(_sim.Gold, Is.EqualTo(gold));
            var watched = _sim.GetSingleton<ObservedGroup>().Group;
            Assert.That(_sim.EntityManager.GetComponentData<GroupMember>(a).Group, Is.EqualTo(watched));
            Assert.That(_sim.EntityManager.GetComponentData<Group>(watched).Location, Is.EqualTo(_sim.GetLocation("field")));
        }

        /// <summary>
        /// A solo group wiped out and recalled is back in the hub with its hero (a wiped group lies in its location until
        /// Recall): Quick start sends it out again, hiring nobody.
        /// </summary>
        [Test]
        public void QuickStart_GroupInHub_SentAgainWithoutHiring()
        {
            var a = _sim.Hire("a", "warrior");
            var group = _sim.CreateGroup(a);
            _sim.SendGroup(group, "field");
            _sim.EntityManager.AddComponentData(_sim.EntityManager.CreateEntity(), new DamageRequest { Target = a, Amount = 100000 });
            _sim.Tick();
            _sim.Recall(group);
            Assert.That(_sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null), "precondition: wiped out, recalled to the hub");
            _sim.Gold = 5000;

            _quickStart.Start();
            Run();

            Assert.That(_quickStart.IsRunning, Is.False);
            Assert.That(_sim.CountEntitiesWith<Character>(), Is.EqualTo(1), "no hire");
            Assert.That(_sim.CountEntitiesWith<Group>(), Is.EqualTo(1), "no new group");
            Assert.That(_sim.Gold, Is.EqualTo(5000));
            Assert.That(_sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(group));
            Assert.That(_sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(_sim.GetLocation("field")));
            Assert.That(_sim.EntityManager.HasComponent<Unity.Transforms.LocalTransform>(a), Is.True);
        }

        /// <summary>The watched group already fights: Quick start neither hires nor groups, and the watch stays.</summary>
        [Test]
        public void Start_WatchedGroupInLocation_SendsNothing()
        {
            var a = _sim.Hire("a", "warrior");
            var group = _sim.CreateGroup(a);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
            var pooled = _sim.Hire("b", "warrior");
            _sim.Gold = 5000;
            var sender = new RecordingCommandSender();
            var quickStart = new QuickStart(_sim.World, sender, new Recruiter(_sim.World, sender));

            quickStart.Start();
            Assert.That(quickStart.IsRunning, Is.False);
            for (int i = 0; i < MaxSteps; i++)
            {
                quickStart.Advance();
                _sim.Tick();
            }

            Assert.That(sender.Sent, Is.Empty);
            Assert.That(_sim.Gold, Is.EqualTo(5000));
            Assert.That(_sim.CountEntitiesWith<Character>(), Is.EqualTo(2));
            Assert.That(_sim.EntityManager.GetComponentData<GroupMember>(pooled).Group, Is.EqualTo(Entity.Null), "the pool character stays in the pool");
            Assert.That(_sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(group));
        }

        [Test]
        public void QuickStart_Rejected_Stops()
        {
            _sim.ActiveCharacterLimit = 0;

            _quickStart.Start();
            Run();

            Assert.That(_quickStart.IsRunning, Is.False);
            Assert.That(_sim.CountEntitiesWith<Character>(), Is.EqualTo(1), "the hire went through");
            Assert.That(_sim.CountEntitiesWith<Group>(), Is.EqualTo(0), "the group was rejected");
            Assert.That(_sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void Advance_OneStepPerNewTick()
        {
            _quickStart.Start();
            _quickStart.Advance();
            _quickStart.Advance();
            _sim.Tick();

            Assert.That(_sim.CountEntitiesWith<Character>(), Is.EqualTo(1), "one hire, not two");
            Assert.That(_sim.CountEntitiesWith<Group>(), Is.EqualTo(0), "the group waits for the hire's tick");
        }

        [Test]
        public void Start_WhileRunning_HiresOnce()
        {
            _quickStart.Start();
            for (int i = 0; i < 2; i++)
            {
                _quickStart.Advance();
                _sim.Tick();
            }

            Assert.That(_sim.CountEntitiesWith<Group>(), Is.EqualTo(1), "precondition: the hero is hired and grouped");

            _quickStart.Start();
            Run();

            Assert.That(_quickStart.IsRunning, Is.False);
            Assert.That(_sim.CountEntitiesWith<Character>(), Is.EqualTo(1), "a second Start while running hires nobody");
            var watched = _sim.GetSingleton<ObservedGroup>().Group;
            Assert.That(_sim.EntityManager.GetComponentData<Group>(watched).Location, Is.EqualTo(_sim.GetLocation("field")));
        }

        [Test]
        public void Start_AfterFinishing_StartsAgain()
        {
            _quickStart.Start();
            Run();
            Assert.That(_quickStart.IsRunning, Is.False, "precondition: the first run finished");
            // Back in the hub: a watched group in a location would leave Quick start nothing to do.
            _sim.Recall(_sim.GetSingleton<ObservedGroup>().Group);

            _quickStart.Start();

            Assert.That(_quickStart.IsRunning, Is.True);
        }

        [Test]
        public void Advance_NotStarted_SendsNothing()
        {
            _quickStart.Advance();
            _sim.Tick();

            Assert.That(_sim.CountEntitiesWith<Character>(), Is.EqualTo(0));
        }

        /// <summary>Frames of the panel: QuickStart steps, then the simulation ticks.</summary>
        private void Run()
        {
            for (int i = 0; i < MaxSteps && _quickStart.IsRunning; i++)
            {
                _quickStart.Advance();
                _sim.Tick();
            }
        }
    }
}
