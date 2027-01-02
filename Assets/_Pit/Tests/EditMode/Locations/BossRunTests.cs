using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Physics;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Tests.Locations
{
    /// <summary>
    /// A run in a boss location: what an entry takes, what ends the run and what the next one finds. The den holds a rat king, which
    /// doesn't see the entry; nobody decides anything unless a test says so.
    /// </summary>
    public sealed class BossRunTests
    {
        private const string Den = TestContent.Den;
        private const string Key = TestContent.DenKey;
        private const int LootTicks = 300;
        private const int WipeTicks = 30;
        private const int RiseTicks = 10;
        private const int Impact = ReviveContent.ImpactTicks;
        /// <summary>The locations of the content, the den last.</summary>
        private const int LocationCount = 5;
        private const int DenIndex = LocationCount - 1;
        private static readonly float2 Entry = new float2(1.5f, 1.5f);

        private SimTestWorld _sim = null!;

        [SetUp]
        public void CreateWorld()
        {
            _sim = NewSim();
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
        }

        [Test]
        public void Entry_TakesOneKey_BossStandsThere()
        {
            var group = NewGroup("a");
            _sim.Give(Hero("a"), Key, 2);

            _sim.SendGroup(group, Den);

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            Assert.That(_sim.CountOf(Hero("a"), Key), Is.EqualTo(1));
            Assert.That(PlaceOf(group), Is.EqualTo(_sim.GetLocation(Den)));
            Assert.That(_sim.EntityManager.HealthOf(Bosses(group).Single()), Is.EqualTo(120));
            Assert.That(IsOn(PlaceOf(group)), Is.True);
            var run = RunOf(group);
            Assert.That((run.Group, run.ReturnIndex, run.EndTick), Is.EqualTo((group, -1, 0u)));
        }

        [Test]
        public void Den_BeforeAnEntry_IsEmpty_AndNoOtherLocationHasARun()
        {
            _sim.Tick(5);

            Assert.That(EnemiesIn(DenIndex), Is.Empty);
            Assert.That(IsOn(_sim.GetLocation(Den)), Is.False);
            Assert.That(_sim.EntityManager.HasComponent<BossRun>(_sim.GetLocation("field")), Is.False);
            Assert.That(EnemiesIn(0), Has.Length.EqualTo(1), "an ordinary location's slots are due at once");
        }

        [Test]
        public void Entry_WithoutAKey_Refused_NothingChanges()
        {
            var group = NewGroup("a");
            _sim.Give(_sim.Stash, "coal", 3);

            _sim.SendGroup(group, Den);

            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { "There is no key to go in." }));
            Assert.That(PlaceOf(group), Is.EqualTo(Entity.Null));
            Assert.That(IsOn(_sim.GetLocation(Den)), Is.False);
            Assert.That(EnemiesIn(DenIndex), Is.Empty);
            Assert.That(Count<Location>(), Is.EqualTo(LocationCount));
        }

        /// <summary>A refusal of another kind comes first and takes no key.</summary>
        [Test]
        public void Entry_IntoAClosedDen_TakesNoKey()
        {
            var group = NewGroup("a");
            _sim.Give(_sim.Stash, Key, 1);
            _sim.CloseLocation(Den);

            _sim.SendGroup(group, Den);

            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { LocationRefusals.LocationClosed }));
            Assert.That(_sim.CountOf(_sim.Stash, Key), Is.EqualTo(1));
        }

        /// <summary>Review Focus 5: the living members' bags in the group's order, then the stash; a lock holds no key back, a dead member's bag does.</summary>
        [Test]
        public void Keys_LivingBagsInOrder_ThenTheStash_CountedAsTaken()
        {
            var group = NewGroup("a", "b", "dead");
            var (first, second, dead) = (Hero("a"), Hero("b"), Hero("dead"));
            _sim.Put(_sim.InventoryOf(first), 3, Key, 1, isLocked: true);
            _sim.Give(second, Key, 1);
            _sim.Give(dead, Key, 1);
            _sim.Give(_sim.Stash, "coal", 1);
            _sim.Give(_sim.Stash, Key, 1);
            var owners = new[] { first, second, _sim.Stash };

            for (int entry = 0; entry < owners.Length; entry++)
            {
                // Dead in the village, as right after a load.
                _sim.EntityManager.SetComponentEnabled<Fallen>(dead, true);
                Assert.That(CountFor(group), Is.EqualTo(owners.Length - entry), $"before entry {entry}");

                _sim.SendGroup(group, Den);

                Assert.That(_sim.RejectionReasons(), Is.Empty, $"entry {entry}");
                Assert.That(owners.Select(owner => _sim.CountOf(owner, Key)), Is.EqualTo(owners.Select((_, index) => index > entry ? 1 : 0)), $"entry {entry}");
                _sim.Recall(group);
            }

            Assert.That(_sim.EntityManager.GetBuffer<InventorySlot>(_sim.Stash).Length, Is.EqualTo(1), "the stash keeps no empty tail");
            _sim.EntityManager.SetComponentEnabled<Fallen>(dead, true);
            Assert.That(CountFor(group), Is.Zero);
            _sim.SendGroup(group, Den);
            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { LocationRefusals.NoKey }));
            Assert.That(_sim.CountOf(dead, Key), Is.EqualTo(1));
        }

        [Test]
        public void BossDead_LootLiesUntilTheEnd_GroupHome()
        {
            var group = Enter("a");
            var den = PlaceOf(group);

            Kill(Bosses(group).Single());

            Assert.That(RunOf(group).EndTick, Is.EqualTo(_sim.CurrentTick + LootTicks));
            Assert.That(Count<GroundItem>(), Is.Positive, "precondition: it dropped something");
            var late = _sim.DropItem("coal", 1, Den, new float2(5.5f, 5.5f));
            for (int i = 0; i < LootTicks - 1; i++)
            {
                _sim.Tick();
                Assert.That(EnemiesIn(DenIndex), Is.Empty, "the boss never comes again within a run");
            }

            _sim.Teleport(Hero("a"), new float2(5.5f, 5.5f));
            _sim.Tick();
            Assert.That(_sim.EntityManager.Exists(late), Is.False);
            Assert.That(_sim.CountOf(Hero("a"), "coal"), Is.EqualTo(1), "picked up in the last tick");
            Assert.That(PlaceOf(group), Is.EqualTo(den), "still there");

            _sim.Tick();

            AssertHomeAndEmpty(group);
            Assert.That(_sim.RejectionReasons(), Is.Empty);
        }

        /// <summary>A zone of several is done only when the last of them is dead.</summary>
        [Test]
        public void OneOfTwoDead_RunGoesOn()
        {
            var content = Content();
            content.Locations.Find(location => location.Key == Den).SpawnZones[0].Count = 2;
            _sim.Dispose();
            _sim = NewSim(content);
            var group = Enter("a");
            var bosses = Bosses(group);

            Kill(bosses[0]);
            Assert.That(RunOf(group).EndTick, Is.Zero);

            Kill(bosses[1]);
            Assert.That(RunOf(group).EndTick, Is.EqualTo(_sim.CurrentTick + LootTicks));
        }

        [Test]
        public void GroupDead_HomeAliveAfterTheWipeTicks_BossGone()
        {
            var group = Enter("a", "b");
            Kill(Hero("a"));
            Assert.That(RunOf(group).EndTick, Is.Zero, "one lives");

            Kill(Hero("b"));

            Assert.That(RunOf(group).EndTick, Is.EqualTo(_sim.CurrentTick + WipeTicks));
            _sim.Tick(WipeTicks);
            Assert.That(PlaceOf(group), Is.Not.EqualTo(Entity.Null), "lies there until then");
            _sim.Tick();
            AssertHomeAndEmpty(group);
        }

        /// <summary>Review Focus 3: the run ends once, at the wipe's time.</summary>
        [Test]
        public void BossAndLastMember_DieInOneTick_EndsOnce()
        {
            var group = Enter("a");
            _sim.RequestDamage(Hero("a"), 100_000);

            Kill(Bosses(group).Single());

            Assert.That(IsFallen("a"), Is.True, "precondition: both died");
            Assert.That(RunOf(group).EndTick, Is.EqualTo(_sim.CurrentTick + WipeTicks));
            _sim.Tick(WipeTicks + 1);
            AssertHomeAndEmpty(group);
            for (int i = 0; i < LootTicks; i++)
            {
                Assert.That(_sim.RejectionReasons(), Is.Empty, "no second recall");
                _sim.Tick();
            }
        }

        [TestCase(LootTicks - 10, 10)]
        [TestCase(10, WipeTicks)]
        public void GroupDeadAfterTheBoss_TheSoonerEndHolds(int ticksAfterTheBoss, int ticksLeft)
        {
            var group = Enter("a");
            Kill(Bosses(group).Single());
            _sim.Tick(ticksAfterTheBoss - 1);

            Kill(Hero("a"));

            Assert.That(RunOf(group).EndTick, Is.EqualTo(_sim.CurrentTick + ticksLeft));
        }

        /// <summary>Everything of the run goes in the recall's tick: also an enemy without a slot, loot and a shot in the air.</summary>
        [Test]
        public void Recall_EmptiesTheDen_AndNoOtherLocation()
        {
            var group = Enter("a");
            _sim.SpawnEnemy("rat", Den, new float2(3.5f, 8.5f));
            _sim.DropItem("coal", 1, Den, new float2(8.5f, 1.5f));
            _sim.DisableSystem<ProjectileFlightSystem>();
            var shot = _sim.EntityManager.CreateEntity(typeof(Projectile), typeof(LocationId));
            _sim.EntityManager.SetSharedComponent(shot, new LocationId { Index = DenIndex });
            var elsewhere = _sim.DropItem("coal", 1, "field", new float2(8.5f, 1.5f));

            _sim.Recall(group);

            AssertHomeAndEmpty(group);
            Assert.That(_sim.EntityManager.Exists(shot), Is.False);
            Assert.That(_sim.EntityManager.Exists(elsewhere), Is.True);
            Assert.That(EnemiesIn(0), Has.Length.EqualTo(1), "the field's rat");
            _sim.Tick(5);
            AssertHomeAndEmpty(group);
        }

        /// <summary>The run begins and ends in that tick, also where the den was frozen and stays so: the key is spent, the next entry finds a boss.</summary>
        [Test]
        public void SendAndRecallInOneTick_KeySpent_DenReadyForTheNext([Values(0, 1, 20)] int freezeDelayTicks)
        {
            _sim.Dispose();
            _sim = NewSim(freezeDelayTicks: freezeDelayTicks);
            var group = NewGroup("a");
            _sim.Give(_sim.Stash, Key, 2);

            _sim.Queue(new SendGroupRequest { Group = group, LocationId = new ContentId(Den) });
            _sim.Recall(group);

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            Assert.That(_sim.CountOf(_sim.Stash, Key), Is.EqualTo(1));
            AssertHomeAndEmpty(group);
            _sim.Tick(freezeDelayTicks + 2);
            AssertHomeAndEmpty(group);

            _sim.SendGroup(group, Den);

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            Assert.That(PlaceOf(group), Is.EqualTo(_sim.GetLocation(Den)));
            Assert.That(_sim.EntityManager.HealthOf(Bosses(group).Single()), Is.EqualTo(120));
            Assert.That(Count<Location>(), Is.EqualTo(LocationCount));
        }

        /// <summary>The player's recall in the tick of the run's own end, and in the one its request is handled in.</summary>
        [TestCase(-1, 0)]
        [TestCase(0, 1)]
        public void Recall_AtTheEndOfTheRun_HomeOnce(int ticksAfterTheEnd, int refusals)
        {
            var group = Enter("a");
            Kill(Hero("a"));
            _sim.Tick(WipeTicks + ticksAfterTheEnd);

            _sim.Recall(group);

            AssertHomeAndEmpty(group);
            Assert.That(_sim.RejectionReasons(), Has.Length.EqualTo(refusals), "one of two in a tick finds it home");
            _sim.Tick();
            Assert.That(_sim.RejectionReasons(), Is.Empty);
            Assert.That(Count<RecallGroupRequest>(), Is.Zero);
        }

        /// <summary>Nobody gets home before the hub is open, and nobody hears of it each tick.</summary>
        [Test]
        public void End_WithTheHubClosed_WaitsForIt()
        {
            var group = Enter("a");
            _sim.CloseLocation("hub");
            Kill(Hero("a"));
            _sim.Tick(WipeTicks);
            for (int i = 0; i < 5; i++)
            {
                _sim.Tick();
                Assert.That(_sim.RejectionReasons(), Is.Empty);
            }

            Assert.That(PlaceOf(group), Is.Not.EqualTo(Entity.Null));
            _sim.OpenLocation("hub");
            _sim.Tick(2);

            AssertHomeAndEmpty(group);
        }

        [Test]
        public void NextEntry_NewBossWhole_SameLocationEmptied()
        {
            var group = Enter("a");
            var den = PlaceOf(group);
            var boss = Bosses(group).Single();
            _sim.RequestDamage(boss, 50);
            _sim.DropItem("coal", 1, Den, new float2(8.5f, 1.5f));
            _sim.Tick();
            Assert.That(_sim.EntityManager.HealthOf(boss), Is.EqualTo(70), "precondition");
            _sim.Recall(group);
            _sim.Give(_sim.Stash, Key, 1);

            _sim.SendGroup(group, Den);

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            Assert.That(PlaceOf(group), Is.EqualTo(den), "used again in the next tick");
            Assert.That(Count<Location>(), Is.EqualTo(LocationCount));
            var next = Bosses(group).Single();
            Assert.That(next, Is.Not.EqualTo(boss));
            Assert.That(_sim.EntityManager.HealthOf(next), Is.EqualTo(120));
            Assert.That(Count<GroundItem>(), Is.Zero);
            Assert.That(RunOf(group).EndTick, Is.Zero);
        }

        /// <summary>Review Focus 2: the group hired first gets in.</summary>
        [Test]
        public void TwoGroupsInOneTick_OneKey_OneRefusedWithoutALoss()
        {
            var (first, second) = (NewGroup("a"), NewGroup("b"));
            _sim.Give(_sim.Stash, Key, 1);

            SendBoth(second, first);

            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { LocationRefusals.NoKey }));
            Assert.That((PlaceOf(first), PlaceOf(second)), Is.EqualTo((_sim.GetLocation(Den), Entity.Null)));
            Assert.That(_sim.CountOf(_sim.Stash, Key), Is.Zero);
            Assert.That(Count<Location>(), Is.EqualTo(LocationCount));
            Assert.That(Bosses(first), Has.Length.EqualTo(1));
        }

        /// <summary>Review Focus 2: each has a den, a boss, loot and an end of its own, with the same walls.</summary>
        [Test]
        public void TwoGroups_EachHasItsOwnDen([Values] bool isOneTick)
        {
            var (first, second) = (NewGroup("a"), NewGroup("b"));
            _sim.Give(_sim.Stash, Key, 2);
            if (isOneTick)
            {
                SendBoth(second, first);
            }
            else
            {
                _sim.SendGroup(first, Den);
                _sim.SendGroup(second, Den);
            }

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            Assert.That((IndexOf(first), IndexOf(second)), Is.EqualTo((DenIndex, LocationCount)));
            Assert.That((Bosses(first).Length, Bosses(second).Length), Is.EqualTo((1, 1)));
            Assert.That(OriginOf(second), Is.EqualTo(new float2(LocationCount * 1000f, 0f)));
            Assert.That(math.distance(_sim.EntityManager.GetComponentData<Unity.Transforms.LocalTransform>(Hero("b")).Position.xy, OriginOf(second) + Entry), Is.LessThan(0.5f));
            _sim.Tick(2);
            foreach (var group in new[] { first, second })
            {
                Assert.That(IsWall(group, new float2(6f, 2.5f)), Is.True);
                Assert.That(IsWall(group, new float2(-0.5f, 5f)), Is.True);
                Assert.That(IsWall(group, new float2(5f, 5f)), Is.False);
            }

            Kill(Bosses(second).Single());

            Assert.That((RunOf(first).EndTick, RunOf(second).EndTick), Is.EqualTo((0u, _sim.CurrentTick + LootTicks)));
            Assert.That(ItemsIn(DenIndex), Is.Zero);
            Assert.That(ItemsIn(LocationCount), Is.Positive);
            _sim.Recall(first);
            Assert.That((EnemiesIn(DenIndex).Length, ItemsIn(LocationCount) > 0), Is.EqualTo((0, true)), "the other's loot lies on");
        }

        /// <summary>A second den is made only for a second group at once, and stays for the next time.</summary>
        [Test]
        public void SecondDen_UsedAgain_NoThirdMade()
        {
            var (first, second) = (NewGroup("a"), NewGroup("b"));
            _sim.Give(_sim.Stash, Key, 4);
            for (int round = 0; round < 2; round++)
            {
                SendBoth(first, second);
                Assert.That((IndexOf(first), IndexOf(second)), Is.EqualTo((DenIndex, LocationCount)), $"round {round}");
                Assert.That((Bosses(first).Length, Bosses(second).Length), Is.EqualTo((1, 1)), $"round {round}");
                _sim.Recall(first);
                _sim.Recall(second);
            }

            Assert.That(Count<Location>(), Is.EqualTo(LocationCount + 1));
        }

        /// <summary>A den is emptied at the end of the tick its group leaves in, so who comes in that very tick gets another.</summary>
        [Test]
        public void SendInTheTickOfARecall_NeverMeetsTheOldBoss()
        {
            var first = Enter("a");
            var second = NewGroup("b");
            _sim.Give(_sim.Stash, Key, 1);
            var old = Bosses(first).Single();

            _sim.Queue(new RecallGroupRequest { Group = first });
            _sim.SendGroup(second, Den);

            AssertHome(first);
            Assert.That(_sim.EntityManager.Exists(old), Is.False);
            Assert.That(IndexOf(second), Is.EqualTo(LocationCount));
            Assert.That(Bosses(second), Has.Length.EqualTo(1));
        }

        [Test]
        public void Rejoin_Refused([Values] bool isWipedOut)
        {
            var group = Enter("a", "b");
            Kill(Hero("a"));
            if (isWipedOut)
            {
                Kill(Hero("b"));
            }

            _sim.Rejoin(group);

            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { "Nobody can rejoin in a boss's den." }));
            Assert.That(IsFallen("a"), Is.True);
            _sim.AssertNoBodyLeaks();
        }

        [Test]
        public void JoiningTheGroup_Refused([Values] bool isInAGroup)
        {
            var group = Enter("a");
            var joining = _sim.Hire("b", "warrior");
            var from = isInAGroup ? _sim.CreateGroup(joining) : Entity.Null;

            _sim.MoveMember(joining, group);

            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { LocationRefusals.NoJoinInDen }));
            Assert.That(_sim.EntityManager.GetComponentData<GroupMember>(joining).Group, Is.EqualTo(from));
            Assert.That(_sim.EntityManager.GetBuffer<GroupMemberEntry>(group).Length, Is.EqualTo(1));
        }

        /// <summary>A resurrection raises the dead there, and a run goes on while it is on its way, also when its caster died as it landed.</summary>
        [Test]
        public void Resurrection_Works_RunGoesOn([Values] bool hasCasterDied)
        {
            var group = Enter("a", "b");
            var (raiser, dead) = (Hero("a"), Hero("b"));
            _sim.SetKnownLevel(raiser, ReviveContent.Resurrection, 1);
            _sim.Equip(raiser, ReviveContent.Staff, 0);
            Kill(dead);
            _sim.OrderSkill(raiser, ReviveContent.Resurrection, dead);
            _sim.Tick(Impact);
            if (hasCasterDied)
            {
                _sim.RequestDamage(raiser, 100_000);
            }

            _sim.Tick();
            Assert.That((Count<ReviveRequest>(), IsFallen("a"), IsFallen("b")), Is.EqualTo((1, hasCasterDied, true)), "precondition: it landed");
            for (int i = 0; i <= RiseTicks; i++)
            {
                Assert.That(RunOf(group).EndTick, Is.Zero, $"{i} ticks later");
                _sim.Tick();
            }

            Assert.That(IsFallen("b"), Is.False);
            Assert.That(RunOf(group).EndTick, Is.Zero);
        }

        [Test]
        public void DenWithoutAGroup_Freezes_AndThawsForTheNextWithItsBoss()
        {
            const int delay = 20;
            _sim.Dispose();
            _sim = NewSim(freezeDelayTicks: delay);
            var (first, second) = (NewGroup("a"), NewGroup("b"));
            _sim.Give(_sim.Stash, Key, 4);
            SendBoth(first, second);
            var dens = new[] { PlaceOf(first), PlaceOf(second) };
            Assert.That(dens.Select(IsFrozen), Has.All.False);
            Assert.That((Bosses(first).Length, Bosses(second).Length), Is.EqualTo((1, 1)), "a new den too");

            _sim.Queue(new RecallGroupRequest { Group = first });
            _sim.Recall(second);
            _sim.Tick(delay);

            Assert.That(dens.Select(IsFrozen), Has.All.True);
            SendBoth(first, second);
            Assert.That(dens.Select(IsFrozen), Has.All.False);
            Assert.That((Bosses(first).Length, Bosses(second).Length), Is.EqualTo((1, 1)));
        }

        /// <summary>An objective in a den counts in whichever of its instances the group is.</summary>
        [Test]
        public void QuestInADen_CountsInTheSecondToo()
        {
            var content = Content();
            content.Quests.Add(new QuestDefinition
            {
                Key = "den_quest",
                Objectives = new List<QuestObjectiveDefinition>
                {
                    new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Visit, Location = Den, Count = 2 },
                    new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Kill, Enemy = "rat_king", Location = Den, Count = 1 },
                },
            });
            _sim.Dispose();
            _sim = NewSim(content);
            _sim.TakeQuest("den_quest");
            Enter("a");
            var second = Enter("b", "c");
            Assert.That(IndexOf(second), Is.EqualTo(LocationCount), "precondition");

            Kill(Bosses(second).Single(), by: Hero("b"));

            Assert.That(_sim.ActiveQuests.Single().Progress.xy, Is.EqualTo(new int2(2, 1)));
        }

        /// <summary>Two groups fight their bosses by themselves, go home and come again: the same seed plays out the same.</summary>
        [Test]
        public void SameSeed_SameState()
        {
            Assert.That(Play(), Is.EqualTo(Play()));
        }

        private List<ulong> Play()
        {
            _sim.Dispose();
            _sim = NewSim(decisions: true, freezeDelayTicks: 20);
            var (first, second) = (NewGroup("a", "b"), NewGroup("c"));
            _sim.Give(_sim.Stash, Key, 4);
            const int longest = 5000;
            var hashes = new List<ulong>();
            for (int round = 0; round < 2; round++)
            {
                SendBoth(first, second);
                for (int i = 0; i < longest && (PlaceOf(first) != Entity.Null || PlaceOf(second) != Entity.Null); i++)
                {
                    _sim.Tick();
                    hashes.Add(new SimStateHasher().Hash(_sim));
                }

                AssertHome(first);
                AssertHome(second);
            }

            Assert.That(_sim.CountOf(_sim.Stash, Key), Is.Zero, "precondition: each was in twice");
            return hashes;
        }

        private ContentDefinitions Content()
        {
            return new ReviveContent().Add(new TestContent().CreateWithDen());
        }

        private SimTestWorld NewSim(ContentDefinitions? content = null, bool decisions = false, int freezeDelayTicks = 0)
        {
            return new SimTestWorld(content ?? Content(), decisions: decisions, ticks: 1, freezeDelayTicks: freezeDelayTicks);
        }

        private Entity NewGroup(params string[] names)
        {
            return _sim.CreateGroup(names.Select(name => _sim.Hire(name, "warrior")).ToArray());
        }

        /// <summary>A new group, sent in with a key of its own.</summary>
        private Entity Enter(params string[] names)
        {
            var group = NewGroup(names);
            _sim.Give(_sim.Stash, Key, 1);
            _sim.SendGroup(group, Den);
            Assert.That(_sim.RejectionReasons(), Is.Empty, "precondition: in the den");
            return group;
        }

        private void SendBoth(Entity one, Entity other)
        {
            _sim.Queue(new SendGroupRequest { Group = one, LocationId = new ContentId(Den) });
            _sim.SendGroup(other, Den);
        }

        private void Kill(Entity unit, Entity by = default)
        {
            _sim.RequestDamage(unit, 100_000, source: by);
            _sim.Tick();
        }

        private Entity Hero(string name)
        {
            return _sim.FindCharacter(name);
        }

        private bool IsFallen(string name)
        {
            return _sim.EntityManager.IsComponentEnabled<Fallen>(Hero(name));
        }

        private Entity PlaceOf(Entity group)
        {
            return _sim.EntityManager.GetComponentData<Group>(group).Location;
        }

        private int IndexOf(Entity group)
        {
            return _sim.EntityManager.GetComponentData<Location>(PlaceOf(group)).Index;
        }

        private float2 OriginOf(Entity group)
        {
            return _sim.EntityManager.GetComponentData<Location>(PlaceOf(group)).Origin;
        }

        private BossRun RunOf(Entity group)
        {
            return _sim.EntityManager.GetComponentData<BossRun>(PlaceOf(group));
        }

        private bool IsOn(Entity den)
        {
            return _sim.EntityManager.IsComponentEnabled<BossRun>(den);
        }

        private bool IsFrozen(Entity den)
        {
            return _sim.EntityManager.IsComponentEnabled<Frozen>(den);
        }

        private bool IsWall(Entity group, float2 place)
        {
            var world = _sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            return world.CheckSphere(new float3(OriginOf(group) + place, 0f), 0.1f, default(CollisionLayers).ForQuery(CollisionLayers.Wall));
        }

        private int CountFor(Entity group)
        {
            return new BossKeys(_sim.EntityManager, _sim.Stash).CountFor(group, new ContentId(Key));
        }

        private int Count<T>()
        {
            return _sim.CountEntitiesWith<T>();
        }

        private Entity[] Bosses(Entity group)
        {
            return EnemiesIn(IndexOf(group));
        }

        private Entity[] EnemiesIn(int locationIndex)
        {
            return In<EnemyUnit>(locationIndex);
        }

        private int ItemsIn(int locationIndex)
        {
            return In<GroundItem>(locationIndex).Length;
        }

        private Entity[] In<T>(int locationIndex)
        {
            using var query = _sim.EntityManager.CreateEntityQuery(typeof(T), typeof(LocationId));
            query.SetSharedComponentFilter(new LocationId { Index = locationIndex });
            using var found = query.ToEntityArray(Allocator.Temp);
            return found.ToArray();
        }

        /// <summary>In the hub with everybody alive.</summary>
        private void AssertHome(Entity group)
        {
            Assert.That(PlaceOf(group), Is.EqualTo(Entity.Null), "the group is home");
            foreach (var member in _sim.EntityManager.GetBuffer<GroupMemberEntry>(group).AsNativeArray().ToArray())
            {
                Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(member.Character), Is.False, "everybody lives");
            }
        }

        /// <summary>The group is home, and nothing of its run is left in the den.</summary>
        private void AssertHomeAndEmpty(Entity group)
        {
            AssertHome(group);
            Assert.That((EnemiesIn(DenIndex).Length, ItemsIn(DenIndex), IsOn(_sim.GetLocation(Den))), Is.EqualTo((0, 0, false)), "the den is empty");
            _sim.AssertNoBodyLeaks();
        }
    }
}
