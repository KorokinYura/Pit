using NUnit.Framework;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Sim.Combat;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Tests.Presentation
{
    public sealed class SelectionTests
    {
        private SimTestWorld _sim = null!;
        private WatchedLocation _watched = null!;
        private Selection _selection = null!;
        private Entity _a;
        private Entity _b;
        private Entity _c;
        private Entity _group;
        private float _now;

        [SetUp]
        public void CreateWorld()
        {
            _now = 100f;
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _watched = new WatchedLocation(_sim.World);
            _selection = new Selection(_sim.World, _watched, new CharacterPlace(_sim.World), new CharacterHealth(_sim.World));
            // The group's order is the other way round than the ids'.
            _c = _sim.Hire("c", "warrior");
            _b = _sim.Hire("b", "warrior");
            _a = _sim.Hire("a", "warrior");
            _group = _sim.CreateGroup(_a, _b, _c);
            _sim.SendGroup(_group, "field");
            _sim.Observe(_group);
            Assert.That(IdOf(_a), Is.GreaterThan(IdOf(_b)), "precondition: a was hired after b");
            Assert.That(IdOf(_b), Is.GreaterThan(IdOf(_c)), "precondition: b was hired after c");
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
        }

        [Test]
        public void WatchGroup_SelectsFirstLivingInGroupOrder()
        {
            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null), "nothing before the first frame");

            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(_a));
        }

        /// <summary>One rule of living: whom the player couldn't select isn't selected for them.</summary>
        [Test]
        public void WatchGroup_MemberThatCannotBeSelected_Skipped()
        {
            _sim.EntityManager.RemoveComponent<LocationId>(_a);
            _watched.Refresh();
            Assert.That(_selection.TrySelect(_a), Is.False, "precondition: it isn't there");

            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(_b));
        }

        [Test]
        public void TrySelect_OwnGroupMember()
        {
            Sync();

            Assert.That(_selection.TrySelect(_c), Is.True);

            Assert.That(_selection.Selected, Is.EqualTo(_c));
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(_c), "a valid choice is kept");
        }

        [Test]
        public void TrySelect_EnemyOrOtherGroup_Refused()
        {
            var rat = TickUntilEnemyInField();
            var pooled = _sim.Hire("pooled", "warrior");
            var stranger = _sim.Hire("stranger", "warrior");
            var otherGroup = _sim.CreateGroup(stranger);
            _sim.SendGroup(otherGroup, "field");
            Assert.That(_sim.EntityManager.HasComponent<Health>(stranger), Is.True, "precondition: the stranger is a unit in the field");
            Sync();

            Assert.That(_selection.TrySelect(rat), Is.False, "an enemy");
            Assert.That(_selection.TrySelect(pooled), Is.False, "a character in the pool");
            Assert.That(_selection.TrySelect(stranger), Is.False, "a member of another group");
            Assert.That(_selection.TrySelect(Entity.Null), Is.False, "nothing");

            Assert.That(_selection.Selected, Is.EqualTo(_a));
        }

        /// <summary>The player may look at a dead one; it stays selected for as long as it lies.</summary>
        [Test]
        public void TrySelect_DeadMember_KeptWhileItLies()
        {
            Sync();
            Fell(_b);

            Assert.That(_selection.TrySelect(_b), Is.True);

            Assert.That(_selection.Selected, Is.EqualTo(_b));
            Sync();
            _sim.Tick();
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(_b));
        }

        [Test]
        public void TrySelect_DeadOfAnotherGroup_Refused()
        {
            var stranger = _sim.Hire("stranger", "warrior");
            _sim.SendGroup(_sim.CreateGroup(stranger), "field");
            Fell(stranger);
            Sync();

            Assert.That(_selection.TrySelect(stranger), Is.False);

            Assert.That(_selection.Selected, Is.EqualTo(_a));
        }

        /// <summary>Also when no frame saw it alive in between.</summary>
        [Test]
        public void DeadOneChosen_BackInTheGroup_Kept_DiesAgain_FirstLivingSelected([Values] bool isSeenAlive)
        {
            Fell(_b);
            Sync();
            Assert.That(_selection.TrySelect(_b), Is.True, "precondition");
            Sync();

            _sim.Rejoin(_group);
            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(_b), Is.False, "precondition: it is back");
            if (isSeenAlive)
            {
                Sync();
                Assert.That(_selection.Selected, Is.EqualTo(_b), "still the chosen one");
            }

            Fell(_b);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(_a));
        }

        /// <summary>Chosen alive, it is let go at each of its deaths.</summary>
        [Test]
        public void SelectedDies_BackSelectedAlive_DiesAgain_FirstLivingEachTime()
        {
            Sync();
            for (int death = 0; death < 2; death++)
            {
                Assert.That(_selection.TrySelect(_c), Is.True, "precondition: alive");
                Sync();
                Fell(_c);
                Sync();
                Assert.That(_selection.Selected, Is.EqualTo(_a), $"death {death}");
                _sim.Rejoin(_group);
                Sync();
                Assert.That(_selection.Selected, Is.EqualTo(_a), "its return changes nothing");
            }
        }

        [Test]
        public void DeadOneChosen_WatchMovesAwayAndBack_ChoiceForgotten([Values] bool isToHub)
        {
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "field");
            Fell(_b);
            Sync();
            Assert.That(_selection.TrySelect(_b), Is.True, "precondition");
            Sync();

            _sim.Observe(isToHub ? Entity.Null : otherGroup);
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(isToHub ? Entity.Null : other));
            _sim.Observe(_group);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(_a));
        }

        /// <summary>The Recall raises it in the hub, where nobody is selected by itself.</summary>
        [Test]
        public void DeadOneChosen_GroupRecalled_SelectionNone()
        {
            Fell(_b);
            Sync();
            Assert.That(_selection.TrySelect(_b), Is.True, "precondition");

            _sim.Recall(_group);
            Sync();

            Assert.That(_watched.IsLocation, Is.False, "precondition: in the hub");
            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void Pick_DeadMemberOfUnwatchedGroup_AppliedWhenWatched()
        {
            var other = HubGroup(out _, out var second);
            _sim.SendGroup(other, "cellar");
            Fell(second);
            Sync();

            _selection.Pick(second);
            _sim.Observe(other);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(second), "not the first living one");
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(second), "kept");
        }

        [Test]
        public void SelectedDies_NextLivingSelected()
        {
            // The views drawn too, so the dead member's body lies on screen.
            using var rig = new PresentationRig();
            using var frame = new PresentationFrame(_sim, rig);
            DrawAndSync(frame);
            Assert.That(_selection.Selected, Is.EqualTo(_a), "precondition: a is selected");

            _sim.RequestDamage(_a, 100000);
            _sim.Tick();
            DrawAndSync(frame);

            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(_a), Is.True, "precondition: a is dead in the field");
            Assert.That(frame.Bodies.Count, Is.EqualTo(1), "precondition: its body lies on screen");
            Assert.That(_selection.Selected, Is.EqualTo(_b));
        }

        [Test]
        public void SelectedDeadButNotYetGone_SelectsNextLiving()
        {
            Sync();
            _sim.DisableSystem<CharacterDeathSystem>();

            _sim.RequestDamage(_a, 100000);
            _sim.Tick();
            Assert.That(_sim.EntityManager.IsComponentEnabled<Dead>(_a), Is.True, "precondition: a is dead and still in the group");
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(_b));
        }

        [Test]
        public void LastMemberDies_SelectionNone()
        {
            var solo = _sim.Hire("solo", "warrior");
            var soloGroup = _sim.CreateGroup(solo);
            _sim.SendGroup(soloGroup, "field");
            _sim.Observe(soloGroup);
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(solo), "precondition: the solo character is selected");

            _sim.RequestDamage(solo, 100000);
            TickUntilFallen(solo);

            Assert.DoesNotThrow(Sync);
            Assert.That(_watched.IsLocation, Is.True, "the wiped group lies in the field, still watched");
            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null));
            Assert.That(_selection.TrySelect(solo), Is.True, "until the player picks somebody");
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(solo));
        }

        [Test]
        public void WatchedGroupWiped_Rejoin_SelectsTheRejoined()
        {
            var solo = WipedSoloGroupIn("field", out var soloGroup);
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null), "precondition: nothing to select, a frame later");

            _sim.Rejoin(soloGroup);
            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(solo), Is.False, "precondition: solo rejoined");
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(solo));
        }

        [Test]
        public void WatchedGroupWiped_OneJoinsIt_SelectsTheJoined()
        {
            _sim.ActiveCharacterLimit = 10;
            WipedSoloGroupIn("field", out var soloGroup);
            var joined = _sim.Hire("joined", "warrior");

            _sim.MoveMember(joined, soloGroup);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(joined));
        }

        [Test]
        public void WatchedGroupWiped_DeadOneChosen_OneJoinsIt_SelectionKept()
        {
            _sim.ActiveCharacterLimit = 10;
            var solo = WipedSoloGroupIn("field", out var soloGroup);
            var joined = _sim.Hire("joined", "warrior");
            Assert.That(_selection.TrySelect(solo), Is.True, "precondition: the dead one is chosen");

            _sim.MoveMember(joined, soloGroup);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(solo));
        }

        [Test]
        public void WatchedGroup_OneJoinsIt_SelectionKept_JoinedSelectable()
        {
            _sim.ActiveCharacterLimit = 10;
            var joined = _sim.Hire("joined", "warrior");
            Sync();
            _selection.TrySelect(_b);

            _sim.MoveMember(joined, _group);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(_b));
            Assert.That(_selection.TrySelect(joined), Is.True);
        }

        [Test]
        public void HubView_SelectedJoinsAGroupInLocation_SelectsNone()
        {
            _sim.ActiveCharacterLimit = 10;
            var pooled = _sim.Hire("pooled", "warrior");
            _sim.Observe(Entity.Null);
            Sync();
            Assert.That(_selection.TrySelect(pooled), Is.True, "precondition");

            _sim.MoveMember(pooled, _group);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null), "as a member of a group that is sent");
            _selection.Pick(pooled);
            _sim.Observe(_group);
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(pooled), "a click on it watches its group");
        }

        [Test]
        public void WatchedGroupWiped_WatchingAnotherLocation_SelectsALivingMemberThere()
        {
            WipedSoloGroupIn("cellar", out _);
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null), "precondition: nothing to select, a frame later");

            _sim.Observe(_group);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(_a), "a, in the field");
        }

        [Test]
        public void WatchedGroupWiped_WatchingALivingGroupThere_SelectsItsMember()
        {
            WipedSoloGroupIn("field", out _);
            Sync();

            _sim.Observe(_group);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(_a), "the same location, another group");
        }

        [Test]
        public void WatchedGroupChanges_SelectsInTheNewGroup()
        {
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "cellar");
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(_a), "precondition: a is selected");

            _sim.Observe(otherGroup);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(other));
        }

        [Test]
        public void HubView_SelectionNone()
        {
            Sync();

            _sim.Observe(Entity.Null);
            _sim.Tick();
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null));
            Assert.That(_selection.TrySelect(_a), Is.False, "a is in the field");
        }

        [Test]
        public void WatchedGroupRecalled_SelectionNone()
        {
            Sync();

            _sim.Recall(_group);
            _sim.Tick();
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void HubView_SelectsPoolCharacter()
        {
            var pooled = _sim.Hire("pooled", "warrior");
            _sim.Observe(Entity.Null);
            Sync();

            Assert.That(_selection.TrySelect(pooled), Is.True);

            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(pooled), "kept");
        }

        [Test]
        public void HubView_SelectsHubGroupMember()
        {
            var hubGroup = HubGroup(out var first, out var second);
            _sim.Observe(Entity.Null);
            Sync();

            Assert.That(_selection.TrySelect(second), Is.True);
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(second), "no group watched");

            _sim.Observe(hubGroup);
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(second), "its group watched: still the hub view");
            Assert.That(_selection.TrySelect(first), Is.True);
        }

        [Test]
        public void HubView_RefusesCharacterInLocation()
        {
            var pooled = _sim.Hire("pooled", "warrior");
            _sim.Observe(Entity.Null);
            Sync();
            _selection.TrySelect(pooled);

            Assert.That(_selection.TrySelect(_a), Is.False);

            Assert.That(_selection.Selected, Is.EqualTo(pooled));
        }

        [Test]
        public void HubView_SelectsFallenOfALoadedGroup()
        {
            HubGroup(out var first, out _);
            _sim.EntityManager.SetComponentEnabled<Fallen>(first, true);
            _sim.Observe(Entity.Null);
            Sync();

            Assert.That(_selection.TrySelect(first), Is.True);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(first), "kept");
        }

        [Test]
        public void FirstLivingOf_SkipsTheDead([Values] bool isInHub)
        {
            var group = isInHub ? HubGroup(out _, out _) : _group;
            _sim.Observe(isInHub ? Entity.Null : _group);
            var members = _sim.EntityManager.GetBuffer<GroupMemberEntry>(group);
            var (first, second) = (members[0].Character, members[1].Character);
            if (isInHub)
            {
                _sim.EntityManager.SetComponentEnabled<Fallen>(first, true);
            }
            else
            {
                Fell(first);
            }

            Sync();

            Assert.That(_selection.FirstLivingOf(group), Is.EqualTo(second));
        }

        [Test]
        public void HubView_NoAutomaticPick()
        {
            var hubGroup = HubGroup(out _, out _);
            _sim.Observe(hubGroup);

            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void HubView_SelectedMovedIntoUnwatchedGroupSent_SelectsNone()
        {
            var hubGroup = HubGroup(out _, out _);
            var pooled = _sim.Hire("pooled", "warrior");
            _sim.Observe(Entity.Null);
            Sync();
            _selection.TrySelect(pooled);

            _sim.MoveMember(pooled, hubGroup);
            Assert.That(_sim.EntityManager.GetComponentData<GroupMember>(pooled).Group, Is.EqualTo(hubGroup), "precondition: moved");
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(pooled), "still in the hub");
            _sim.SendGroup(hubGroup, "cellar");
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void WatchedHubGroupSent_SelectsFirstLiving()
        {
            var hubGroup = HubGroup(out var first, out var second);
            _sim.Observe(hubGroup);
            Sync();
            Assert.That(_selection.TrySelect(second), Is.True, "precondition");

            _sim.SendGroup(hubGroup, "cellar");
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(first));
        }

        [Test]
        public void WatchLocation_DropsHubSelection_SelectsFirstLiving()
        {
            var pooled = _sim.Hire("pooled", "warrior");
            _sim.Observe(Entity.Null);
            Sync();
            Assert.That(_selection.TrySelect(pooled), Is.True, "precondition");

            _sim.Observe(_group);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(_a));
        }

        [Test]
        public void Pick_AppliedWhenHubViewOn()
        {
            var pooled = _sim.Hire("pooled", "warrior");
            Sync();

            _selection.Pick(pooled);
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(_a), "the field is still watched");
            _sim.Observe(Entity.Null);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(pooled));
        }

        [Test]
        public void Pick_MemberOfUnwatchedGroup_AppliedWhenWatched()
        {
            var other = HubGroup(out _, out var second);
            _sim.SendGroup(other, "cellar");
            Sync();

            _selection.Pick(second);
            _sim.Observe(other);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(second), "not the group's first member");
        }

        [Test]
        public void Pick_WatchAlreadyRight_AppliedWithoutATick()
        {
            Sync();

            _selection.Pick(_b);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(_b));
        }

        [Test]
        public void Pick_DroppedWhenWatchChangedElsewhere()
        {
            var pooled = _sim.Hire("pooled", "warrior");
            var other = HubGroup(out var first, out _);
            _sim.SendGroup(other, "cellar");
            Sync();

            _selection.Pick(pooled);
            _sim.Observe(other);
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(first));
            _sim.Observe(Entity.Null);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void Pick_ObserveRefused_DroppedAfterTick()
        {
            var pooled = _sim.Hire("pooled", "warrior");
            Sync();

            _selection.Pick(pooled);
            _sim.Tick();
            Sync();
            _sim.Observe(Entity.Null);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void Pick_ReplacedByTrySelect()
        {
            var pooled = _sim.Hire("pooled", "warrior");
            Sync();

            _selection.Pick(pooled);
            Assert.That(_selection.TrySelect(_b), Is.True);
            _sim.Observe(Entity.Null);
            Sync();

            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null));
        }

        /// <summary>One frame of the loop's order: the watched location, then the selection.</summary>
        private void Sync()
        {
            _watched.Refresh();
            _selection.Sync();
        }

        /// <summary>One frame of the loop's order with the views: the watched location, map and clock, the views, then the selection.</summary>
        private void DrawAndSync(PresentationFrame frame)
        {
            _now += 1f;
            frame.Observe(_now);
            frame.Sync(_now);
            Sync();
        }

        /// <summary>A solo group sent to the location, watched, whose only member dies; the selection has seen it.</summary>
        private Entity WipedSoloGroupIn(string location, out Entity soloGroup)
        {
            var solo = _sim.Hire("solo", "warrior");
            soloGroup = _sim.CreateGroup(solo);
            _sim.SendGroup(soloGroup, location);
            _sim.Observe(soloGroup);
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(solo), "precondition: the solo character is selected");
            _sim.RequestDamage(solo, 100000);
            TickUntilFallen(solo);
            Sync();
            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null), "precondition: the wiped group has nothing to select");
            return solo;
        }

        /// <summary>A group of two new characters waiting in the hub, its first one hired last.</summary>
        private Entity HubGroup(out Entity first, out Entity second)
        {
            _sim.SetSingleton(new ActiveCharacterLimit { Value = 10 });
            second = _sim.Hire("second", "warrior");
            first = _sim.Hire("first", "warrior");
            var group = _sim.CreateGroup(first, second);
            Assert.That(group, Is.Not.EqualTo(Entity.Null), "precondition: a group");
            return group;
        }

        /// <summary>Dies out in a location and lies there.</summary>
        private void Fell(Entity character)
        {
            _sim.RequestDamage(character, 100000);
            TickUntilFallen(character);
        }

        private void TickUntilFallen(Entity character)
        {
            for (int i = 0; i < 10 && _sim.EntityManager.HasComponent<LocalTransform>(character); i++)
            {
                _sim.Tick();
            }

            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(character), Is.True, "precondition: the character died and lies in its location, no longer a unit");
        }

        private Entity TickUntilEnemyInField()
        {
            int fieldIndex = _sim.EntityManager.GetComponentData<Location>(_sim.GetLocation("field")).Index;
            for (int i = 0; i < 20; i++)
            {
                using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>());
                using var enemies = query.ToEntityArray(Allocator.Temp);
                foreach (var enemy in enemies)
                {
                    if (_sim.EntityManager.GetSharedComponent<LocationId>(enemy).Index == fieldIndex)
                    {
                        return enemy;
                    }
                }

                _sim.Tick();
            }

            throw new AssertionException("No enemy appeared in the field.");
        }

        private ulong IdOf(Entity entity)
        {
            return _sim.EntityManager.GetComponentData<PersistentId>(entity).Value;
        }
    }
}
