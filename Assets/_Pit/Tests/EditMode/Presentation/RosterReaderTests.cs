using System.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.Presentation
{
    public sealed class RosterReaderTests
    {
        private SimTestWorld _sim = null!;
        private ContentCatalog _catalog = null!;
        private PresentationConfig _config = null!;
        private TickClock _clock = null!;
        private LoadStatus _load = null!;
        private RosterReader _reader = null!;
        private float _now;

        [SetUp]
        public void CreateWorld()
        {
            _now = 0f;
            // Nobody decides, so an enemy's target stays what a test sets.
            _sim = new SimTestWorld(decisions: false);
            _catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            Add<LocationAsset>("arena").DisplayName = "Old arena";
            Add<ClassAsset>("warrior").DisplayName = "Fighter";
            _config = ScriptableObject.CreateInstance<PresentationConfig>();
            // 20 ticks.
            _config.InCombatSeconds = 2f;
            // 30 ticks.
            _config.AttackedSeconds = 3f;
            _clock = new TickClock(_sim.World);
            _load = new LoadStatus();
            _reader = new CharacterReads(_sim.World).CreateRoster(new ContentAssetIndex(_catalog), _clock, _config, _load);
        }

        [TearDown]
        public void DisposeWorld()
        {
            foreach (var asset in _catalog.Assets)
            {
                Object.DestroyImmediate(asset);
            }

            Object.DestroyImmediate(_catalog);
            Object.DestroyImmediate(_config);
            _sim.Dispose();
        }

        /// <summary>The one group's leader; Entity.Null when nobody leads.</summary>
        private Entity Leader()
        {
            return Snapshot.Members.Where(member => member.IsLeader).Select(member => member.Character).SingleOrDefault();
        }

        /// <summary>The time left of the character's first effect.</summary>
        private void Count(Entity character, int ticks)
        {
            var effects = _sim.EntityManager.GetBuffer<ActiveEffect>(character);
            var effect = effects[0];
            effect.RemainingTicks = ticks;
            effects[0] = effect;
        }

        /// <summary>100 frames, a tick and a tick less of the effect each.</summary>
        private void Frames(Entity character, Entity clock)
        {
            uint tick = _clock.Tick;
            for (int ticks = 100; ticks > 0; ticks--)
            {
                _sim.EntityManager.SetComponentData(clock, new SimClock { Tick = ++tick });
                Count(character, ticks);
                Read();
            }
        }

        private RosterSnapshot Snapshot => _reader.Snapshot.Value;

        /// <summary>
        /// Review Focus 1 of M5b: the tavern's count of characters is the simulation's, which counts every Character entity, the
        /// dead in a location and a pooled one too.
        /// </summary>
        [Test]
        public void CharacterCount_IsWhatTheLimitCounts_DeadIncluded()
        {
            _sim.Hire("pooled", "warrior");
            var dead = _sim.CreateDeadMember();
            Read();

            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(dead), Is.True, "precondition: dead");
            Assert.That(Snapshot.CharacterCount, Is.EqualTo(3));
            Assert.That(Snapshot.CharacterCount, Is.EqualTo(_sim.CountEntitiesWith<Character>()), "what HireCharacterSystem counts");
        }

        [Test]
        public void Groups_ByIdOrder_WithNames_MembersInGroupOrder()
        {
            var a = Hire("a");
            var b = Hire("b");
            var c = Hire("c");
            var first = _sim.CreateGroup(c, a);
            var second = _sim.CreateGroup(b);
            _sim.Rename(first, "Zed");
            _sim.Rename(second, "Abe");
            _sim.SetGroupTargetMode(second, GroupTargetMode.Spread);
            // Another archetype, so the order isn't the chunks'.
            _sim.EntityManager.AddComponent<PlainTag>(first);

            Read();

            Assert.That(Snapshot.Groups.Select(group => group.Group), Is.EqualTo(new[] { first, second }));
            Assert.That(Snapshot.Groups.Select(group => group.Id), Is.EqualTo(new[] { IdOf(first), IdOf(second) }));
            Assert.That(Snapshot.Groups.Select(group => group.Name.ToString()), Is.EqualTo(new[] { "Zed", "Abe" }));
            Assert.That(Snapshot.Groups.Select(group => group.Mode), Is.EqualTo(new[] { GroupTargetMode.Defend, GroupTargetMode.Spread }));
            Assert.That(Snapshot.Groups.Select(group => group.MemberCount), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(Snapshot.MemberOf(Snapshot.Groups[0], 0).Character, Is.EqualTo(c));
            Assert.That(Snapshot.MemberOf(Snapshot.Groups[0], 1).Character, Is.EqualTo(a));
            Assert.That(Snapshot.MemberOf(Snapshot.Groups[1], 0).Character, Is.EqualTo(b));
        }

        [Test]
        public void Pool_OnlyCharactersWithoutGroup()
        {
            var a = Hire("a");
            _sim.CreateGroup(Hire("b"));
            var c = Hire("c");
            // Another archetype, so the order isn't the chunks'.
            _sim.EntityManager.AddComponent<PlainTag>(a);

            Read();

            Assert.That(Snapshot.Pool.Select(character => character.Character), Is.EqualTo(new[] { a, c }));
            var last = Snapshot.Pool[1];
            Assert.That(last.Id, Is.EqualTo(IdOf(c)));
            Assert.That(last.Name.ToString(), Is.EqualTo("c"));
            Assert.That(last.ClassName, Is.EqualTo("Fighter"));
            Assert.That(last.Level, Is.EqualTo(1));
        }

        [Test]
        public void Place_HubOrLocationDisplayName()
        {
            var group = _sim.CreateGroup(Hire("a"));
            Read();
            Assert.That(Snapshot.Groups[0].IsInHub, Is.True);

            _sim.SendGroup(group, "arena");
            Read();

            Assert.That(Snapshot.Groups[0].IsInHub, Is.False);
            Assert.That(Snapshot.Groups[0].LocationId, Is.EqualTo(new ContentId("arena")));
            Assert.That(Snapshot.Groups[0].LocationName, Is.EqualTo("Old arena"));
        }

        /// <summary>The one read of "a character that can take a hub action": the shop's Into and the stash's Shift+click.</summary>
        [Test]
        public void TryFindLivingInHub_AliveAndNotOutInALocation()
        {
            var pooled = Hire("pooled");
            var hubMember = Hire("member");
            _sim.CreateGroup(hubMember);
            var away = Hire("away");
            _sim.SendGroup(_sim.CreateGroup(away), "arena");
            var fallen = Hire("fallen");
            _sim.EntityManager.SetComponentEnabled<Fallen>(fallen, true);
            Read();

            Assert.That(Snapshot.TryFindLivingInHub(pooled, out var found), Is.True, "in the pool");
            Assert.That(found.Character, Is.EqualTo(pooled));
            Assert.That(Snapshot.TryFindLivingInHub(hubMember, out _), Is.True, "in a group in the hub");
            Assert.That(Snapshot.TryFindLivingInHub(away, out _), Is.False, "out in a location");
            Assert.That(Snapshot.TryFindLivingInHub(fallen, out _), Is.False, "dead");
            Assert.That(Snapshot.TryFindLivingInHub(Entity.Null, out _), Is.False, "none");
        }

        /// <summary>The tavern's Looks list and the village's walkers: the hub groups' living members, then the pool, the dead left out.</summary>
        [Test]
        public void LivingInHub_HubGroupsMembersThenPool_DeadAndAwayLeftOut()
        {
            var pooled = Hire("pooled");
            var first = Hire("first");
            var second = Hire("second");
            var deadMember = Hire("dead member");
            _sim.CreateGroup(second, deadMember, first);
            _sim.EntityManager.SetComponentEnabled<Fallen>(deadMember, true);
            var away = Hire("away");
            _sim.SendGroup(_sim.CreateGroup(away), "arena");
            var fallen = Hire("fallen");
            _sim.EntityManager.SetComponentEnabled<Fallen>(fallen, true);
            var last = Hire("last");
            Read();
            var living = new System.Collections.Generic.List<RosterCharacter> { default };

            Snapshot.LivingInHub(living);

            Assert.That(living.Select(character => character.Character), Is.EqualTo(new[] { second, first, pooled, last }), "the list cleared first");
        }

        [Test]
        public void FallenMember_DeadZeroHealth()
        {
            var dead = _sim.CreateDeadMember();
            var living = _sim.FindCharacter("b");
            _sim.RequestDamage(living, 7);
            _sim.Tick();

            Read();

            var member = Snapshot.MemberOf(Snapshot.Groups[0], 0);
            Assert.That(member.Character, Is.EqualTo(dead));
            Assert.That(member.IsDead, Is.True);
            Assert.That((member.Health, member.IsHealthFull), Is.EqualTo((0, false)));
            Assert.That(member.MaxHealth, Is.EqualTo(MaxHpOf(dead)));
            var other = Snapshot.MemberOf(Snapshot.Groups[0], 1);
            Assert.That(other.IsDead, Is.False);
            Assert.That(other.Health, Is.EqualTo(_sim.EntityManager.HealthOf(living)));
            Assert.That(other.Health, Is.LessThan(other.MaxHealth), "precondition: hurt");
        }

        [Test]
        public void HubCharacter_FullHealth()
        {
            var pooled = Hire("a");

            Read();

            Assert.That(MaxHpOf(pooled), Is.GreaterThan(0), "precondition");
            Assert.That((Snapshot.Pool[0].Health, Snapshot.Pool[0].IsHealthFull), Is.EqualTo((MaxHpOf(pooled), true)));
            Assert.That(Snapshot.Pool[0].MaxHealth, Is.EqualTo(MaxHpOf(pooled)));
        }

        [Test]
        public void InCombat_EnemyTargetsLivingMember()
        {
            var hero = GroupInArena(out _);
            var rat = Rat();
            Read();
            Assert.That(Snapshot.Groups[0].InCombat, Is.False, "no target");

            SetTarget(rat, hero);
            _sim.EntityManager.SetComponentEnabled<Dead>(rat, true);
            ReadNextTick();
            Assert.That(Snapshot.Groups[0].InCombat, Is.False, "a dead enemy");

            _sim.EntityManager.SetComponentEnabled<Dead>(rat, false);
            _sim.EntityManager.SetComponentEnabled<Dead>(hero, true);
            ReadNextTick();
            Assert.That(Snapshot.Groups[0].InCombat, Is.False, "a dead member");

            _sim.EntityManager.SetComponentEnabled<Dead>(hero, false);
            ReadNextTick();
            Assert.That(Snapshot.Groups[0].InCombat, Is.True);
        }

        [Test]
        public void InCombat_HeldForInCombatSeconds_ThenClears()
        {
            var hero = GroupInArena(out _);
            var rat = Rat();
            SetTarget(rat, hero);
            Tick();
            Assert.That(Snapshot.Groups[0].InCombat, Is.True, "precondition");

            SetTarget(rat, Entity.Null);
            Tick(20);
            Assert.That(Snapshot.Groups[0].InCombat, Is.True, "2 seconds later");

            Tick();
            Assert.That(Snapshot.Groups[0].InCombat, Is.False);
        }

        [Test]
        public void InCombat_RecalledGroup_False()
        {
            var hero = GroupInArena(out var group);
            SetTarget(Rat(), hero);
            Tick();
            Assert.That(Snapshot.Groups[0].InCombat, Is.True, "precondition");

            _sim.Recall(group);
            Read();

            Assert.That(Snapshot.Groups[0].InCombat, Is.False);
        }

        [Test]
        public void InCombat_ReadOnlyOnNewTick()
        {
            var hero = GroupInArena(out _);
            var rat = Rat();
            Read();

            SetTarget(rat, hero);
            Read();
            Assert.That(Snapshot.Groups[0].InCombat, Is.False, "the same tick");

            Tick();
            Assert.That(Snapshot.Groups[0].InCombat, Is.True);
        }

        [Test]
        public void IsByHand_FollowsTheSwitch_InAGroupAndInThePool([Values] bool isPooled)
        {
            var hero = Hire("hero");
            if (!isPooled)
            {
                _sim.CreateGroup(hero);
            }

            _sim.SetControlMode(hero, ControlMode.Manual);
            Read();
            Assert.That(Only(isPooled).IsByHand, Is.True);

            _sim.SetControlMode(hero, ControlMode.Auto);
            Read();
            Assert.That(Only(isPooled).IsByHand, Is.False);
        }

        /// <summary>Nobody watches the group; a shot may land after its shooter is gone.</summary>
        [Test]
        public void IsAttacked_HitByAnEnemy_HeldForAttackedSeconds_ThenClears([Values] bool isShotOfNobody)
        {
            var hero = GroupInArena(out _);
            var rat = Rat();
            Read();
            Assert.That(Snapshot.Members[0].IsAttacked, Is.False, "nobody hit it");

            _sim.RequestDamage(hero, 1, source: isShotOfNobody ? Entity.Null : rat, shotWay: isShotOfNobody ? new float2(1f, 0f) : null);
            Tick();
            Assert.That(Snapshot.Members[0].IsAttacked, Is.True);
            Tick(30);
            Assert.That(Snapshot.Members[0].IsAttacked, Is.True, "3 seconds later");

            Tick();
            Assert.That(Snapshot.Members[0].IsAttacked, Is.False);
        }

        /// <summary>A fast game runs several ticks between two frames.</summary>
        [Test]
        public void IsAttacked_HitInTheFirstOfSeveralTicks_Seen()
        {
            var hero = GroupInArena(out _);
            Read();

            _sim.RequestDamage(hero, 1, source: Rat());
            Tick(5);

            Assert.That(Snapshot.Members[0].IsAttacked, Is.True);
        }

        [Test]
        public void IsAttacked_OnlyTheOneHit()
        {
            var hero = Hire("hero");
            _sim.SendGroup(_sim.CreateGroup(hero, Hire("other")), "arena");

            _sim.RequestDamage(hero, 1, source: Rat());
            Tick();

            Assert.That(Snapshot.Members.Select(member => member.IsAttacked), Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void IsAttacked_DamageOverTimeAlone_False()
        {
            var hero = GroupInArena(out _);

            _sim.RequestDamage(hero, 1, source: Rat(), effectId: new ContentId("poison"));
            Tick();

            Assert.That(Snapshot.Members[0].Health, Is.LessThan(Snapshot.Members[0].MaxHealth), "precondition: it hurt");
            Assert.That(Snapshot.Members[0].IsAttacked, Is.False);
        }

        [Test]
        public void IsAttacked_DeadOrBackHome_False([Values] bool isDead)
        {
            var hero = GroupInArena(out var group);
            _sim.RequestDamage(hero, 1, source: Rat());
            Tick();
            Assert.That(Snapshot.Members[0].IsAttacked, Is.True, "precondition");

            if (isDead)
            {
                _sim.RequestDamage(hero, 100000);
                _sim.Tick();
            }
            else
            {
                _sim.Recall(group);
            }

            Read();

            Assert.That(Snapshot.Members[0].IsAttacked, Is.False);
        }

        [Test]
        public void CanRejoin_OnlyAfterRejoinDelay()
        {
            SetRejoinDelay(10);
            var dead = _sim.CreateDeadMember();
            uint fallenAt = _sim.EntityManager.GetComponentData<Fallen>(dead).Tick;
            Tick((int)(fallenAt + 9 - _sim.CurrentTick));
            Assert.That(Snapshot.Groups[0].CanRejoin, Is.False);

            Tick();

            Assert.That(Snapshot.Groups[0].CanRejoin, Is.True);
        }

        [Test]
        public void CanRejoin_NobodyFallen_False()
        {
            GroupInArena(out _);

            Tick();

            Assert.That(Snapshot.Groups[0].CanRejoin, Is.False);
        }

        [Test]
        public void CanRejoin_LoadedGroupInHub_False()
        {
            // As right after a load: the dead member's group waits in the hub.
            var dead = Hire("a");
            _sim.CreateGroup(dead, Hire("b"));
            _sim.EntityManager.SetComponentEnabled<Fallen>(dead, true);

            Read();

            Assert.That(Snapshot.MemberOf(Snapshot.Groups[0], 0).IsDead, Is.True, "precondition");
            Assert.That(Snapshot.Groups[0].CanRejoin, Is.False);
        }

        [Test]
        public void ActiveCountAndLimit()
        {
            _sim.CreateGroup(Hire("a"), Hire("b"));
            _sim.CreateGroup(Hire("c"));
            Hire("d");

            Read();

            Assert.That(Snapshot.ActiveCount, Is.EqualTo(3));
            Assert.That(Snapshot.ActiveLimit, Is.EqualTo(_sim.ActiveCharacterLimit));
            Assert.That(Snapshot.ActiveLimit, Is.GreaterThan(0), "precondition");
        }

        [Test]
        public void Gold_IsTheWallets_ChangeIsSeen()
        {
            _sim.Tick();
            _sim.SetSingleton(new PlayerWallet { Gold = 12345 });
            Read();
            Assert.That(Snapshot.Gold, Is.EqualTo(12345));
            uint version = _reader.Snapshot.Version;

            _sim.SetSingleton(new PlayerWallet { Gold = 12346 });
            ReadNextTick();

            Assert.That(Snapshot.Gold, Is.EqualTo(12346));
            Assert.That(_reader.Snapshot.Version, Is.GreaterThan(version));
        }

        [Test]
        public void FreeHires_AreTheWallets_ChangeIsSeen()
        {
            _sim.Tick();
            Read();
            Assert.That(Snapshot.FreeHires, Is.Zero);
            uint version = _reader.Snapshot.Version;

            _sim.FreeHires = 1;
            ReadNextTick();

            Assert.That(Snapshot.FreeHires, Is.EqualTo(1));
            Assert.That(_reader.Snapshot.Version, Is.GreaterThan(version));
        }

        [Test]
        public void HiredCountAndLimit_AreTheWalletsAndTheConfigs_ChangeIsSeen()
        {
            Hire("a");
            Read();
            Assert.That((Snapshot.HiredCount, Snapshot.CharacterLimit), Is.EqualTo((1, _sim.CharacterLimit)));
            uint version = _reader.Snapshot.Version;

            _sim.HiredCount = 5;
            ReadNextTick();
            Assert.That(Snapshot.HiredCount, Is.EqualTo(5));
            Assert.That(_reader.Snapshot.Version, Is.EqualTo(++version));

            _sim.CharacterLimit = 7;
            ReadNextTick();
            Assert.That(Snapshot.CharacterLimit, Is.EqualTo(7));
            Assert.That(_reader.Snapshot.Version, Is.EqualTo(version + 1));
        }

        [Test]
        public void UnchangedWorld_SnapshotNotReplaced()
        {
            var group = _sim.CreateGroup(Hire("a"));
            Hire("b");
            Read();
            uint version = _reader.Snapshot.Version;

            Read();
            Tick();
            Assert.That(_reader.Snapshot.Version, Is.EqualTo(version));

            _sim.Rename(group, "Others");
            Read();
            Assert.That(_reader.Snapshot.Version, Is.EqualTo(version + 1));
        }

        /// <summary>The world changes only in ticks, so a frame without one walks nothing.</summary>
        [Test]
        public void RosterReader_NoNewTick_SkipsWalk()
        {
            _sim.Tick();
            _sim.SetSingleton(new PlayerWallet { Gold = 10 });
            Read();
            var shown = Snapshot;
            uint version = _reader.Snapshot.Version;

            _sim.SetSingleton(new PlayerWallet { Gold = 11 });
            Read();

            Assert.That(Snapshot.Gold, Is.EqualTo(10), "not shown until the next tick");
            Assert.That(Snapshot, Is.SameAs(shown));
            Assert.That(_reader.Snapshot.Version, Is.EqualTo(version));
            Assert.That(_reader.HasWalked, Is.False);
        }

        [Test]
        public void RosterReader_NewTick_Reads()
        {
            _sim.Tick();
            _sim.SetSingleton(new PlayerWallet { Gold = 10 });
            Read();

            _sim.SetSingleton(new PlayerWallet { Gold = 11 });
            Tick();

            Assert.That(Snapshot.Gold, Is.EqualTo(11));
            Assert.That(_reader.HasWalked, Is.True);
        }

        /// <summary>A save made at the tick number shown last: the load must not wait for the next tick.</summary>
        [Test]
        public void RosterReader_AfterLoad_SameTickNumber_Reads()
        {
            _sim.Tick();
            _sim.SetSingleton(new PlayerWallet { Gold = 10 });
            Read();

            _sim.SetSingleton(new PlayerWallet { Gold = 11 });
            _load.Finish(true);
            Read();
            Assert.That(Snapshot.Gold, Is.EqualTo(11), "the loaded state on the next frame");

            _sim.SetSingleton(new PlayerWallet { Gold = 12 });
            Read();
            Assert.That(Snapshot.Gold, Is.EqualTo(11), "the load is one walk");
        }

        /// <summary>A tick seen while a singleton was missing is still owed a walk when it is back.</summary>
        [Test]
        public void RosterReader_LimitBack_SameTick_Reads()
        {
            _sim.Tick();
            _sim.SetSingleton(new PlayerWallet { Gold = 10 });
            Read();
            using var limits = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ActiveCharacterLimit>());
            var limit = limits.GetSingletonEntity();
            _sim.SetSingleton(new PlayerWallet { Gold = 11 });
            _sim.EntityManager.SetEnabled(limit, false);
            ReadNextTick();
            Assert.That(Snapshot.Gold, Is.EqualTo(10), "precondition: kept");

            _sim.EntityManager.SetEnabled(limit, true);
            Read();

            Assert.That(Snapshot.Gold, Is.EqualTo(11));
        }

        /// <summary>The load makes a walk due while the config is out: it waits for the config, the last snapshot kept.</summary>
        [Test]
        public void ConfigMissing_KeepsTheLastSnapshot()
        {
            _sim.Tick();
            _sim.SetSingleton(new PlayerWallet { Gold = 10 });
            Read();
            using var configs = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
            var config = configs.GetSingletonEntity();
            _sim.SetSingleton(new PlayerWallet { Gold = 11 });
            _sim.EntityManager.SetEnabled(config, false);
            _load.Finish(true);

            Read();
            Assert.That((Snapshot.Gold, _reader.HasWalked), Is.EqualTo((10L, false)), "kept while the config is missing");

            _sim.EntityManager.SetEnabled(config, true);
            Read();
            Assert.That((Snapshot.Gold, _reader.HasWalked), Is.EqualTo((11L, true)), "the owed walk once it is back");
        }

        /// <summary>As GroupLeaders picks it: alive there and not on its way back, else the first alive.</summary>
        [Test]
        public void Leader_InALocation_AsTheSimulationPicksIt()
        {
            var members = new[] { Hire("a"), Hire("b"), Hire("c") };
            var group = _sim.CreateGroup(members);
            Read();
            Assert.That(Leader(), Is.EqualTo(members[0]), "the first one in the hub");

            _sim.SendGroup(group, "arena");
            Read();
            Assert.That(Leader(), Is.EqualTo(members[0]));
            _sim.Reorder(group, members[1], members[0], members[2]);
            Read();
            Assert.That(Leader(), Is.EqualTo(members[1]), "the new first one");

            _sim.EntityManager.SetComponentEnabled<Rejoining>(members[1], true);
            ReadNextTick();
            Assert.That(Leader(), Is.EqualTo(members[0]), "the first one is on its way back");
            _sim.EntityManager.SetComponentEnabled<Rejoining>(members[0], true);
            _sim.EntityManager.SetComponentEnabled<Rejoining>(members[2], true);
            ReadNextTick();
            Assert.That(Leader(), Is.EqualTo(members[1]), "everyone is on the way");
            foreach (var member in members)
            {
                _sim.EntityManager.SetComponentEnabled<Rejoining>(member, false);
            }

            _sim.RequestDamage(members[1], 100000);
            Tick();
            Read();
            Assert.That(Leader(), Is.EqualTo(members[0]), "the first one is dead");
            _sim.RequestDamage(members[0], 100000);
            _sim.RequestDamage(members[2], 100000);
            Tick();
            Read();
            Assert.That(Leader(), Is.EqualTo(Entity.Null), "nobody is alive");
        }

        /// <summary>A loaded group brings its dead back to the hub.</summary>
        [Test]
        public void Leader_InTheHub_NotFallen()
        {
            var members = new[] { Hire("a"), Hire("b") };
            _sim.CreateGroup(members);
            _sim.EntityManager.SetComponentEnabled<Fallen>(members[0], true);
            Read();
            Assert.That(Leader(), Is.EqualTo(members[1]));

            _sim.EntityManager.SetComponentEnabled<Fallen>(members[1], true);
            ReadNextTick();
            Assert.That(Leader(), Is.EqualTo(Entity.Null), "everyone is dead");
        }

        [Test]
        public void RosterReader_EffectsAndXp_NoAllocationSteadyState()
        {
            var hero = GroupInArena(out _);
            Add<EffectAsset>("poison").IsDebuff = true;
            _reader = new CharacterReads(_sim.World).CreateRoster(new ContentAssetIndex(_catalog), _clock, _config, _load);
            var character = _sim.EntityManager.GetComponentData<Character>(hero);
            character.Xp = 7;
            _sim.EntityManager.SetComponentData(hero, character);
            var effects = _sim.EntityManager.GetBuffer<ActiveEffect>(hero);
            effects.Add(new ActiveEffect { EffectId = new ContentId("rage_fx"), RemainingTicks = 20, Level = 3, PowerPercent = 150 });
            effects.Add(new ActiveEffect { EffectId = new ContentId("poison"), RemainingTicks = 21, Level = 1, PowerPercent = 100, HitDamage = PointReads.Hundredths(3) });
            Read();

            var member = Snapshot.Members[0];
            Assert.That(member.Xp, Is.EqualTo(7));
            Assert.That(member.XpToNext, Is.EqualTo(_sim.GetSingleton<LevelingRules>().CalculateXpToNextLevel(1)));
            Assert.That(member.ClassId, Is.EqualTo(new ContentId("warrior")));
            Assert.That(member.EffectCount, Is.EqualTo(2));
            Assert.That(Snapshot.EffectOf(member, 0), Is.EqualTo(new RosterEffect(new ContentId("rage_fx"), false, 2, 150, 0, isEndless: false)), "20 ticks, 10 a second, its strength");
            Assert.That(Snapshot.EffectOf(member, 1), Is.EqualTo(new RosterEffect(new ContentId("poison"), true, 3, 100, 3, isEndless: false)), "rounded up");

            uint version = _reader.Snapshot.Version;
            Count(hero, 19);
            ReadNextTick();
            Assert.That(_reader.Snapshot.Version, Is.EqualTo(version), "the same second");
            Count(hero, 100);
            ReadNextTick();
            Assert.That(_reader.Snapshot.Version, Is.GreaterThan(version));
            // The spare snapshot's lists are warm too.
            using var clocks = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            var clock = clocks.GetSingletonEntity();
            Frames(hero, clock);
            version = _reader.Snapshot.Version;
            Assert.That(() => Frames(hero, clock), Is.Not.AllocatingGCMemory());
            Assert.That(_reader.Snapshot.Version, Is.GreaterThan(version + 5), "the seconds kept changing");
        }

        /// <summary>A toggle's effect has no end (Plan 06 M4): it reads as endless, without seconds.</summary>
        [Test]
        public void RosterReader_EndlessEffect_NoSeconds()
        {
            var hero = GroupInArena(out _);
            _sim.EntityManager.GetBuffer<ActiveEffect>(hero).Add(new ActiveEffect { EffectId = new ContentId("rage_fx"), RemainingTicks = ActiveEffect.Endless, Level = 1, PowerPercent = 100 });

            Read();

            Assert.That(Snapshot.EffectOf(Snapshot.Members[0], 0), Is.EqualTo(new RosterEffect(new ContentId("rage_fx"), false, 0, 100, 0, isEndless: true)));
        }

        /// <summary>Another source's effect at the same strength and with the same time left is a change when its hits differ (Plan 07 M1).</summary>
        [Test]
        public void StrongerBleeding_NewNumber()
        {
            var hero = GroupInArena(out _);
            _sim.EntityManager.GetBuffer<ActiveEffect>(hero).Add(new ActiveEffect { EffectId = new ContentId("poison"), RemainingTicks = 21, Level = 1, PowerPercent = 100, HitDamage = PointReads.Hundredths(3) });
            Read();
            Assert.That(Snapshot.EffectOf(Snapshot.Members[0], 0).HitDamage, Is.EqualTo(3), "precondition");
            uint version = _reader.Snapshot.Version;

            _sim.EntityManager.GetBuffer<ActiveEffect>(hero).ElementAt(0).HitDamage = PointReads.Hundredths(9);
            ReadNextTick();

            Assert.That(_reader.Snapshot.Version, Is.GreaterThan(version));
            Assert.That(Snapshot.EffectOf(Snapshot.Members[0], 0).HitDamage, Is.EqualTo(9));
        }

        [Test]
        public void RosterReader_NoAllocationSteadyState()
        {
            var hero = GroupInArena(out _);
            Hire("pooled");
            var rat = Rat();
            SetTarget(rat, hero);
            _sim.Tick();
            using var clocks = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            var clock = clocks.GetSingletonEntity();
            uint now = _sim.CurrentTick;
            ReadFrames(hero, clock, now);
            uint version = _reader.Snapshot.Version;

            Assert.That(() => ReadFrames(hero, clock, now + 100), Is.Not.AllocatingGCMemory());

            Assert.That(_reader.Snapshot.Version, Is.GreaterThan(version + 50), "the health kept changing");
            Assert.That(Snapshot.Groups[0].InCombat, Is.True, "the enemies were read");
            Assert.That(Snapshot.Members[0].IsAttacked, Is.True, "the blows were read");
        }

        /// <summary>100 frames, a tick and a blow each.</summary>
        private void ReadFrames(Entity hero, Entity clock, uint tick)
        {
            for (uint i = 1; i <= 100; i++)
            {
                _sim.EntityManager.SetComponentData(clock, new SimClock { Tick = tick + i });
                _sim.EntityManager.SetHealth(hero, 100 + (int)i);
                _sim.EntityManager.SetComponentData(hero, new LastBlow { Tick = tick + i });
                Read();
            }
        }

        /// <summary>One frame: the clock, then the roster.</summary>
        private void Read()
        {
            _now += 1f;
            _clock.Observe(_now);
            _reader.Read();
        }

        /// <summary>Ticks, with a frame after the last.</summary>
        private void Tick(int count = 1)
        {
            _sim.Tick(count);
            Read();
        }

        /// <summary>A frame that sees a new tick, with no system run, so what a test set stays.</summary>
        private void ReadNextTick()
        {
            _sim.SetSingleton(new SimClock { Tick = _sim.CurrentTick + 1 });
            Read();
        }

        private Entity Hire(string name)
        {
            return _sim.Hire(name, "warrior");
        }

        private RosterCharacter Only(bool isPooled)
        {
            return isPooled ? Snapshot.Pool[0] : Snapshot.Members[0];
        }

        /// <summary>A lone hero in the arena.</summary>
        private Entity GroupInArena(out Entity group)
        {
            var hero = Hire("hero");
            group = _sim.CreateGroup(hero);
            _sim.SendGroup(group, "arena");
            return hero;
        }

        private Entity Rat()
        {
            return _sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
        }

        private void SetTarget(Entity enemy, Entity target)
        {
            _sim.EntityManager.SetComponentData(enemy, new EnemyTarget { Value = target });
        }

        private void SetRejoinDelay(int ticks)
        {
            var config = _sim.GetSingleton<SimConfig>();
            config.RejoinDelayTicks = ticks;
            _sim.SetSingleton(config);
        }

        private int MaxHpOf(Entity character)
        {
            return _sim.EntityManager.StatsInPoints(character).MaxHp;
        }

        private ulong IdOf(Entity entity)
        {
            return _sim.EntityManager.GetComponentData<PersistentId>(entity).Value;
        }

        private T Add<T>(string key) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = key;
            _catalog.Assets.Add(asset);
            return asset;
        }

        private struct PlainTag : IComponentData
        {
        }
    }
}
