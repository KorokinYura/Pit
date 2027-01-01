using System.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Pit.Tests.DevTools
{
    public sealed class QuickStartTests
    {
        private const int MaxSteps = 10;

        private SimTestWorld _sim = null!;
        private SimRequestWriter _requests = null!;
        private WatchedLocation _watched = null!;
        private TickClock _clock = null!;
        private Rejections _rejections = null!;
        private RosterReader _roster = null!;
        private SendableLocations _locations = null!;
        private TrainingProgress _training = null!;
        private QuickStart _quickStart = null!;

        [SetUp]
        public void CreateWorld()
        {
            CreateWorld(null);
        }

        private void CreateWorld(string? startLocation, ContentDefinitions? content = null)
        {
            _sim = new SimTestWorld(content, startLocation: startLocation);
            _sim.DisableDecisions();
            _sim.Tick();
            _requests = new SimRequestWriter(_sim.World);
            var assets = new ContentAssetIndex(new ShippedContent().LoadCatalog());
            _watched = new WatchedLocation(_sim.World);
            _clock = new TickClock(_sim.World);
            _rejections = new Rejections(_sim.World, _clock);
            _roster = new CharacterReads(_sim.World).CreateRoster(assets, _clock, new ShippedPresentation().LoadConfig(), new LoadStatus());
            _locations = new SendableLocations(_sim.World, assets);
            _training = new TrainingProgress(new QuestsReader(_sim.World, assets));
            _quickStart = Create(new SimCommandSender(_requests));
            Read();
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

        /// <summary>A hire starts under manual control; the hero Quick start hires fights by itself.</summary>
        [Test]
        public void ItsHire_IsOnAutobattle()
        {
            _quickStart.Start();
            Run();

            Assert.That(_sim.EntityManager.GetComponentData<Control>(_sim.FindCharacter("Hero 1")).Mode, Is.EqualTo(ControlMode.Auto));
        }

        /// <summary>It switches only the hero it hires: a character that was there keeps the mode the player gave it.</summary>
        [Test]
        public void PoolCharacter_KeepsItsControlMode([Values(ControlMode.Auto, ControlMode.Manual)] ControlMode mode)
        {
            var a = _sim.Hire("a", "warrior");
            _sim.SetControlMode(a, mode);

            Read();
            _quickStart.Start();
            Run();

            Assert.That(_sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(_sim.EntityManager.GetComponentData<GroupMember>(a).Group), "precondition: it was sent");
            Assert.That(_sim.EntityManager.GetComponentData<Control>(a).Mode, Is.EqualTo(mode));
        }

        /// <summary>In a new game with one place open it opens the others first, then goes to the field as ever.</summary>
        [Test]
        public void ClosedLocations_OpenedFirst()
        {
            _sim.Dispose();
            CreateWorld("arena");
            Assert.That(_locations.All.Select(location => location.Id), Is.EqualTo(new[] { new ContentId("arena") }), "precondition: one place open");

            _quickStart.Start();
            _quickStart.Advance();
            Tick();
            Assert.That(_locations.AreAllOpen, Is.True);
            Assert.That(_sim.CountEntitiesWith<Character>(), Is.Zero, "a step of its own");
            Run();

            Assert.That(_quickStart.IsRunning, Is.False);
            var watched = _sim.GetSingleton<ObservedGroup>().Group;
            Assert.That(watched, Is.Not.EqualTo(Entity.Null));
            Assert.That(_sim.EntityManager.GetComponentData<Group>(watched).Location, Is.EqualTo(_sim.GetLocation("field")));
        }

        /// <summary>A training not done is done first, also where every location is open already.</summary>
        [Test]
        public void TrainingLeft_CompletedFirst([Values(null, "outpost")] string? startLocation)
        {
            _sim.Dispose();
            CreateWorld(startLocation, new ShippedContent().Create());
            _training.Read();
            Assert.That(_training.IsFinished, Is.False, "precondition");

            _quickStart.Start();
            _quickStart.Advance();
            Tick();
            _training.Read();
            Assert.That((_training.IsFinished, _locations.AreAllOpen, _sim.CountEntitiesWith<Character>()), Is.EqualTo((true, true, 0)));
            Run();

            Assert.That(_quickStart.IsRunning, Is.False);
            var watched = _sim.GetSingleton<ObservedGroup>().Group;
            Assert.That(_sim.EntityManager.GetComponentData<Group>(watched).Location, Is.EqualTo(_sim.GetLocation("field")));
        }

        /// <summary>Of several starter classes it hires the one the config names, not the first of the content.</summary>
        [Test]
        public void HiresItsConfiguredClass()
        {
            var config = Object.Instantiate(ShippedConfig());
            try
            {
                foreach (string key in new[] { "warrior", ArcherContent.Archer })
                {
                    config.QuickStartClass = new ShippedContent().LoadCatalog().Assets.OfType<ClassAsset>().Single(characterClass => characterClass.name == key);
                    var sender = new RecordingCommandSender();
                    var quickStart = Create(sender, config);

                    quickStart.Start();
                    quickStart.Advance();

                    Assert.That(sender.Hires.Select(hire => hire.ClassId), Is.EqualTo(new[] { new ContentId(key) }));
                }
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        /// <summary>A config without a class: it says so and stops, and nobody is hired.</summary>
        [Test]
        public void NoConfiguredClass_ReportsAndStops()
        {
            var config = Object.Instantiate(ShippedConfig());
            try
            {
                config.QuickStartClass = null!;
                var sender = new RecordingCommandSender();
                var quickStart = Create(sender, config);
                LogAssert.Expect(LogType.Error, config.CheckQuickStartClass());

                quickStart.Start();
                quickStart.Advance();

                Assert.That(quickStart.IsRunning, Is.False);
                Assert.That(sender.Hires, Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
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
                Tick();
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

            Read();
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
            _sim.EntityManager.AddComponentData(_sim.EntityManager.CreateEntity(), new DamageRequest { Target = a, Amount = PointReads.Hundredths(100000) });
            _sim.Tick();
            _sim.Recall(group);
            Assert.That(_sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null), "precondition: wiped out, recalled to the hub");
            _sim.Gold = 5000;

            Read();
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
            var quickStart = Create(sender);

            Read();
            quickStart.Start();
            Assert.That(quickStart.IsRunning, Is.False);
            for (int i = 0; i < MaxSteps; i++)
            {
                quickStart.Advance();
                Tick();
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

            Read();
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
            Tick();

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
                Tick();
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
            Read();
            _quickStart.Start();
            Run();
            Assert.That(_quickStart.IsRunning, Is.False, "precondition: the first run finished");
            // Back in the hub: a watched group in a location would leave Quick start nothing to do.
            _sim.Recall(_sim.GetSingleton<ObservedGroup>().Group);

            Read();
            _quickStart.Start();

            Assert.That(_quickStart.IsRunning, Is.True);
        }

        [Test]
        public void Advance_NotStarted_SendsNothing()
        {
            _quickStart.Advance();
            Tick();

            Assert.That(_sim.CountEntitiesWith<Character>(), Is.EqualTo(0));
        }

        /// <summary>
        /// Started while the save loads: the roster read before the load misses the group the save brings, so the first step
        /// waits for the first tick read after it and sends that group instead of hiring.
        /// </summary>
        [Test]
        public void HoldReleased_RosterStillOld_WaitsForTheNextRead()
        {
            var sender = new RecordingCommandSender();
            var quickStart = Create(sender);
            _requests.Hold();
            quickStart.Start();
            quickStart.Advance();
            var group = _sim.CreateGroup(_sim.Hire("a", "warrior"));
            _requests.Release();

            quickStart.Advance();
            Assert.That(sender.Sent, Is.Empty, "the roster read is the one from before the load");
            Read();
            quickStart.Advance();

            Assert.That(sender.Hires, Is.Empty);
            Assert.That(sender.Sent.Single().Kind, Is.EqualTo(SentCommandKind.SendGroup));
            Assert.That(sender.Sent[0].Target, Is.EqualTo(group));
        }

        /// <summary>The save may bring a watched group that is out in a location: then there is nothing to start, as at <see cref="QuickStart.Start"/>.</summary>
        [Test]
        public void HoldReleased_WatchedGroupIsOut_StopsWithoutACommand()
        {
            var sender = new RecordingCommandSender();
            var quickStart = Create(sender);
            _requests.Hold();
            quickStart.Start();
            quickStart.Advance();
            var group = _sim.CreateGroup(_sim.Hire("a", "warrior"));
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
            _sim.CreateGroup(_sim.Hire("b", "warrior"));
            _requests.Release();

            quickStart.Advance();
            Read();
            Assert.That(_watched.IsLocation, Is.True, "precondition: the watched group is out");
            quickStart.Advance();

            Assert.That(sender.Hires, Is.Empty);
            Assert.That(sender.Sent, Is.Empty, "the group waiting in the hub stays there");
            Assert.That(quickStart.IsRunning, Is.False);
        }

        /// <summary>A refusal in the tick after a step stops it, whatever the step brought.</summary>
        [Test]
        public void Advance_ReasonInTheTickAfterAStep_Stops()
        {
            _quickStart.Start();
            _quickStart.Advance();
            _sim.Tick();
            _sim.EntityManager.AddComponentData(_sim.EntityManager.CreateEntity(), new CommandRejectedEvent { Reason = "no" });
            Read();
            Assert.That(_roster.Snapshot.Value.Pool, Has.Count.EqualTo(1), "precondition: the hero was hired");

            _quickStart.Advance();

            Assert.That(_quickStart.IsRunning, Is.False);
        }

        /// <summary>Only a refused command stops it: the player may meanwhile be told why an action of their own was not sent.</summary>
        [Test]
        public void Advance_LineSaidByTheUi_GoesOn()
        {
            _quickStart.Start();
            _quickStart.Advance();
            _rejections.Say("Only in the village.");
            Tick();
            Assert.That(_rejections.Reasons, Is.EqualTo(new[] { "Only in the village." }), "precondition: said in the tick after the hire");

            Run();

            Assert.That(_quickStart.IsRunning, Is.False);
            var watched = _sim.GetSingleton<ObservedGroup>().Group;
            Assert.That(watched, Is.Not.EqualTo(Entity.Null), "it went on to its end");
            Assert.That(_sim.EntityManager.GetComponentData<Group>(watched).Location, Is.EqualTo(_sim.GetLocation("field")));
        }

        private QuickStart Create(ISimCommandSender commands, DevToolsConfig? config = null)
        {
            return new QuickStart(_sim.World, config != null ? config : ShippedConfig(), commands, new DevCommandSender(_requests), new Recruiter(_roster, commands), _clock, _watched, _roster, _locations, _training, _rejections);
        }

        private DevToolsConfig ShippedConfig()
        {
            return AssetDatabase.LoadAssetAtPath<DevToolsConfig>(DebugStage.ConfigPath);
        }

        /// <summary>The simulation ticks, then the presentation reads it.</summary>
        private void Tick()
        {
            _sim.Tick();
            Read();
        }

        private void Read()
        {
            _watched.Refresh();
            _clock.Observe(0f);
            _rejections.Sync();
            _roster.Read();
        }

        /// <summary>Frames of the dev tools: QuickStart steps, then the simulation ticks and is read.</summary>
        private void Run()
        {
            for (int i = 0; i < MaxSteps && _quickStart.IsRunning; i++)
            {
                _quickStart.Advance();
                Tick();
            }
        }
    }
}
