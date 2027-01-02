using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Locations
{
    /// <summary>
    /// A boss location entered through a passage of the arena: the key it takes and the way back to the arena. The den and every entry
    /// are those of <see cref="BossRunTests"/>; nobody decides anything unless a test says so.
    /// </summary>
    public sealed class BossRunByPassageTests
    {
        private const string Arena = PassageContent.Arena;
        private const string Den = TestContent.Den;
        private const string Key = TestContent.DenKey;
        private const int LootTicks = 300;
        private const int WipeTicks = 30;
        private static readonly float2 Entry = new float2(1.5f, 1.5f);

        private readonly PassageContent _passages = new PassageContent();
        private readonly NpcContent _crews = new NpcContent();
        private SimTestWorld _sim = null!;
        // The content's locations: a den made for a second group at once comes after them.
        private int _locationCount;

        [SetUp]
        public void CreateWorld()
        {
            var content = _passages.CreateWithDen();
            _locationCount = content.Locations.Count;
            _sim = new SimTestWorld(content, decisions: false, ticks: 1);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
        }

        [Test]
        public void InAndBack_TheDeadComeAlongDead()
        {
            var crew = _crews.Crew(_sim, 3);
            Kill(crew[2]);
            uint fallTick = _sim.EntityManager.GetComponentData<Fallen>(crew[2]).Tick;

            Enter(crew[0]);

            var run = _sim.EntityManager.GetComponentData<BossRun>(_sim.GetLocation(Den));
            Assert.That((run.Group, run.ReturnIndex, run.EndTick), Is.EqualTo((GroupOf(crew[0]), IndexOf(_sim.GetLocation(Arena)), 0u)));
            Assert.That(_sim.GetSingleton<LastRunStart>().Tick, Is.EqualTo(_sim.GetSingleton<Pit.Sim.Core.SimClock>().Tick));
            AssertTogether(crew, _sim.GetLocation(Den));
            Assert.That(CountIn<EnemyUnit>(_sim.GetLocation(Den)), Is.EqualTo(1), "the boss stands there");

            KillBoss();
            _sim.Tick(LootTicks);
            Assert.That(PlaceOf(crew[0]), Is.EqualTo(_sim.GetLocation(Den)), "the loot time");
            _sim.Tick();

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            AssertTogether(crew, _sim.GetLocation(Arena));
            Assert.That(math.distance(_sim.LocalPosition(crew[0]), Entry), Is.LessThan(0.05f), "at the arena's entry");
            Assert.That(_sim.EntityManager.GetComponentData<Fallen>(crew[2]).Tick, Is.EqualTo(fallTick));
            AssertDenIsEmpty();

            void AssertTogether(Entity[] members, Entity location)
            {
                Assert.That(PlaceOf(members[0]), Is.EqualTo(location));
                Assert.That(members.Select(member => _sim.EntityManager.IsComponentEnabled<Fallen>(member)), Is.EqualTo(new[] { false, false, true }));
                var units = new[] { members[0], members[1], _sim.EntityManager.GetComponentData<Fallen>(members[2]).Body };
                Assert.That(units.Select(unit => _sim.EntityManager.GetSharedComponent<LocationId>(unit).Index), Has.All.EqualTo(IndexOf(location)));
            }
        }

        [Test]
        public void Wipe_BringsHome_Alive()
        {
            var crew = _crews.Crew(_sim, 2);
            Enter(crew[0]);

            Kill(crew[0]);
            Kill(crew[1]);
            _sim.Tick(WipeTicks + 1);

            AssertHome(crew);
            AssertDenIsEmpty();
        }

        /// <summary>Also when the boss died first: who is left dead at the end of the loot time has nobody to go back with.</summary>
        [Test]
        public void WipeAfterTheBoss_BringsHome()
        {
            var crew = _crews.Crew(_sim, 2);
            Enter(crew[0]);
            KillBoss();
            _sim.Tick(LootTicks - 5);

            _sim.RequestDamage(crew[0], 100_000);
            Kill(crew[1]);
            _sim.Tick(WipeTicks + 1);

            AssertHome(crew);
        }

        /// <summary>The only one left is getting up when the run is over: it goes back once it stands, and no recall comes before.</summary>
        [Test]
        public void EndWhileTheLastOneGetsUp_BackOnceItStands()
        {
            var hero = _crews.Crew(_sim).Single();
            Enter(hero);
            KillBoss();
            int riseTicks = _sim.GetSingleton<Pit.Sim.Core.SimConfig>().RiseTicks;
            _sim.Tick(LootTicks - 5);
            Kill(hero);
            _sim.Queue(new ReviveRequest { Character = hero, Percent = 30 });
            _sim.Tick();

            int waited = 0;
            uint end = _sim.EntityManager.GetComponentData<BossRun>(_sim.GetLocation(Den)).EndTick;
            while (_sim.EntityManager.IsComponentEnabled<Fallen>(hero) && waited <= riseTicks)
            {
                Assert.That(PlaceOf(hero), Is.EqualTo(_sim.GetLocation(Den)), $"{waited} ticks later");
                _sim.Tick();
                waited++;
            }

            Assert.That(_sim.GetSingleton<Pit.Sim.Core.SimClock>().Tick, Is.GreaterThan(end + 1), "precondition: it got up past the end");
            _sim.Tick(2);

            Assert.That(PlaceOf(hero), Is.EqualTo(_sim.GetLocation(Arena)));
            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.False);
            Assert.That(_sim.RejectionReasons(), Is.Empty);
            AssertDenIsEmpty();
        }

        [Test]
        public void Recall_BringsHome()
        {
            var crew = _crews.Crew(_sim);
            Enter(crew[0]);

            _sim.Recall(GroupOf(crew[0]));

            AssertHome(crew);
            AssertDenIsEmpty();
        }

        /// <summary>The way back leads through no village, so it doesn't wait for one.</summary>
        [Test]
        public void Back_WithTheHubClosed()
        {
            var crew = _crews.Crew(_sim);
            _sim.CloseLocation(PassageContent.Hub);
            Enter(crew[0]);

            KillBoss();
            _sim.Tick(LootTicks + 1);

            Assert.That(PlaceOf(crew[0]), Is.EqualTo(_sim.GetLocation(Arena)));
            Assert.That(_sim.RejectionReasons(), Is.Empty);
        }

        /// <summary>The order was taken with a key in the stash; another group goes in with it before the walker arrives.</summary>
        [Test]
        public void KeySpentOnTheWay_TheGroupStays_IsTold()
        {
            _sim.Dispose();
            _sim = new SimTestWorld(_passages.CreateWithDen(), enemyDecisions: false, ticks: 1);
            var crew = _crews.Crew(_sim, 2);
            var other = _sim.CreateGroup(_sim.Hire("other", "warrior"));
            _sim.Give(_sim.Stash, Key, 1);
            _sim.OrderManualApproach(crew[0], _passages.Find(_sim, Den));
            Assert.That(_sim.RejectionReasons(), Is.Empty, "precondition: ordered");

            _sim.SendGroup(other, Den);
            var reasons = _sim.RejectionReasons();
            for (int i = 0; i < 200 && reasons.Length == 0; i++)
            {
                _sim.Tick();
                reasons = _sim.RejectionReasons();
            }

            Assert.That(reasons, Is.EqualTo(new[] { LocationRefusals.NoKey }));
            Assert.That(PlaceOf(crew[0]), Is.EqualTo(_sim.GetLocation(Arena)));
            Assert.That(math.distance(_sim.LocalPosition(crew[0]), PassageContent.Burrow), Is.LessThan(2f), "where it walked to");
            _sim.Tick(5);
            Assert.That(_sim.RejectionReasons(), Is.Empty, "told once");
        }

        /// <summary>A send of the same tick is handled first, so it takes the one key.</summary>
        [Test]
        public void SendAndPassageInOneTick_OneKey_TheSendGoes()
        {
            var crew = _crews.Crew(_sim);
            var other = _sim.Hire("other", "warrior");
            var group = _sim.CreateGroup(other);
            _sim.Give(_sim.Stash, Key, 1);

            QueueUse(crew[0]);
            _sim.SendGroup(group, Den);

            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { LocationRefusals.NoKey }));
            Assert.That((PlaceOf(other), PlaceOf(crew[0])), Is.EqualTo((_sim.GetLocation(Den), _sim.GetLocation(Arena))));
        }

        [Test]
        public void TwoGroupsInOneTick_OneKey_TheOlderGoes()
        {
            var (first, second) = TwoCrews();
            _sim.Give(_sim.Stash, Key, 1);

            QueueUse(second);
            QueueUse(first);
            _sim.Tick();

            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { LocationRefusals.NoKey }));
            Assert.That((PlaceOf(first), PlaceOf(second)), Is.EqualTo((_sim.GetLocation(Den), _sim.GetLocation(Arena))));
        }

        [Test]
        public void TwoGroups_EachHasItsOwnDen_BothComeBack()
        {
            var (first, second) = TwoCrews();
            _sim.Give(_sim.Stash, Key, 2);
            QueueUse(first);
            QueueUse(second);
            _sim.Tick();
            Assert.That(PlaceOf(first), Is.Not.EqualTo(PlaceOf(second)));
            Assert.That(new[] { first, second }.Select(hero => _sim.EntityManager.GetComponentData<Location>(PlaceOf(hero)).DefinitionId), Has.All.EqualTo(new ContentId(Den)));

            KillBoss();
            _sim.Tick(LootTicks + 1);

            Assert.That((PlaceOf(first), PlaceOf(second)), Is.EqualTo((_sim.GetLocation(Arena), _sim.GetLocation(Arena))));
            Assert.That(_sim.RejectionReasons(), Is.Empty);
        }

        /// <summary>Nobody in the group is alive when it is there: it stays, and the key with it.</summary>
        [Test]
        public void DeadGroup_TakesNoKey()
        {
            var crew = _crews.Crew(_sim);
            _sim.Give(_sim.Stash, Key, 1);
            Kill(crew[0]);

            QueueUse(crew[0]);
            _sim.Tick();

            Assert.That((PlaceOf(crew[0]), _sim.CountOf(_sim.Stash, Key)), Is.EqualTo((_sim.GetLocation(Arena), 1)));
            Assert.That(_sim.GetSingleton<LastRunStart>().Tick, Is.Zero);
        }

        /// <summary>A recall in the tick of the way back wins; who is in no run of its own stays where it is.</summary>
        [Test]
        public void LeaveRun_OutsideARunFromAPassage_IsDropped()
        {
            var crew = _crews.Crew(_sim);
            LeaveRun(crew[0]);
            _sim.Tick();
            Assert.That(PlaceOf(crew[0]), Is.EqualTo(_sim.GetLocation(Arena)));

            var sent = _sim.Hire("sent", "warrior");
            _sim.Give(_sim.Stash, Key, 1);
            _sim.SendGroup(_sim.CreateGroup(sent), Den);
            LeaveRun(sent);
            _sim.Tick();
            Assert.That(PlaceOf(sent), Is.EqualTo(_sim.GetLocation(Den)), "it came from the village");
            _sim.Recall(GroupOf(sent));

            Enter(crew[0]);
            LeaveRun(crew[0]);
            _sim.Recall(GroupOf(crew[0]));
            AssertHome(crew);
            Assert.That(_sim.RejectionReasons(), Is.Empty);
        }

        /// <summary>The older group's hero first.</summary>
        private (Entity First, Entity Second) TwoCrews()
        {
            return (_crews.Crew(_sim, name: "first").Single(), _crews.Crew(_sim, name: "second").Single());
        }

        /// <summary>The hero's group goes in with a key of its own.</summary>
        private void Enter(Entity hero)
        {
            _sim.Give(_sim.Stash, Key, 1);
            QueueUse(hero);
            _sim.Tick();
            Assert.That(_sim.RejectionReasons(), Is.Empty);
            Assert.That((PlaceOf(hero), _sim.CountOf(_sim.Stash, Key)), Is.EqualTo((_sim.GetLocation(Den), 0)), "precondition: in the den");
        }

        private void QueueUse(Entity hero)
        {
            _sim.Queue(new UsePassageRequest { Group = GroupOf(hero), Passage = _passages.Find(_sim, Den) });
        }

        private void LeaveRun(Entity hero)
        {
            _sim.Queue(new LeaveRunRequest { Group = GroupOf(hero) });
        }

        private void Kill(Entity hero)
        {
            _sim.RequestDamage(hero, 100_000);
            _sim.Tick();
            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: dead");
        }

        /// <summary>In every den.</summary>
        private void KillBoss()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(typeof(EnemyUnit), typeof(LocationId));
            using var enemies = query.ToEntityArray(Allocator.Temp);
            foreach (var enemy in enemies)
            {
                int index = _sim.EntityManager.GetSharedComponent<LocationId>(enemy).Index;
                if (index == IndexOf(_sim.GetLocation(Den)) || index >= _locationCount)
                {
                    _sim.RequestDamage(enemy, 100_000);
                }
            }

            _sim.Tick();
        }

        private Entity GroupOf(Entity hero)
        {
            return _sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
        }

        private Entity PlaceOf(Entity hero)
        {
            return _sim.EntityManager.GetComponentData<Group>(GroupOf(hero)).Location;
        }

        private int IndexOf(Entity location)
        {
            return _sim.EntityManager.GetComponentData<Location>(location).Index;
        }

        private int CountIn<T>(Entity location)
        {
            using var query = _sim.EntityManager.CreateEntityQuery(typeof(T), typeof(LocationId));
            query.SetSharedComponentFilter(new LocationId { Index = IndexOf(location) });
            return query.CalculateEntityCount();
        }

        private void AssertHome(Entity[] crew)
        {
            Assert.That(PlaceOf(crew[0]), Is.EqualTo(Entity.Null), "the group is home");
            Assert.That(crew.Select(member => _sim.EntityManager.IsComponentEnabled<Fallen>(member)), Has.All.False, "everybody lives");
        }

        private void AssertDenIsEmpty()
        {
            var den = _sim.GetLocation(Den);
            Assert.That((CountIn<EnemyUnit>(den), CountIn<GroundItem>(den), _sim.EntityManager.IsComponentEnabled<BossRun>(den)), Is.EqualTo((0, 0, false)), "the den is empty");
            _sim.AssertNoBodyLeaks();
        }
    }
}
