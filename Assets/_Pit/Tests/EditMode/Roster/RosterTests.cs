using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Tests.Roster
{
    public sealed class RosterTests
    {
        [Test]
        public void Hire_CreatesLevelOneCharacterInPool()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Assert.That(sim.EntityManager.GetComponentData<Character>(hero).Level, Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(hero).Group, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(hero).Length, Is.EqualTo(20));
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            Assert.That(bar.Length, Is.EqualTo(30));
            Assert.That(bar[0].SkillId, Is.EqualTo(new ContentId("battle_cry")));
            Assert.That(bar[0].IsLooped, Is.True);
            Assert.That(bar[1].SkillId.IsNone, Is.True);
        }

        /// <summary>Paid for or free (the training's companion), and whatever its class's auto-attack starts as.</summary>
        [Test]
        public void Hire_StartsUnderManualControl([Values("warrior", "archer", "elemental_mage", "healer")] string classKey, [Values] bool isFree)
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false);
            sim.Hire("first", "warrior");
            (sim.FreeHires, sim.Gold) = (isFree ? 1 : 0, isFree ? 0 : 1_000_000);

            sim.Queue(new HireCharacterRequest { Name = "a", ClassId = new ContentId(classKey) });
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<Control>(sim.FindCharacter("a")).Mode, Is.EqualTo(ControlMode.Manual));
        }

        [Test]
        public void Hire_WearsClassStartingGear()
        {
            using var sim = new SimTestWorld(WarriorStartingIn("cloth_armor"));
            sim.Hire("first", "warrior");
            var economy = sim.GetSingleton<EconomyRules>();
            economy.HireCost = 1000;
            sim.SetSingleton(economy);
            sim.Gold = 100000;
            long cost = economy.CalculateHireCost(1, 0);
            Assert.That(cost, Is.GreaterThan(0), "precondition: the second hire is paid");
            var hero = sim.Hire("second", "warrior");

            Assert.That(sim.Gold, Is.EqualTo(100000 - cost), "only the hire is paid; the gear is free");
            var armor = sim.EntityManager.GetBuffer<EquipmentSlot>(hero)[default(EquipmentLayout).SlotOf(EquipmentSlotKind.Armor)];
            Assert.That(armor.ItemId, Is.EqualTo(new ContentId("cloth_armor")));
            Assert.That(armor.Instance, Is.EqualTo(Entity.Null), "a fresh copy: enhancement 0, like a bought item");
            var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(hero);
            Assert.That(Enumerable.Range(0, equipment.Length).Count(slot => !equipment[slot].IsEmpty), Is.EqualTo(1), "nothing else is worn");
            // Hire ran one tick: the armor's modifiers count from the tick of the hire.
            var stats = sim.EntityManager.StatsInPoints(hero);
            Assert.That((stats.Defense, stats.MaxHp), Is.EqualTo((301, 105)), "the armor's modifiers count from the hire");
        }

        [Test]
        public void NewGame_FirstCharacter_WearsStartingGear()
        {
            using var sim = new SimTestWorld(WarriorStartingIn("cloth_armor"));
            var hero = sim.Hire("first", "warrior");

            var armor = sim.EntityManager.GetBuffer<EquipmentSlot>(hero)[default(EquipmentLayout).SlotOf(EquipmentSlotKind.Armor)];
            Assert.That(armor.ItemId, Is.EqualTo(new ContentId("cloth_armor")));
            Assert.That(sim.EntityManager.StatsInPoints(hero).Defense, Is.EqualTo(301));
        }

        [Test]
        public void StartingGear_NotFromGold()
        {
            using var sim = new SimTestWorld(WarriorStartingIn("cloth_armor"));
            // The wallet and the stash exist from the first tick.
            sim.Tick();
            long gold = sim.Gold;
            var hero = sim.Hire("first", "warrior");

            Assert.That(sim.Gold, Is.EqualTo(gold), "the first hire is free and the gear costs nothing");
            var inventory = sim.EntityManager.GetBuffer<InventorySlot>(hero);
            Assert.That(Enumerable.Range(0, inventory.Length).All(slot => inventory[slot].Count == 0), Is.True, "nothing goes to the inventory");
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.Zero, "nothing goes to the stash");
        }

        [Test]
        public void Hire_ClassWithoutStartingGear_WearsNothing()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(hero);
            Assert.That(Enumerable.Range(0, equipment.Length).All(slot => equipment[slot].IsEmpty), Is.True);
        }

        [Test]
        public void Hire_UnknownClass_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "wizard");
            Assert.That(hero, Is.EqualTo(Entity.Null));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo(RosterRefusals.UnknownClass));
        }

        /// <summary>Decision 48: a hire needs a name; the name is checked first, so an unknown class says the name's words.</summary>
        [TestCase("")]
        [TestCase("   ")]
        public void Hire_EmptyOrSpacesName_Refused_BeforeTheOtherChecks(string name)
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            long gold = sim.Gold;

            sim.Queue(new HireCharacterRequest { Name = name, ClassId = new ContentId("wizard") });
            sim.Tick();

            Assert.That(sim.CountEntitiesWith<Character>(), Is.EqualTo(0));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo(RosterRefusals.NoName));
            Assert.That(sim.Gold, Is.EqualTo(gold));

            Assert.That(sim.Hire(name, "warrior"), Is.EqualTo(Entity.Null), "a known class does not let it through");
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo(RosterRefusals.NoName));
        }

        /// <summary>The name is kept without the spaces around it.</summary>
        [Test]
        public void Hire_NameWithSpaces_KeptTrimmed()
        {
            using var sim = new SimTestWorld();

            sim.Hire("  Ann ", "warrior");

            var hero = sim.FindCharacter("Ann");
            Assert.That(hero, Is.Not.EqualTo(Entity.Null));
        }

        /// <summary>Two hires in one tick: the second is checked with the gold the first spent and is refused.</summary>
        [Test]
        public void Hire_TwoSameTick_SecondRefusedOnGoldTheFirstSpent()
        {
            using var sim = new SimTestWorld();
            var economy = sim.GetSingleton<EconomyRules>();
            economy.HireCost = 1000;
            economy.FreeHires = 1;
            sim.SetSingleton(economy);
            sim.Hire("a", "warrior");
            sim.Gold = 1500;
            var look = new Appearance { Body = BodyType.Female, Hair = new ContentId("hair_tail"), Skin = new ContentId("skin_dark") };

            sim.Queue(new HireCharacterRequest { Name = "c", ClassId = new ContentId("warrior") });
            sim.Queue(new HireCharacterRequest { Name = "b", ClassId = new ContentId("warrior"), IsLookChosen = true, Look = look });
            sim.Tick();

            Assert.That(sim.FindCharacter("b"), Is.Not.EqualTo(Entity.Null), "first by name");
            Assert.That(sim.EntityManager.GetComponentData<Appearance>(sim.FindCharacter("b")), Is.EqualTo(look));
            Assert.That(sim.FindCharacter("c"), Is.EqualTo(Entity.Null));
            Assert.That(sim.Gold, Is.EqualTo(500));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo(RosterRefusals.NoGold));
        }

        [Test]
        public void ActiveLimit_Enforced()
        {
            using var sim = new SimTestWorld();
            var heroes = Enumerable.Range(0, 5).Select(i => sim.Hire($"c{i}", "warrior")).ToArray();
            sim.CreateGroup(heroes.Take(3).ToArray());
            var rejected = sim.CreateGroup(heroes.Skip(3).ToArray());
            Assert.That(rejected, Is.EqualTo(Entity.Null));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        [Test]
        public void CharacterInTwoGroups_Rejected()
        {
            using var sim = new SimTestWorld();
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var first = sim.CreateGroup(a);
            var second = sim.CreateGroup(a, b);
            Assert.That(first, Is.Not.EqualTo(Entity.Null));
            Assert.That(second, Is.EqualTo(Entity.Null));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(b).Group, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void SendGroup_PlacesMembersNearEntryWithFullHp()
        {
            using var sim = new SimTestWorld();
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var group = sim.CreateGroup(a, b);
            sim.SendGroup(group, "arena");
            AssertNear(sim.LocalPosition(a), new float2(1.5f, 1.5f));
            AssertNear(sim.LocalPosition(b), new float2(0.7f, 1.5f));
            Assert.That(sim.EntityManager.HealthOf(a), Is.EqualTo(100));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
            Assert.That(sim.EntityManager.GetSharedComponent<LocationId>(a).Index, Is.EqualTo(2));
            Assert.That(sim.EntityManager.HasComponent<PhysicsVelocity>(a), Is.True);
            Assert.That(sim.EntityManager.IsComponentEnabled<Dead>(a), Is.False);
        }

        [Test]
        public void SendGroup_SpotOnWall_TakesNextFormationSpot()
        {
            var content = new TestContent().Create();
            content.Locations.Find(l => l.Key == "arena").BlockedCells.Add(new int2(0, 1));
            using var sim = new SimTestWorld(content);
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var group = sim.CreateGroup(a, b);
            sim.SendGroup(group, "arena");
            // Spot 1 (0.7, 1.5) is on the wall, so b takes spot 2 below the entry.
            AssertNear(sim.LocalPosition(b), new float2(1.5f, 0.7f));
        }

        [Test]
        public void Recall_RemovesUnitsKeepsGroup()
        {
            using var sim = new SimTestWorld();
            var a = sim.Hire("a", "warrior");
            var group = sim.CreateGroup(a);
            sim.SendGroup(group, "arena");
            sim.Recall(group);
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(a), Is.False);
            Assert.That(sim.EntityManager.HasComponent<LocationId>(a), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetBuffer<GroupMemberEntry>(group).Length, Is.EqualTo(1));
        }

        [Test]
        public void Recall_DropsEffectModifiersKeepsPermanentOnes()
        {
            using var sim = new SimTestWorld();
            var a = sim.Hire("a", "warrior");
            var group = sim.CreateGroup(a);
            sim.SendGroup(group, "arena");
            var modifiers = sim.EntityManager.GetBuffer<StatModifier>(a);
            modifiers.Add(new StatModifier { Stat = StatType.Attack, Flat = 5 });
            modifiers.Add(new StatModifier { Stat = StatType.Attack, Percent = 20, SourceEffectId = new ContentId("battle_cry_fx") });
            sim.Recall(group);
            modifiers = sim.EntityManager.GetBuffer<StatModifier>(a);
            Assert.That(modifiers.Length, Is.EqualTo(1));
            Assert.That(modifiers[0].Flat, Is.EqualTo(5));
            Assert.That(sim.EntityManager.StatsInPoints(a).Attack, Is.EqualTo(17));
        }

        [Test]
        public void SendGroupAlreadyInLocation_Rejected()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            sim.SendGroup(group, "arena");
            sim.SendGroup(group, "field");
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
        }

        [Test]
        public void SendGroup_Empty_Rejected()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            sim.EntityManager.GetBuffer<GroupMemberEntry>(group).Clear();
            sim.SendGroup(group, "arena");
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void SendGroup_UnknownLocation_Rejected()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            sim.SendGroup(group, "moon");
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void Disband_InLocation_Rejected()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            sim.SendGroup(group, "arena");
            sim.Disband(group);
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.Exists(group), Is.True);
        }

        [Test]
        public void Disband_InHub_ReturnsMembersToPool()
        {
            using var sim = new SimTestWorld();
            var a = sim.Hire("a", "warrior");
            var group = sim.CreateGroup(a);
            sim.Disband(group);
            Assert.That(sim.EntityManager.Exists(group), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(a).Group, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void Disband_WatchedGroup_SwitchesToHubView()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            sim.Observe(group);

            sim.Disband(group);

            Assert.That(sim.EntityManager.Exists(group), Is.False);
            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(Entity.Null));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
        }

        [Test]
        public void Disband_OtherGroup_KeepsTheWatchedOne()
        {
            using var sim = new SimTestWorld();
            var watched = sim.CreateGroup(sim.Hire("a", "warrior"));
            var other = sim.CreateGroup(sim.Hire("b", "warrior"));
            sim.Observe(watched);

            sim.Disband(other);

            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(watched));
        }

        [Test]
        public void Observe_SetsObservedGroup()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            sim.Observe(group);
            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(group));
            sim.Observe(Entity.Null);
            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void XpCurve()
        {
            var rules = new TestConfig().CreateLevelingRules();
            Assert.That(rules.CalculateXpToNextLevel(1), Is.EqualTo(100));
            Assert.That(rules.CalculateXpToNextLevel(2), Is.EqualTo(300));
        }

        [Test]
        public void BaseStats_GrowWithLevel()
        {
            var warrior = new TestContent().Create().Classes.Find(c => c.Key == "warrior");
            var stats = new TestConfig().CreateLevelingRules().CalculateBaseStats(warrior.BaseStats, warrior.GrowthPerLevel, 3);
            Assert.That((stats.MaxHp, stats.MaxMana), Is.EqualTo((120, 110)));
            Assert.That((stats.Attack, stats.Defense), Is.EqualTo((12, 300)), "StatRules raises them by the level");
        }

        [Test]
        public void ReenterLocation_SendsHubGroupOnTheNextTick()
        {
            using var sim = new SimTestWorld();
            var a = sim.Hire("a", "warrior");
            var group = sim.CreateGroup(a);
            sim.EntityManager.AddComponentData(group, new ReenterLocation { LocationId = new ContentId("arena") });

            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.HasComponent<ReenterLocation>(group), Is.False);

            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
            AssertNear(sim.LocalPosition(a), new float2(1.5f, 1.5f));
        }

        [Test]
        public void ReenterLocation_GroupAlreadySent_Dropped()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            sim.EntityManager.AddComponentData(group, new ReenterLocation { LocationId = new ContentId("field") });

            sim.SendGroup(group, "arena");
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
            Assert.That(sim.EntityManager.HasComponent<ReenterLocation>(group), Is.False);
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
        }

        /// <summary>The test content with the warrior starting in the given gear.</summary>
        private ContentDefinitions WarriorStartingIn(params string[] gear)
        {
            var content = new TestContent().Create();
            content.Classes.Find(characterClass => characterClass.Key == "warrior").StartingGear.AddRange(gear);
            return content;
        }

        private void AssertNear(float2 actual, float2 expected)
        {
            // Positions are stored in world space far from the origin, so local coordinates lose a few float bits.
            Assert.That(math.distance(actual, expected), Is.LessThan(1e-3f), $"expected {expected}, got {actual}");
        }
    }
}
