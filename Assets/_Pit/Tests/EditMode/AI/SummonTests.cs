using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Discovery;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Progression;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// A boss that calls enemies as its health falls (SkillAsset.Summon): when it howls, who comes, where and how angry, and that a run
    /// leaves nothing of them. The leader stands in the den, out of sight of the entry, where the group stays; characters decide
    /// nothing unless a test says so.
    /// </summary>
    public sealed class SummonTests
    {
        private const string Den = TestContent.Den;
        private const int WipeTicks = 30;
        private const int Howl = PackContent.HowlTicks;
        private const int Call = PackContent.WolvesACall;
        /// <summary>Long enough for a howl, its wolves and whatever a mistake would start besides.</summary>
        private const int LongEnough = 3 * PackContent.HowlTicks;

        private SimTestWorld _sim = null!;

        [TearDown]
        public void DisposeWorld()
        {
            _sim?.Dispose();
            _sim = null!;
        }

        [Test]
        public void EachTrigger_OneHowl_HealingGivesNoMore()
        {
            var leader = EnterDen();
            SetHealthPercent(leader, PackContent.FirstTrigger + 1);
            _sim.Tick(LongEnough);
            Assert.That((IsHowling(leader), Wolves().Length), Is.EqualTo((false, 0)), "above the trigger");

            SetHealthPercent(leader, PackContent.FirstTrigger);
            _sim.Tick();
            Assert.That(IsHowling(leader), Is.True, "at the trigger, at once");
            _sim.Tick(Howl - 1);
            Assert.That((UsedBy(leader), Wolves().Length), Is.EqualTo((0, 0)), "before it lands");
            _sim.Tick();
            Assert.That(UsedBy(leader), Is.EqualTo(1), "it lands");
            _sim.Tick();
            Assert.That((Wolves().Length, Requests()), Is.EqualTo((Call, 0)));

            SetHealthPercent(leader, 100);
            _sim.Tick(2);
            SetHealthPercent(leader, PackContent.SecondTrigger + 1);
            _sim.Tick(LongEnough);
            Assert.That((UsedBy(leader), Wolves().Length), Is.EqualTo((1, Call)), "the first trigger is used");

            SetHealthPercent(leader, PackContent.SecondTrigger);
            _sim.Tick(LongEnough);
            Assert.That((UsedBy(leader), Wolves().Length), Is.EqualTo((2, 2 * Call)));

            SetHealthPercent(leader, 1);
            _sim.Tick(LongEnough);
            Assert.That((UsedBy(leader), Wolves().Length), Is.EqualTo((2, 2 * Call)), "no trigger is left");
        }

        [Test]
        public void OneBlowPastBoth_TwoHowls_OneAfterTheOther()
        {
            var leader = EnterDen();

            SetHealthPercent(leader, PackContent.SecondTrigger - 1);
            _sim.Tick(Howl + 2);

            Assert.That((UsedBy(leader), Wolves().Length, IsHowling(leader)), Is.EqualTo((1, Call, true)));
            _sim.Tick(LongEnough);
            Assert.That((UsedBy(leader), Wolves().Length, IsHowling(leader)), Is.EqualTo((2, 2 * Call, false)));
        }

        /// <summary>By the blow that passes the triggers, in the middle of the howl, in the tick it lands in and in the one after.</summary>
        [TestCase(0, 0)]
        [TestCase(Howl / 2, 0)]
        [TestCase(Howl, 0)]
        [TestCase(Howl + 1, Call)]
        public void DeadLeader_CallsNobody(int ticksAfterTheStart, int wolves)
        {
            var leader = EnterDen();
            if (ticksAfterTheStart > 0)
            {
                SetHealthPercent(leader, PackContent.SecondTrigger);
                _sim.Tick(ticksAfterTheStart);
            }

            Kill(leader);
            _sim.Tick(LongEnough);

            Assert.That((Wolves().Length, Requests()), Is.EqualTo((wolves, 0)));
        }

        /// <summary>A stun breaks it off, and it is made anew.</summary>
        [Test]
        public void StunnedWhileHowling_HowlsAgain()
        {
            var leader = EnterDen(new StunContent().Add(Content()));
            SetHealthPercent(leader, PackContent.FirstTrigger);
            _sim.Tick(Howl - 1);

            _sim.Queue(new ApplyEffectRequest { Target = leader, EffectId = new ContentId(StunContent.Stunned), ChancePermille = 1000, Level = 1, PowerPercent = 100 });
            _sim.Tick(StunContent.StunnedTicks);

            Assert.That((IsHowling(leader), UsedBy(leader), Wolves().Length), Is.EqualTo((false, 0, 0)));
            _sim.Tick(LongEnough);
            Assert.That((UsedBy(leader), Wolves().Length), Is.EqualTo((1, Call)));
        }

        /// <summary>A leap it is on is finished with its blow first; the howl comes before the next bite.</summary>
        [Test]
        public void OnItsLeap_HowlsAfterTheBlow()
        {
            var content = new PackContent().AddLeap(Content());
            content.Enemies.Find(enemy => enemy.Key == PackContent.Leader).Skills.Insert(0, PackContent.Leap);
            var leader = EnterDen(content);
            var hero = _sim.FindCharacter("a");
            _sim.Teleport(hero, new float2(2.5f, 8.5f));
            for (int tick = 0; tick < 3 && !_sim.EntityManager.IsComponentEnabled<Charge>(leader); tick++)
            {
                _sim.Tick();
            }

            Assert.That(_sim.EntityManager.IsComponentEnabled<Charge>(leader), Is.True, "precondition: it leaps");
            SetHealthPercent(leader, PackContent.FirstTrigger);

            var used = _sim.SkillsSwung(leader, LongEnough);

            Assert.That(used.Take(2), Is.EqualTo(new[] { new ContentId(PackContent.Leap), new ContentId(PackContent.Howl) }));
            Assert.That(Wolves(), Has.Length.EqualTo(Call));
        }

        /// <summary>The hero stands on a cell they could take.</summary>
        [TestCase(PackContent.MinDistance, PackContent.MaxDistance, 1, 6)]
        [TestCase(2f, 2.5f, 6, 8)]
        public void Called_AppearAroundIt_EachOnItsOwnFreeCell(float minDistance, float maxDistance, int heroX, int heroY)
        {
            var content = Content();
            var howl = content.Skills.Find(skill => skill.Key == PackContent.Howl);
            (howl.SummonMinDistance, howl.SummonMaxDistance) = (minDistance, maxDistance);
            var leader = EnterDen(content);
            var hero = _sim.FindCharacter("a");
            _sim.Teleport(hero, new float2(heroX, heroY) + 0.5f);
            var middle = _sim.LocalPosition(leader);
            _sim.DisableSystem<EnemyDecisionSystem>();
            _sim.OrderSkill(leader, PackContent.Howl, leader);

            _sim.Tick(Howl + 2);

            var cells = Wolves().Select(CellOf).ToArray();
            Assert.That(cells, Has.Length.EqualTo(Call));
            Assert.That(cells.Distinct().Count(), Is.EqualTo(Call));
            Assert.That(cells, Has.No.Member(new int2(heroX, heroY)), "the hero's");
            Assert.That(cells.Select(cell => math.distance(cell + new float2(0.5f), middle)), Has.All.InRange(minDistance, maxDistance));
            foreach (var wolf in Wolves())
            {
                Assert.That(_sim.EntityManager.GetComponentData<EnemyUnit>(wolf).SpawnSlotIndex, Is.EqualTo(-1), "no slot brings it back");
                Assert.That(math.distance(_sim.LocalPosition(wolf), CellOf(wolf) + new float2(0.5f)), Is.LessThan(0.01f), "where it appeared is its home");
            }
        }

        /// <summary>
        /// A corridor with the leader at its left end: of the cells 6 to 10 away one has a hero on it and one a body, so the fourth
        /// wolf takes the nearest free cell. Behind the wall there is room, but no way.
        /// </summary>
        [Test]
        public void TooFewCellsInReach_TheNearestFreeOnesToo()
        {
            EnterCorridor(14, 8, 9);
            _sim.RequestDamage(_sim.FindCharacter("b"), 1_000_000);
            _sim.Tick(2);
            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(_sim.FindCharacter("b")), Is.True, "precondition: a body lies there");

            CallNow();

            Assert.That(Wolves().Select(CellOf).OrderBy(cell => cell.x), Is.EqualTo(new[] { new int2(1, 0), new int2(6, 0), new int2(7, 0), new int2(10, 0) }));
        }

        /// <summary>Whoever finds no cell doesn't come.</summary>
        [Test]
        public void NoRoom_FewerCome()
        {
            EnterCorridor(4, 2, 3);

            CallNow();

            Assert.That(Wolves().Select(CellOf), Is.EqualTo(new[] { new int2(1, 0) }));
            Assert.That(Requests(), Is.Zero);
        }

        [Test]
        public void TwoCallersInOneTick_EachItsOwn()
        {
            EnterDen(TwoLeaders());
            foreach (var leader in Leaders())
            {
                SetHealthPercent(leader, PackContent.FirstTrigger);
            }

            _sim.Tick(Howl + 2);

            Assert.That(Wolves().Select(CellOf).Distinct().Count(), Is.EqualTo(2 * Call));
        }

        /// <summary>Two groups' runs of the same den: nobody of one is called into the other.</summary>
        [Test]
        public void TwoRunsInOneTick_EachItsOwnWolves()
        {
            EnterDen();
            Send("b");
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SummonState>(), ComponentType.ReadOnly<LocationId>());
            var leaders = query.ToEntityArray(Allocator.Temp).ToArray();
            Assert.That(leaders.Select(PlaceOf).Distinct().Count(), Is.EqualTo(2), "precondition: a den each");
            foreach (var leader in leaders)
            {
                SetHealthPercent(leader, PackContent.FirstTrigger);
            }

            _sim.Tick(Howl + 2);

            Assert.That(leaders.Select(leader => InLocation(PlaceOf(leader), PackContent.Wolf).Length), Is.EqualTo(new[] { Call, Call }));
        }

        /// <summary>
        /// They go for the leader's target from the first tick, though passive and out of sight. It isn't an attack on them: the calm one
        /// of their clan beside them isn't called.
        /// </summary>
        [Test]
        public void Called_GoForItsTarget_AndCallNobody()
        {
            var content = Content();
            content.Enemies.Find(enemy => enemy.Key == PackContent.Wolf).AggroRange = 0f;
            var leader = EnterDen(content);
            var hero = _sim.FindCharacter("a");
            _sim.MakeImmovable(hero);
            _sim.Teleport(hero, new float2(8.5f, 7.5f));
            var calm = _sim.SpawnEnemy(PackContent.Wolf, Den, new float2(10.5f, 10.5f));
            SetHealthPercent(leader, PackContent.FirstTrigger);
            _sim.Tick(Howl + 1);
            uint landed = _sim.CurrentTick;
            Assert.That(TargetOf(leader), Is.EqualTo(hero), "precondition");

            _sim.Tick();

            var called = Wolves().Where(wolf => wolf != calm).ToArray();
            Assert.That(called, Has.Length.EqualTo(Call));
            foreach (var wolf in called)
            {
                var attacker = _sim.EntityManager.GetComponentData<LastAttacker>(wolf);
                Assert.That((attacker.Unit, attacker.Tick, TargetOf(wolf)), Is.EqualTo((hero, landed, hero)));
            }

            var biters = new HashSet<Entity>();
            for (int tick = 0; tick < 60; tick++)
            {
                _sim.Tick();
                biters.UnionWith(Hits().Where(hit => hit.Target == hero).Select(hit => hit.Source));
            }

            Assert.That(called, Is.SubsetOf(biters), "all of them bite");
            Assert.That((TargetOf(calm), _sim.EntityManager.GetComponentData<LastAttacker>(calm).Unit), Is.EqualTo((Entity.Null, Entity.Null)));
        }

        /// <summary>Whom the leader fought falls in the tick the howl lands in, or there was nobody: they come calm.</summary>
        [Test]
        public void LeaderWithoutALivingTarget_TheyComeCalm([Values] bool hadTarget)
        {
            var leader = EnterDen();
            var hero = _sim.FindCharacter("a");
            if (hadTarget)
            {
                _sim.Teleport(hero, new float2(8.5f, 7.5f));
            }

            SetHealthPercent(leader, PackContent.FirstTrigger);
            _sim.Tick(Howl);
            Assert.That(TargetOf(leader), Is.EqualTo(hadTarget ? hero : Entity.Null), "precondition");
            if (hadTarget)
            {
                _sim.RequestDamage(hero, 1_000_000);
            }

            _sim.Tick(2);

            Assert.That(Wolves(), Has.Length.EqualTo(Call));
            Assert.That(Wolves().Select(wolf => _sim.EntityManager.GetComponentData<LastAttacker>(wolf).Unit), Has.All.EqualTo(Entity.Null));
            Assert.That(Wolves().Select(TargetOf), Has.All.EqualTo(Entity.Null));
        }

        /// <summary>Experience, loot, the quest's count and the wiki's: a called one is an enemy as any other, and it never comes again.</summary>
        [Test]
        public void KilledWolf_PaysAsAnyOther_AndStaysDead()
        {
            var content = Content();
            content.Quests.Add(new QuestDefinition
            {
                Key = "wolf_hunt",
                Objectives = new List<QuestObjectiveDefinition> { new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Kill, Enemy = PackContent.Wolf, Count = 9 } },
            });
            var leader = EnterDen(content);
            _sim.TakeQuest("wolf_hunt");
            var hero = _sim.FindCharacter("a");
            SetHealthPercent(leader, PackContent.FirstTrigger);
            _sim.Tick(Howl + 2);
            var before = _sim.EntityManager.GetComponentData<Character>(hero);

            Kill(Wolves()[0], hero);

            var after = _sim.EntityManager.GetComponentData<Character>(hero);
            Assert.That((after.Level, after.Xp), Is.Not.EqualTo((before.Level, before.Xp)));
            Assert.That(_sim.ActiveQuests.Single().Progress.x, Is.EqualTo(1));
            using var items = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<GroundItem>());
            Assert.That(items.CalculateEntityCount(), Is.EqualTo(1));
            using var met = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<MetEnemy>());
            Assert.That(met.GetSingletonBuffer<MetEnemy>(true).AsNativeArray().Single(enemy => enemy.EnemyId == new ContentId(PackContent.Wolf)).Kills, Is.EqualTo(1));
            _sim.Tick(LongEnough);
            Assert.That(Wolves(), Has.Length.EqualTo(Call - 1));
        }

        /// <summary>Review Focus 3: wolves that still live hold no run open, and the wipe's end leaves none of them.</summary>
        [Test]
        public void LeaderAndLastHero_DieInOneTick_WolvesLeftAlive_DenEmptyAfterTheWipe()
        {
            var leader = EnterDen();
            var group = GroupOfA();
            SetHealthPercent(leader, PackContent.FirstTrigger);
            _sim.Tick(Howl + 2);
            _sim.RequestDamage(_sim.FindCharacter("a"), 1_000_000);

            Kill(leader);

            Assert.That(_sim.EntityManager.GetComponentData<BossRun>(_sim.GetLocation(Den)).EndTick, Is.EqualTo(_sim.CurrentTick + WipeTicks));
            _sim.Tick(WipeTicks);
            Assert.That(Wolves(), Has.Length.EqualTo(Call));
            _sim.Tick();
            Assert.That(EnemyCount(), Is.Zero);
            AssertNextRunIsNew(group);
            Assert.That(_sim.RejectionReasons(), Is.Empty);
        }

        /// <summary>
        /// Review Focus 3: the group is called home in the middle of the howl, as it lands, while the call waits and right after the wolves
        /// came, and goes in again in the very next tick.
        /// </summary>
        [Test]
        public void RecalledWhileItHowls_NextDenIsNew([Values(Howl / 2, Howl, Howl + 1, Howl + 2)] int ticksAfterTheStart, [Values(0, 1)] int freezeDelayTicks)
        {
            var leader = EnterDen(freezeDelayTicks: freezeDelayTicks);
            var group = GroupOfA();
            SetHealthPercent(leader, PackContent.SecondTrigger);
            _sim.Tick(ticksAfterTheStart);

            _sim.Recall(group);

            Assert.That(EnemyCount(), Is.Zero);
            AssertNextRunIsNew(group);
        }

        /// <summary>Two leaders howl in the same ticks while everybody decides for himself: the same seed plays out the same.</summary>
        [Test]
        public void SameSeed_SameState()
        {
            var first = Play(seed: 7);

            Assert.That(Play(seed: 7), Is.EqualTo(first));
            Assert.That(Play(seed: 8), Is.Not.EqualTo(first), "the seed matters: where they appear");
        }

        private List<ulong> Play(uint seed)
        {
            using var sim = new SimTestWorld(TwoLeaders(), seed);
            var group = sim.CreateGroup(sim.Hire("a", "warrior"), sim.Hire("b", "warrior"));
            sim.Give(sim.Stash, TestContent.DenKey, 1);
            sim.SendGroup(group, Den);

            using var leaders = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SummonState>());
            foreach (var leader in leaders.ToEntityArray(Allocator.Temp).ToArray())
            {
                sim.EntityManager.SetHealth(leader, PackContent.LeaderHp * PackContent.SecondTrigger / 100);
            }

            var hashes = new List<ulong>();
            for (int i = 0; i < 150; i++)
            {
                sim.Tick();
                hashes.Add(new SimStateHasher().Hash(sim));
            }

            Assert.That(leaders.ToComponentDataArray<SummonState>(Allocator.Temp).ToArray().Select(state => state.Used), Is.EqualTo(new[] { 2, 2 }), "precondition: both howled twice");
            return hashes;
        }

        private ContentDefinitions Content()
        {
            return new PackContent().AddWithDen(new TestContent().Create());
        }

        private ContentDefinitions TwoLeaders()
        {
            var content = Content();
            new PackContent().DenOf(content).SpawnZones[0] = new SpawnZoneDefinition { Enemy = PackContent.Leader, Count = 2, Cells = new List<int2> { new int2(8, 8), new int2(8, 10) } };
            return content;
        }

        /// <summary>A new world with a group of "a" in the den; its leader.</summary>
        private Entity EnterDen(ContentDefinitions? content = null, int freezeDelayTicks = 0)
        {
            _sim = new SimTestWorld(content ?? Content(), freezeDelayTicks: freezeDelayTicks);
            _sim.DisableSystem<CharacterDecisionSystem>();
            Send("a");
            return Leaders()[0];
        }

        /// <summary>A den of one row this long with the leader at its left end and "a" and "b" on these cells; behind a wall a row nobody gets to.</summary>
        private void EnterCorridor(int length, int cellOfA, int cellOfB)
        {
            var content = Content();
            var den = new PackContent().DenOf(content);
            den.Size = new int2(length, 3);
            den.BlockedCells = Enumerable.Range(0, length).Select(x => new int2(x, 1)).ToList();
            den.EntryPosition = new float2(length - 0.5f, 0.5f);
            den.SpawnZones[0].Cells = new List<int2> { int2.zero };
            _sim = new SimTestWorld(content, decisions: false);
            Send("a", "b");
            _sim.Teleport(_sim.FindCharacter("a"), new float2(cellOfA + 0.5f, 0.5f));
            _sim.Teleport(_sim.FindCharacter("b"), new float2(cellOfB + 0.5f, 0.5f));
            _sim.Tick();
        }

        private void Send(params string[] names)
        {
            var group = _sim.CreateGroup(names.Select(name => _sim.Hire(name, "warrior")).ToArray());
            _sim.Give(_sim.Stash, TestContent.DenKey, 2);
            _sim.SendGroup(group, Den);
            Assert.That(_sim.RejectionReasons(), Is.Empty, "precondition: in the den");
        }

        /// <summary>The leader howls by order, which nobody decides here, and its wolves come.</summary>
        private void CallNow()
        {
            var leader = Leaders()[0];
            _sim.OrderSkill(leader, PackContent.Howl, leader);
            _sim.Tick(Howl + 2);
        }

        /// <summary>Goes in again at once: there is one leader, whole, that has called nobody, and nobody comes.</summary>
        private void AssertNextRunIsNew(Entity group)
        {
            _sim.SendGroup(group, Den);

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            for (int tick = 0; tick < LongEnough; tick++)
            {
                Assert.That((EnemyCount(), Leaders().Length, Requests()), Is.EqualTo((1, 1, 0)), $"tick {tick}");
                _sim.Tick();
            }

            Assert.That((UsedBy(Leaders()[0]), _sim.EntityManager.HealthOf(Leaders()[0])), Is.EqualTo((0, PackContent.LeaderHp)));
        }

        private void SetHealthPercent(Entity leader, int percent)
        {
            _sim.EntityManager.SetHealth(leader, PackContent.LeaderHp * percent / 100);
        }

        private void Kill(Entity unit, Entity by = default)
        {
            _sim.RequestDamage(unit, 1_000_000, source: by);
            _sim.Tick();
        }

        private bool IsHowling(Entity leader)
        {
            return _sim.EntityManager.IsComponentEnabled<Swing>(leader) && _sim.EntityManager.GetComponentData<Swing>(leader).SkillId == new ContentId(PackContent.Howl);
        }

        private int UsedBy(Entity leader)
        {
            return _sim.EntityManager.GetComponentData<SummonState>(leader).Used;
        }

        private Entity TargetOf(Entity enemy)
        {
            return _sim.EntityManager.GetComponentData<EnemyTarget>(enemy).Value;
        }

        private Entity GroupOfA()
        {
            return _sim.EntityManager.GetComponentData<GroupMember>(_sim.FindCharacter("a")).Group;
        }

        /// <summary>The cell of its home.</summary>
        private int2 CellOf(Entity enemy)
        {
            var origin = _sim.EntityManager.GetComponentData<Location>(_sim.GetLocation(Den)).Origin;
            return (int2)math.floor(_sim.EntityManager.GetComponentData<HomePosition>(enemy).Value - origin);
        }

        private int Requests()
        {
            return _sim.CountEntitiesWith<SummonRequest>();
        }

        private Entity[] Leaders()
        {
            return InDen(PackContent.Leader);
        }

        private Entity[] Wolves()
        {
            return InDen(PackContent.Wolf);
        }

        private int EnemyCount()
        {
            return InDen(PackContent.Leader).Length + InDen(PackContent.Wolf).Length;
        }

        private Entity[] InDen(string key)
        {
            return InLocation(_sim.EntityManager.GetComponentData<Location>(_sim.GetLocation(Den)).Index, key);
        }

        private Entity[] InLocation(int index, string key)
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<LocationId>());
            using var enemies = query.ToEntityArray(Allocator.Temp);
            return enemies.ToArray()
                .Where(enemy => PlaceOf(enemy) == index && _sim.EntityManager.GetComponentData<EnemyUnit>(enemy).DefinitionId == new ContentId(key))
                .ToArray();
        }

        private int PlaceOf(Entity unit)
        {
            return _sim.EntityManager.GetSharedComponent<LocationId>(unit).Index;
        }

        private HitEvent[] Hits()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<HitEvent>());
            using var hits = query.ToComponentDataArray<HitEvent>(Allocator.Temp);
            return hits.ToArray();
        }
    }
}
