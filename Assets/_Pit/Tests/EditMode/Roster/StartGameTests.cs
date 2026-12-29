using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Roster
{
    /// <summary>A new game's first character: made, grouped and watched in one tick, in the start location on the next.</summary>
    public sealed class StartGameTests
    {
        private const string Outpost = "outpost";

        [Test]
        public void OneTick_CharacterGroupAndWatch()
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 1, startLocation: "arena");

            var hero = sim.StartGame("Bran", "warrior");

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(hero, Is.Not.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetComponentData<Control>(hero).Mode, Is.EqualTo(ControlMode.Manual));
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            Assert.That(sim.EntityManager.GetBuffer<GroupMemberEntry>(group).AsNativeArray().Select(entry => entry.Character), Is.EqualTo(new[] { hero }));
            Assert.That(sim.EntityManager.GetComponentData<GroupName>(group).Value.ToString(), Is.EqualTo("Group 1"));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null), "on its way");
            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(group));
        }

        /// <summary>The shipped game: every starter class stands at the entry of the outpost with the full health its gear gives.</summary>
        [Test]
        public void NextTick_InTheOutpostAtFullHealth([Values("warrior", "archer", "elemental_mage")] string classKey)
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false, ticks: 1, startLocation: Outpost);
            var hero = sim.StartGame("Bran", classKey);

            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.Empty);
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation(Outpost)));
            var stats = sim.EntityManager.GetComponentData<FinalStats>(hero).Value;
            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(stats.MaxHp));
            Assert.That(sim.EntityManager.GetComponentData<Mana>(hero).Current, Is.EqualTo(stats.MaxMana));
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            var entry = content.Locations[content.FindLocation(new ContentId(Outpost))].EntryPosition;
            Assert.That(math.distance(sim.LocalPosition(hero), entry), Is.LessThan(0.01f));
        }

        /// <summary>What the player chose is what comes: the look, the trimmed name and the class's starting gear.</summary>
        [Test]
        public void LookNameAndGear_AsChosen()
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false, ticks: 1, startLocation: Outpost);
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            var look = content.Appearance.Default;
            look.Body = BodyType.Female;
            look.Hair = content.Appearance.FirstHairstyle(BodyType.Female);

            sim.Queue(new StartGameRequest { Name = "  Mira ", ClassId = new ContentId("archer"), Look = look });
            sim.Tick();

            var hero = sim.FindCharacter("Mira");
            Assert.That(sim.EntityManager.GetComponentData<Appearance>(hero), Is.EqualTo(look));
            var worn = sim.EntityManager.GetBuffer<EquipmentSlot>(hero).AsNativeArray().Count(slot => !slot.IsEmpty);
            Assert.That(worn, Is.EqualTo(content.Classes[content.FindClass(new ContentId("archer"))].StartingGear.Length).And.GreaterThan(0));
        }

        [Test]
        public void SecondRequest_Refused()
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 1, startLocation: "arena");
            sim.StartGame("Bran", "warrior");

            var second = sim.StartGame("Mira", "warrior");

            Assert.That(second, Is.EqualTo(Entity.Null));
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { RosterRefusals.GameBegun }));
        }

        /// <summary>The same one begins the game whatever the order the requests were made in.</summary>
        [Test]
        public void TwoInOneTick_FirstByName_OtherRefused([Values] bool isReversed)
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 1, startLocation: "arena");
            var look = sim.GetSingleton<ContentDatabase>().Blob.Value.Appearance.Default;
            foreach (string name in isReversed ? new[] { "Mira", "Bran" } : new[] { "Bran", "Mira" })
            {
                sim.Queue(new StartGameRequest { Name = name, ClassId = new ContentId("warrior"), Look = look });
            }

            sim.Tick();

            Assert.That(sim.CountEntitiesWith<Character>(), Is.EqualTo(1));
            Assert.That(sim.FindCharacter("Bran"), Is.Not.EqualTo(Entity.Null));
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { RosterRefusals.GameBegun }));
        }

        /// <summary>HireRule's refusals; nothing is made.</summary>
        [TestCase(" ", "warrior", RosterRefusals.NoName)]
        [TestCase("Bran", "nobody", RosterRefusals.UnknownClass)]
        [TestCase("Bran", "cleric", RosterRefusals.NotStarter)]
        public void RefusedByTheHireRule(string name, string classKey, string reason)
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 1, startLocation: "arena");

            sim.StartGame(name, classKey);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { reason }));
            Assert.That((sim.CountEntitiesWith<Character>(), sim.CountEntitiesWith<Group>()), Is.EqualTo((0, 0)));
        }

        [Test]
        public void UnknownLook_Refused()
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 1, startLocation: "arena");

            sim.Queue(new StartGameRequest { Name = "Bran", ClassId = new ContentId("warrior"), Look = new Appearance { Hair = new ContentId("no_such_hair") } });
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { RosterRefusals.UnknownLook }));
            Assert.That(sim.CountEntitiesWith<Character>(), Is.Zero);
        }

        /// <summary>The first character is free, the next hire is not.</summary>
        [Test]
        public void TakesNoGold()
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 1, startLocation: "arena");
            var economy = sim.GetSingleton<EconomyRules>();
            economy.HireCost = 1000;
            sim.SetSingleton(economy);
            sim.Gold = 70;

            sim.StartGame("Bran", "warrior");

            Assert.That(sim.CountEntitiesWith<Character>(), Is.EqualTo(1));
            Assert.That(sim.Gold, Is.EqualTo(70));
        }

        /// <summary>Content without a start location: the group is made and watched, and stays in the hub.</summary>
        [Test]
        public void NoStartLocation_GroupStaysInTheHub()
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 1);
            var hero = sim.StartGame("Bran", "warrior");

            sim.Tick(2);

            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(group));
            Assert.That(sim.RejectionReasons(), Is.Empty);
        }
    }
}
