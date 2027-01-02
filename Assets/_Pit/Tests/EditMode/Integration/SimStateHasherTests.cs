using System;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Pit.Sim.Discovery;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Integration
{
    /// <summary>The determinism hash tells apart two runs that differ only in where a fallen character's body lies.</summary>
    public sealed class SimStateHasherTests
    {
        [Test]
        public void FallenBody_Position_ChangesHash()
        {
            using var sim = new SimTestWorld();
            var body = FallenBodyOfTwo(sim);
            var before = new SimStateHasher().Hash(sim);

            var transform = sim.EntityManager.GetComponentData<LocalTransform>(body);
            transform.Position.x += 0.5f;
            sim.EntityManager.SetComponentData(body, transform);

            Assert.That(new SimStateHasher().Hash(sim), Is.Not.EqualTo(before));
        }

        [Test]
        public void FallenBody_Location_ChangesHash()
        {
            using var sim = new SimTestWorld();
            var body = FallenBodyOfTwo(sim);
            var before = new SimStateHasher().Hash(sim);

            var location = sim.EntityManager.GetSharedComponent<LocationId>(body);
            sim.EntityManager.SetSharedComponent(body, new LocationId { Index = location.Index + 1 });

            Assert.That(new SimStateHasher().Hash(sim), Is.Not.EqualTo(before));
        }

        /// <summary>When its character gets up, and with how much.</summary>
        [Test]
        public void FallenBody_Rise_ChangesHash()
        {
            using var sim = new SimTestWorld();
            var body = FallenBodyOfTwo(sim);
            var lying = sim.EntityManager.GetComponentData<FallenBody>(body);

            AssertChangesHash(sim, "tick", () => sim.EntityManager.SetComponentData(body, new FallenBody { Character = lying.Character, RiseTick = 7 }));
            AssertChangesHash(sim, "percent", () => sim.EntityManager.SetComponentData(body, new FallenBody { Character = lying.Character, RiseTick = 7, RisePercent = 30 }));
        }

        /// <summary>The tick of the last fall counts after the raise too: it decides whether a projectile still lands.</summary>
        [Test]
        public void FallenTick_NotFallen_ChangesHash()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.False, "precondition: not fallen");

            AssertChangesHash(sim, "tick", () => sim.EntityManager.SetComponentData(hero, new Fallen { Tick = 7 }));
        }

        /// <summary>Whoever waits in a frozen location counts as if it stood in a running one, and so does since when it waits.</summary>
        [Test]
        public void FrozenLocation_ChangesHash()
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 1, freezeDelayTicks: 5);
            var entities = sim.EntityManager;
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            sim.SendGroup(group, "field");
            var rat = sim.TickUntilEnemyIn("field");
            var tail = sim.DropItem("rat_tail", 1, "field", new float2(5.5f, 5.5f));
            sim.Recall(group);
            sim.Tick(5);
            Assert.That((entities.HasComponent<Disabled>(rat), entities.HasComponent<Disabled>(tail)), Is.EqualTo((true, true)), "precondition: frozen");
            var field = sim.GetLocation("field");
            var rest = entities.GetComponentData<LocationRest>(field);

            AssertChangesHash(sim, "a waiting enemy's health", () => entities.SetHealth(rat, 7));
            AssertChangesHash(sim, "a waiting item", () => entities.SetComponentData(tail, new GroundItem { ItemId = new ContentId("rat_tail"), Count = 2 }));
            AssertChangesHash(sim, "since when it is empty", () => entities.SetComponentData(field, new LocationRest { LeftTick = rest.LeftTick + 1, FrozenTick = rest.FrozenTick }));
            AssertChangesHash(sim, "since when it is frozen", () => entities.SetComponentData(field, new LocationRest { LeftTick = rest.LeftTick + 1, FrozenTick = rest.FrozenTick + 1 }));
            AssertChangesHash(sim, "frozen", () => entities.SetComponentEnabled<Frozen>(field, false));
        }

        [Test]
        public void BossRun_ChangesHash()
        {
            using var sim = new SimTestWorld(new TestContent().CreateWithDen(), ticks: 1);
            var entities = sim.EntityManager;
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            var den = sim.GetLocation(TestContent.Den);

            AssertChangesHash(sim, "the group", () => entities.SetComponentData(den, new BossRun { Group = group }));
            AssertChangesHash(sim, "where it came from", () => entities.SetComponentData(den, new BossRun { Group = group, ReturnIndex = 2 }));
            AssertChangesHash(sim, "the end", () => entities.SetComponentData(den, new BossRun { Group = group, ReturnIndex = 2, EndTick = 7 }));
            bool isOn = entities.IsComponentEnabled<BossRun>(den);
            AssertChangesHash(sim, "whether it goes on", () => entities.SetComponentEnabled<BossRun>(den, !isOn));
        }

        [Test]
        public void Summoning_ChangesHash()
        {
            using var sim = new SimTestWorld(new PackContent().Add(new TestContent().Create()), decisions: false, ticks: 1);
            var entities = sim.EntityManager;
            var leader = sim.SpawnEnemy(PackContent.Leader, "arena", new float2(5.5f, 5.5f));

            AssertChangesHash(sim, "how often it called", () => entities.SetComponentData(leader, new SummonState { Used = 1 }));
            var request = entities.CreateEntity();
            AssertChangesHash(sim, "a call that waits", () => entities.AddComponentData(request, new SummonRequest { Caller = leader, Count = 1 }));
            AssertChangesHash(sim, "how many", () => entities.SetComponentData(request, new SummonRequest { Caller = leader, Count = 2 }));
            AssertChangesHash(sim, "whom", () => entities.SetComponentData(request, new SummonRequest { Caller = leader, Count = 2, EnemyId = new ContentId(PackContent.Wolf) }));
            AssertChangesHash(sim, "how near", () => entities.SetComponentData(request, new SummonRequest { Caller = leader, Count = 2, EnemyId = new ContentId(PackContent.Wolf), MinDistance = 1f }));
            AssertChangesHash(sim, "how far", () => entities.SetComponentData(request, new SummonRequest { Caller = leader, Count = 2, EnemyId = new ContentId(PackContent.Wolf), MinDistance = 1f, MaxDistance = 2f }));
            AssertChangesHash(sim, "who", () => entities.SetComponentData(request, new SummonRequest { Count = 2, EnemyId = new ContentId(PackContent.Wolf) }));
        }

        [Test]
        public void OpenedLocation_ChangesHash()
        {
            using var sim = new SimTestWorld(ticks: 1, startLocation: "arena");
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<OpenedLocation>());

            AssertChangesHash(sim, "another open", () => query.GetSingletonBuffer<OpenedLocation>().Add(new OpenedLocation { LocationId = new ContentId("field") }));
        }

        /// <summary>A load lists the open locations in the content's order, the game in the order they opened: the same state.</summary>
        [Test]
        public void OpenedLocations_OrderDoesNotChangeHash()
        {
            using var sim = new SimTestWorld(ticks: 1, startLocation: "arena");
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<OpenedLocation>());
            query.GetSingletonBuffer<OpenedLocation>().Add(new OpenedLocation { LocationId = new ContentId("field") });
            var before = new SimStateHasher().Hash(sim);

            var opened = query.GetSingletonBuffer<OpenedLocation>();
            (opened[0], opened[1]) = (opened[1], opened[0]);

            Assert.That(new SimStateHasher().Hash(sim), Is.EqualTo(before));
        }

        [Test]
        public void LearnedRecipe_ChangesHash()
        {
            using var sim = new SimTestWorld(ticks: 1);
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<LearnedRecipe>());

            AssertChangesHash(sim, "a recipe learned", () => query.GetSingletonBuffer<LearnedRecipe>().Add(new LearnedRecipe { RecipeId = new ContentId("long_sword") }));
            AssertChangesHash(sim, "another one", () =>
            {
                var learned = query.GetSingletonBuffer<LearnedRecipe>();
                learned[0] = new LearnedRecipe { RecipeId = new ContentId("treated_leather") };
            });
        }

        /// <summary>A load lists them in the content's order, the game in the order they were learned: the same state.</summary>
        [Test]
        public void LearnedRecipes_OrderDoesNotChangeHash()
        {
            using var sim = new SimTestWorld(ticks: 1);
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<LearnedRecipe>());
            var learned = query.GetSingletonBuffer<LearnedRecipe>();
            learned.Add(new LearnedRecipe { RecipeId = new ContentId("long_sword") });
            learned.Add(new LearnedRecipe { RecipeId = new ContentId("treated_leather") });
            var before = new SimStateHasher().Hash(sim);

            (learned[0], learned[1]) = (learned[1], learned[0]);

            Assert.That(new SimStateHasher().Hash(sim), Is.EqualTo(before));
        }

        [Test]
        public void Discoveries_ChangeHash()
        {
            using var sim = new SimTestWorld(ticks: 1);
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<MetEnemy>(), ComponentType.ReadWrite<FoundDrop>(), ComponentType.ReadWrite<FoundItem>());
            var (rat, king, tail) = (new ContentId("rat"), new ContentId("rat_king"), new ContentId("rat_tail"));

            AssertChangesHash(sim, "an enemy met", () => query.GetSingletonBuffer<MetEnemy>().Add(new MetEnemy { EnemyId = rat }));
            AssertChangesHash(sim, "its kill", () => query.GetSingletonBuffer<MetEnemy>().ElementAt(0).Kills++);
            AssertChangesHash(sim, "a drop", () => query.GetSingletonBuffer<FoundDrop>().Add(new FoundDrop { EnemyId = rat, ItemId = tail }));
            AssertChangesHash(sim, "another enemy's", () => query.GetSingletonBuffer<FoundDrop>().ElementAt(0).EnemyId = king);
            AssertChangesHash(sim, "an item", () => query.GetSingletonBuffer<FoundItem>().Add(new FoundItem { ItemId = tail }));
        }

        /// <summary>A load may list them in another order than the game found them: the same state.</summary>
        [Test]
        public void Discoveries_OrderDoesNotChangeHash()
        {
            using var sim = new SimTestWorld(ticks: 1);
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<MetEnemy>(), ComponentType.ReadWrite<FoundDrop>(), ComponentType.ReadWrite<FoundItem>());
            var (rat, king, tail, cap) = (new ContentId("rat"), new ContentId("rat_king"), new ContentId("rat_tail"), new ContentId("leather_cap"));
            var met = query.GetSingletonBuffer<MetEnemy>();
            met.Add(new MetEnemy { EnemyId = rat, Kills = 3 });
            met.Add(new MetEnemy { EnemyId = king, Kills = 1 });
            var drops = query.GetSingletonBuffer<FoundDrop>();
            drops.Add(new FoundDrop { EnemyId = rat, ItemId = tail });
            drops.Add(new FoundDrop { EnemyId = rat, ItemId = cap });
            var items = query.GetSingletonBuffer<FoundItem>();
            items.Add(new FoundItem { ItemId = tail });
            items.Add(new FoundItem { ItemId = cap });
            var before = new SimStateHasher().Hash(sim);

            (met[0], met[1]) = (met[1], met[0]);
            (drops[0], drops[1]) = (drops[1], drops[0]);
            (items[0], items[1]) = (items[1], items[0]);

            Assert.That(new SimStateHasher().Hash(sim), Is.EqualTo(before));
        }

        [Test]
        public void Appearance_ChangesHash()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var before = new SimStateHasher().Hash(sim);

            var look = sim.EntityManager.GetComponentData<Appearance>(hero);
            look.Body = look.Body == BodyType.Male ? BodyType.Female : BodyType.Male;
            sim.EntityManager.SetComponentData(hero, look);

            Assert.That(new SimStateHasher().Hash(sim), Is.Not.EqualTo(before));
        }

        [Test]
        public void Rejoining_ChangesHash()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var before = new SimStateHasher().Hash(sim);

            sim.EntityManager.SetComponentEnabled<Rejoining>(hero, true);

            Assert.That(new SimStateHasher().Hash(sim), Is.Not.EqualTo(before));
        }

        [Test]
        public void LastAttacker_ChangesHash()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var rat = sim.TickUntilEnemyIn("field");

            AssertChangesHash(sim, "unit", () => sim.EntityManager.SetComponentData(rat, new LastAttacker { Unit = hero }));
            AssertChangesHash(sim, "tick", () => sim.EntityManager.SetComponentData(rat, new LastAttacker { Unit = hero, Tick = 7 }));
        }

        /// <summary>Whether the enemy goes on healing, and what of it the next number shows.</summary>
        [Test]
        public void LedOut_ChangesHash()
        {
            using var sim = new SimTestWorld(ticks: 1);
            var rat = sim.TickUntilEnemyIn("field");

            AssertChangesHash(sim, "led out", () => sim.EntityManager.SetComponentEnabled<LedOut>(rat, true));
            AssertChangesHash(sim, "unshown", () => sim.EntityManager.SetComponentData(rat, new LedOut { Unshown = 7 }));
        }

        /// <summary>A passive enemy's next decision reads it.</summary>
        [Test]
        public void EnemyTarget_ChangesHash()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var rat = sim.TickUntilEnemyIn("field");

            AssertChangesHash(sim, "unit", () => sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = hero }));
        }

        [Test]
        public void ChasedTarget_ChangesHash()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var rat = sim.TickUntilEnemyIn("field");

            AssertChangesHash(sim, "unit", () => sim.EntityManager.SetComponentData(rat, new ChasedTarget { Unit = hero }));
            AssertChangesHash(sim, "walk", () => sim.EntityManager.SetComponentData(rat, new ChasedTarget { Unit = hero, WalkLeft = 3.5f }));
            AssertChangesHash(sim, "tick", () => sim.EntityManager.SetComponentData(rat, new ChasedTarget { Unit = hero, WalkLeft = 3.5f, RememberedTick = 7 }));
        }

        [Test]
        public void ChosenStand_ChangesHash()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "field");
            var stand = new ChosenStand();

            AssertStandChangesHash("target", (ref ChosenStand chosen) => chosen.Target = hero);
            AssertStandChangesHash("target's place", (ref ChosenStand chosen) => chosen.TargetPosition = new float2(1f, 2f));
            AssertStandChangesHash("when it was seen there", (ref ChosenStand chosen) => chosen.SeenTick = 3);
            AssertStandChangesHash("range", (ref ChosenStand chosen) => chosen.Reach = new SkillReach(6f, 0f, false, false));
            AssertStandChangesHash("minimum range", (ref ChosenStand chosen) => chosen.Reach = new SkillReach(6f, 2f, false, false));
            AssertStandChangesHash("line", (ref ChosenStand chosen) => chosen.Reach = new SkillReach(6f, 2f, true, false));
            AssertStandChangesHash("body-wide line", (ref ChosenStand chosen) => chosen.Reach = new SkillReach(6f, 2f, true, true));
            AssertStandChangesHash("answer", (ref ChosenStand chosen) => chosen.Answer = StandAnswer.Stand);
            AssertStandChangesHash("place", (ref ChosenStand chosen) => chosen.Place = new float2(3f, 4f));
            AssertStandChangesHash("next look", (ref ChosenStand chosen) => chosen.AskAgainTick = 7);
            AssertStandChangesHash("wait", (ref ChosenStand chosen) => chosen.WaitTicks = 5);
            AssertStandChangesHash("turned", (ref ChosenStand chosen) => chosen.Turns = 1);
            AssertStandChangesHash("stepped", (ref ChosenStand chosen) => chosen.Steps = 1);
            AssertStandChangesHash("has a failed place", (ref ChosenStand chosen) => chosen.HasFailedPlace = true);
            AssertStandChangesHash("failed place", (ref ChosenStand chosen) => chosen.FailedPlace = new float2(5f, 6f));

            void AssertStandChangesHash(string name, StandEdit edit)
            {
                edit(ref stand);
                AssertChangesHash(sim, name, () => sim.EntityManager.SetComponentData(hero, stand));
            }
        }

        private delegate void StandEdit(ref ChosenStand stand);

        [Test]
        public void Hash_ChangesWith_LastBlow()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");

            AssertChangesHash(sim, "last blow", () => sim.EntityManager.SetComponentData(hero, new LastBlow { Tick = 7 }));
        }

        [Test]
        public void Hash_ChangesWith_Counter()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var other = sim.Hire("b", "warrior");

            AssertChangesHash(sim, "waiting", () => sim.EntityManager.SetComponentEnabled<Counter>(hero, true));
            AssertChangesHash(sim, "target", () => sim.EntityManager.SetComponentData(hero, new Counter { Target = other }));
            AssertChangesHash(sim, "start", () => sim.EntityManager.SetComponentData(hero, new Counter { Target = other, StartTick = 7 }));
        }

        /// <summary>
        /// What the interface's commands touch: a group's order and location, control, the two attack settings, the skill bar
        /// and the manual order.
        /// </summary>
        [Test]
        public void Hash_ChangesWith_GroupOrder_Control_SkillBar_ManualOrder()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var group = sim.CreateGroup(hero, sim.Hire("b", "warrior"));
            sim.SendGroup(group, "arena");
            var entities = sim.EntityManager;

            AssertChangesHash(sim, "group order", () =>
            {
                var members = entities.GetBuffer<GroupMemberEntry>(group);
                (members[0], members[1]) = (members[1], members[0]);
            });
            AssertChangesHash(sim, "group name", () => entities.SetComponentData(group, new GroupName { Value = "Wolves" }));
            AssertChangesHash(sim, "group location", () => entities.SetComponentData(group, new Group { Location = sim.GetLocation("field") }));
            AssertChangesHash(sim, "control", () => entities.SetComponentData(hero, new Control { Mode = ControlMode.Manual }));
            AssertChangesHash(sim, "auto-attack", () => entities.SetComponentData(hero, new AutoAttack { IsOn = false }));
            AssertChangesHash(sim, "auto-loot", () => entities.SetComponentData(hero, new AutoLoot { IsOn = !entities.GetComponentData<AutoLoot>(hero).IsOn }));
            AssertChangesHash(sim, "bar skill", () => SetSlot(sim, hero, new SkillBarSlot { SkillId = new ContentId("drink_rage") }));
            AssertChangesHash(sim, "bar item", () => SetSlot(sim, hero, new SkillBarSlot { ItemId = new ContentId("rage_potion") }));
            AssertChangesHash(sim, "bar loop", () => SetSlot(sim, hero, new SkillBarSlot { ItemId = new ContentId("rage_potion"), IsLooped = true }));
            AssertChangesHash(sim, "order kind", () => EditOrder(sim, hero, (ref ManualOrder order) => order.Kind = ManualOrderKind.Attack));
            AssertChangesHash(sim, "order to follow", () => EditOrder(sim, hero, (ref ManualOrder order) => order.Kind = ManualOrderKind.Follow));
            AssertChangesHash(sim, "order position", () => EditOrder(sim, hero, (ref ManualOrder order) => order.Position = new float2(1f, 2f)));
            AssertChangesHash(sim, "order target", () => EditOrder(sim, hero, (ref ManualOrder order) => order.Target = hero));
            AssertChangesHash(sim, "auto-attack's target", () => EditOrder(sim, hero, (ref ManualOrder order) => order.AutoTarget = hero));
            AssertChangesHash(sim, "held place", () => EditOrder(sim, hero, (ref ManualOrder order) => order.IsHoldingPlace = true));
            AssertChangesHash(sim, "waiting skill", () => EditOrder(sim, hero, (ref ManualOrder order) => order.UseSkillId = new ContentId("drink_rage")));
            AssertChangesHash(sim, "waiting item", () => EditOrder(sim, hero, (ref ManualOrder order) => order.UseItemId = new ContentId("rage_potion")));
            AssertChangesHash(sim, "waiting aim kind", () => EditOrder(sim, hero, (ref ManualOrder order) => order.UseAim.Kind = AimKind.Place));
            AssertChangesHash(sim, "waiting aim unit", () => EditOrder(sim, hero, (ref ManualOrder order) => order.UseAim.Unit = hero));
            AssertChangesHash(sim, "waiting aim place", () => EditOrder(sim, hero, (ref ManualOrder order) => order.UseAim.Place = new float2(1f, 2f)));
            AssertChangesHash(sim, "waiting use's tick", () => EditOrder(sim, hero, (ref ManualOrder order) => order.UseTick = 7));
            AssertChangesHash(sim, "waiting use's walk", () => EditOrder(sim, hero, (ref ManualOrder order) => order.UseWalk = UseWalk.Walking));
            AssertChangesHash(sim, "waiting use's blocked way", () => EditOrder(sim, hero, (ref ManualOrder order) => order.IsWayBlocked = true));
        }

        /// <summary>
        /// What skill levels and toggles add (Plan 06 M3, M4): a known skill's level, a toggle's switch and sleep, an
        /// effect's level, strength, damage of a hit, source (whom a taunted enemy attacks, M7) and landing tick, a stun, a push and a charge (M8),
        /// a swing's level, and its direction, hits left, hit index, extra area and aim (M6).
        /// </summary>
        [Test]
        public void Hash_ChangesWith_KnownLevel_Toggle_EffectLevelPowerHitSourceAndLanding_Stun_Push_Charge_SwingLevelDirectionHitsAreaAndAim()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var other = sim.Hire("b", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            var entities = sim.EntityManager;
            Assert.That(entities.HasComponent<LocalTransform>(hero), Is.True, "precondition: in the arena");
            entities.GetBuffer<ActiveEffect>(hero).Add(new ActiveEffect { EffectId = new ContentId("rage_fx"), RemainingTicks = 10, Level = 1, PowerPercent = 100 });

            AssertChangesHash(sim, "known level", () => sim.SetKnownLevel(hero, "battle_cry", 2));
            AssertChangesHash(sim, "toggle on", () => entities.GetBuffer<ActiveToggle>(hero).Add(new ActiveToggle { SkillId = new ContentId("battle_cry") }));
            AssertChangesHash(sim, "toggle asleep", () => entities.GetBuffer<ActiveToggle>(hero).ElementAt(0).IsAsleep = true);
            AssertChangesHash(sim, "effect level", () => EditEffect(sim, hero, (ref ActiveEffect effect) => effect.Level = 2));
            AssertChangesHash(sim, "effect power", () => EditEffect(sim, hero, (ref ActiveEffect effect) => effect.PowerPercent = 150));
            AssertChangesHash(sim, "effect hit damage", () => EditEffect(sim, hero, (ref ActiveEffect effect) => effect.HitDamage = 3));
            AssertChangesHash(sim, "effect source", () => EditEffect(sim, hero, (ref ActiveEffect effect) => effect.Source = other));
            AssertChangesHash(sim, "effect's landing", () => EditEffect(sim, hero, (ref ActiveEffect effect) => effect.AppliedTick = 1));
            AssertChangesHash(sim, "a shot away", () => entities.GetBuffer<AwayShot>(hero).Add(new AwayShot { EffectId = new ContentId("rage_fx"), Place = 1, LaunchTick = 1 }));
            AssertChangesHash(sim, "stunned", () => entities.SetComponentEnabled<Stunned>(hero, true));
            AssertChangesHash(sim, "pushed", () => entities.SetComponentEnabled<Push>(hero, true));
            AssertChangesHash(sim, "push velocity", () => entities.SetComponentData(hero, new Push { Velocity = new float2(1f, 0f) }));
            AssertChangesHash(sim, "push end", () => entities.SetComponentData(hero, new Push { Velocity = new float2(1f, 0f), EndTick = 5 }));
            AssertChangesHash(sim, "charging", () => entities.SetComponentEnabled<Charge>(hero, true));
            AssertChangesHash(sim, "charge target", () => entities.SetComponentData(hero, new Charge { Target = other }));
            AssertChangesHash(sim, "charge skill", () => entities.SetComponentData(hero, new Charge { Target = other, SkillId = new ContentId("battle_cry") }));
            AssertChangesHash(sim, "charge level", () => entities.SetComponentData(hero, new Charge { Target = other, Level = 2 }));
            AssertChangesHash(sim, "charge end", () => entities.SetComponentData(hero, new Charge { Target = other, EndTick = 5 }));
            AssertChangesHash(sim, "charge cancelled", () => entities.SetComponentData(hero, new Charge { Target = other, IsCancelled = true }));
            AssertChangesHash(sim, "swing level", () =>
            {
                var swing = entities.GetComponentData<Swing>(hero);
                swing.Level = 3;
                entities.SetComponentData(hero, swing);
            });
            AssertChangesHash(sim, "swing direction", () =>
            {
                var swing = entities.GetComponentData<Swing>(hero);
                swing.Direction = new float2(1f, 0f);
                entities.SetComponentData(hero, swing);
            });
            AssertChangesHash(sim, "swing hits left", () =>
            {
                var swing = entities.GetComponentData<Swing>(hero);
                swing.HitsLeft = 1;
                entities.SetComponentData(hero, swing);
            });
            AssertChangesHash(sim, "swing hit index", () =>
            {
                var swing = entities.GetComponentData<Swing>(hero);
                swing.HitIndex = 1;
                entities.SetComponentData(hero, swing);
            });
            AssertChangesHash(sim, "swing of a pair", () =>
            {
                var swing = entities.GetComponentData<Swing>(hero);
                swing.MainHandShare = 500_000;
                entities.SetComponentData(hero, swing);
            });
            AssertChangesHash(sim, "swing extra area", () =>
            {
                var swing = entities.GetComponentData<Swing>(hero);
                swing.ExtraAreaRadius = 1f;
                entities.SetComponentData(hero, swing);
            });
            AssertChangesHash(sim, "swing extra effect", () =>
            {
                var swing = entities.GetComponentData<Swing>(hero);
                swing.EffectUpgradeId = new ContentId("ignite");
                entities.SetComponentData(hero, swing);
            });
            AssertChangesHash(sim, "swing after its target", () =>
            {
                var swing = entities.GetComponentData<Swing>(hero);
                swing.FollowsTarget = true;
                entities.SetComponentData(hero, swing);
            });
            AssertChangesHash(sim, "where the swing's target was", () =>
            {
                var swing = entities.GetComponentData<Swing>(hero);
                swing.Aim.Place = new float2(3f, 4f);
                entities.SetComponentData(hero, swing);
            });
            AssertChangesHash(sim, "swing aim", () =>
            {
                var swing = entities.GetComponentData<Swing>(hero);
                swing.Aim = new SkillAim { Kind = AimKind.Place, Place = new float2(1f, 2f) };
                entities.SetComponentData(hero, swing);
            });
            AssertChangesHash(sim, "swing at one named by hand", () =>
            {
                var swing = entities.GetComponentData<Swing>(hero);
                swing.Aim = new SkillAim { Kind = AimKind.Unit, Unit = other };
                entities.SetComponentData(hero, swing);
            });
        }

        /// <summary>A projectile in flight (Plan 06 M5): that it flies at all, where it is and what it carries.</summary>
        [Test]
        public void Hash_ChangesWith_Projectile()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var other = sim.Hire("b", "warrior");
            var entities = sim.EntityManager;
            var projectile = Entity.Null;

            AssertChangesHash(sim, "launch", () => projectile = entities.CreateEntity(typeof(Projectile), typeof(LocalTransform), typeof(LocationId)));
            AssertChangesHash(sim, "location", () => entities.SetSharedComponent(projectile, new LocationId { Index = 1 }));
            AssertChangesHash(sim, "position", () => entities.SetComponentData(projectile, LocalTransform.FromPosition(1f, 2f, 0f)));
            AssertChangesHash(sim, "target", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.Target = other));
            AssertChangesHash(sim, "target id", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.TargetId = 1));
            AssertChangesHash(sim, "target place", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.TargetPlace = new float2(3f, 4f)));
            AssertChangesHash(sim, "source", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.Source = hero));
            AssertChangesHash(sim, "source team", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.SourceTeam = TeamKind.Enemies));
            AssertChangesHash(sim, "area", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.AreaRadius = 1f));
            AssertChangesHash(sim, "extra effect", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.EffectUpgradeId = new ContentId("ignite")));
            AssertChangesHash(sim, "source id", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.SourceId = 1));
            AssertChangesHash(sim, "launch tick", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.LaunchTick = 1));
            AssertChangesHash(sim, "skill", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.SkillId = new ContentId("slash")));
            AssertChangesHash(sim, "level", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.Level = 2));
            AssertChangesHash(sim, "attack share", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.AttackShare = 5));
            AssertChangesHash(sim, "stats", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.SourceStats.Attack = 12));
            AssertChangesHash(sim, "crit", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.Crit = new int2(100, 200)));
            AssertChangesHash(sim, "last step", () => EditProjectile(sim, projectile, (ref Projectile flying) => flying.LastStep = true));
        }

        private delegate void ProjectileEdit(ref Projectile projectile);

        private void EditProjectile(SimTestWorld sim, Entity entity, ProjectileEdit edit)
        {
            var projectile = sim.EntityManager.GetComponentData<Projectile>(entity);
            edit(ref projectile);
            sim.EntityManager.SetComponentData(entity, projectile);
        }

        private delegate void EffectEdit(ref ActiveEffect effect);

        private void EditEffect(SimTestWorld sim, Entity unit, EffectEdit edit)
        {
            var effects = sim.EntityManager.GetBuffer<ActiveEffect>(unit);
            var effect = effects[0];
            edit(ref effect);
            effects[0] = effect;
        }

        private delegate void OrderEdit(ref ManualOrder order);

        private void EditOrder(SimTestWorld sim, Entity character, OrderEdit edit)
        {
            var order = sim.EntityManager.GetComponentData<ManualOrder>(character);
            edit(ref order);
            sim.EntityManager.SetComponentData(character, order);
        }

        private void SetSlot(SimTestWorld sim, Entity character, SkillBarSlot slot)
        {
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(character);
            bar[2] = slot;
        }

        /// <summary>An enemy that can charge counts with its charge, as a character does.</summary>
        [Test]
        public void Hash_ChangesWith_AnEnemysCharge()
        {
            using var sim = new SimTestWorld(new BoarContent().Add(new TestContent().Create()), ticks: 1);
            var boar = sim.SpawnEnemy(BoarContent.Boar, "arena", new float2(5.5f, 5.5f));
            var entities = sim.EntityManager;

            AssertChangesHash(sim, "charging", () => entities.SetComponentEnabled<Charge>(boar, true));
            AssertChangesHash(sim, "charge end", () => entities.SetComponentData(boar, new Charge { EndTick = 5 }));
        }

        /// <summary>A boss's den is made while the game runs, so two runs may differ only in which location stands at an index.</summary>
        [Test]
        public void LocationDefinition_ChangesHash()
        {
            using var sim = new SimTestWorld(ticks: 1);
            using var query = sim.EntityManager.CreateEntityQuery(typeof(Location));
            using var locations = query.ToEntityArray(Allocator.Temp);
            var place = sim.EntityManager.GetComponentData<Location>(locations[0]);

            AssertChangesHash(sim, "definition", () =>
            {
                place.DefinitionId = new ContentId("elsewhere");
                sim.EntityManager.SetComponentData(locations[0], place);
            });
        }

        [Test]
        public void Wallet_ChangesHash()
        {
            using var sim = new SimTestWorld(ticks: 1);

            AssertChangesHash(sim, "gold", () => sim.Gold++);
            AssertChangesHash(sim, "free hires", () => sim.FreeHires++);
            AssertChangesHash(sim, "ever hired", () => sim.HiredCount++);
        }

        private void AssertChangesHash(SimTestWorld sim, string what, Action change)
        {
            var before = new SimStateHasher().Hash(sim);
            change();
            Assert.That(new SimStateHasher().Hash(sim), Is.Not.EqualTo(before), what);
        }

        private Entity FallenBodyOfTwo(SimTestWorld sim)
        {
            var dead = sim.CreateDeadMember();
            var body = sim.EntityManager.GetComponentData<Fallen>(dead).Body;
            Assert.That(sim.EntityManager.Exists(body), Is.True, "precondition: a fell and its body lies");
            return body;
        }
    }
}
