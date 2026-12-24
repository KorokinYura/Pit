using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Skills;
using Unity.Entities;

namespace Pit.Tests.UI
{
    /// <summary>
    /// The skills window's rows of a warrior on the levelled test content (LevelledContent): it knows Battle cry (3 levels;
    /// level 2 needs a character level 2 and 100 gold, level 3 a level 4 and 300 gold) and can learn Pack mule, Toughness
    /// (2 levels), Whirlwind and Second wind (2 levels).
    /// </summary>
    public sealed class SkillsReaderTests
    {
        private InventoryStage _stage = null!;
        private EntityQuery _content;
        private SkillsReader _reader = null!;

        private SimTestWorld Sim => _stage.Sim;

        [SetUp]
        public void SetUp()
        {
            var content = new LevelledContent().Create();
            var cry = content.Skills.Find(skill => skill.Key == "battle_cry");
            (cry.ManaCost, cry.Raises[0].ManaCost, cry.Raises[1].ManaCost) = (12, 13, 14);
            _stage = new InventoryStage(content: content);
            try
            {
                _content = Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
                _reader = new SkillsReader(Sim.World, _stage.Panel.Roster, new StashCounts(Sim.World), _stage.Panel.Assets, _content, _stage.Hero);
            }
            catch
            {
                // NUnit runs no TearDown after a SetUp that threw.
                TearDown();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        /// <summary>A known skill below its maximum carries its next level's needs; at its maximum it is no longer raisable.</summary>
        [Test]
        public void Learn_ListsNextLevelOfKnownSkills()
        {
            Sim.Gold = 150;
            var cry = Read(Id("battle_cry"));
            Assert.That(cry.IsKnown && cry.IsRaisable, Is.True);
            Assert.That(cry.IsLearnable, Is.False);
            Assert.That((cry.Level, cry.Gold, cry.Book.IsNone), Is.EqualTo((2, 100, true)), "level 2's needs");
            Assert.That((cry.HasLevel, cry.HasGold, cry.HasBook, cry.HasEverything), Is.EqualTo((false, true, true, false)));

            Sim.SetLevel(_stage.Hero, 2);
            Assert.That(Read(Id("battle_cry")).HasEverything, Is.True);

            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 2);
            cry = Read(Id("battle_cry"));
            Assert.That((cry.Level, cry.Gold, cry.HasLevel, cry.HasGold), Is.EqualTo((4, 300, false, false)), "level 3's needs");

            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 3);
            cry = Read(Id("battle_cry"));
            Assert.That(cry.IsRaisable, Is.False, "at its maximum");
            Assert.That((cry.Level, cry.Gold, cry.HasEverything), Is.EqualTo((0, 0, false)));

            var toughness = Read(Id("toughness"));
            Assert.That((toughness.IsLearnable, toughness.IsRaisable, toughness.Level), Is.EqualTo((true, false, 2)), "not known: learning's needs");
            Sim.Gold = 300;
            Sim.Learn(_stage.Hero, "toughness");
            toughness = Read(Id("toughness"));
            Assert.That((toughness.IsLearnable, toughness.IsRaisable, toughness.Level, toughness.Gold), Is.EqualTo((false, true, 3, 200)), "learned: its next level's");
        }

        [Test]
        public void KnownRow_HasLevelAndMax()
        {
            Sim.Gold = 500;
            Sim.Learn(_stage.Hero, "pack_mule");
            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 2);

            var cry = Read(Id("battle_cry"));
            var mule = Read(Id("pack_mule"));
            var whirlwind = Read(Id("whirlwind"));

            Assert.That((cry.SkillLevel, cry.MaxLevel), Is.EqualTo((2, 3)));
            Assert.That((mule.SkillLevel, mule.MaxLevel, mule.IsRaisable), Is.EqualTo((1, 1, false)));
            Assert.That((whirlwind.IsKnown, whirlwind.SkillLevel), Is.EqualTo((false, 0)), "not known: no level");

            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 7);
            Assert.That(Read(Id("battle_cry")).SkillLevel, Is.EqualTo(3), "a level the skill no longer has reads as its maximum");
        }

        /// <summary>
        /// A known skill that costs more mana than the character has, at the level it is known at, can't be used: the window
        /// dims it as the bar does. A fallen character has no mana.
        /// </summary>
        [Test]
        public void SkillsWindow_NoMana_Dimmed()
        {
            Assert.That(Read(Id("battle_cry")).CanBeUsed, Is.True, "in the hub: full mana");

            Sim.SendGroup(Sim.CreateGroup(_stage.Hero), "arena");
            Sim.SetMana(_stage.Hero, 12);
            Assert.That(Read(Id("battle_cry")).CanBeUsed, Is.True, "exactly the cost");

            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 2);
            Assert.That(Read(Id("battle_cry")).CanBeUsed, Is.False, "level 2 costs one more");

            Sim.SetMana(_stage.Hero, 13);
            Assert.That(Read(Id("battle_cry")).CanBeUsed, Is.True);

            Sim.RequestDamage(_stage.Hero, 100000);
            Sim.Tick();
            Assert.That(Sim.EntityManager.IsComponentEnabled<Fallen>(_stage.Hero), Is.True, "precondition: fallen");
            Assert.That(Read(Id("battle_cry")).CanBeUsed, Is.False, "fallen");
        }

        /// <summary>The row tells mana, which comes back, from a requirement, as the bar's slot does: the tooltip's cost line reads it.</summary>
        [Test]
        public void KnownRow_Availability_LacksManaOnlyWhenNothingElseIsMissing()
        {
            Sim.Gold = 500;
            Sim.Learn(_stage.Hero, "pack_mule");
            Sim.SendGroup(Sim.CreateGroup(_stage.Hero), "arena");
            Sim.SetMana(_stage.Hero, 11);
            Assert.That(Read(Id("battle_cry")).Availability, Is.EqualTo(SkillAvailability.LacksMana));
            Assert.That(Read(Id("pack_mule")).Availability, Is.EqualTo(SkillAvailability.Usable), "it costs nothing");

            Sim.SetMana(_stage.Hero, 12);
            Assert.That(Read(Id("battle_cry")).Availability, Is.EqualTo(SkillAvailability.Usable));
            Assert.That(Read(Id("whirlwind")).Availability, Is.EqualTo(SkillAvailability.Blocked), "not known");
        }

        /// <summary>
        /// Skills a character knows though its class no longer teaches them (Plan 07: an old archer's Arcane arrow) come after the
        /// class's own, in the order learned, as known rows; the simulation takes the raise the row offers.
        /// </summary>
        [Test]
        public void KnownSkillOffClassList_Listed_CanBeRaised()
        {
            var cleric = Sim.Hire("Mira", "cleric");
            Sim.SetKnownLevel(cleric, "toughness", 1);
            Sim.SetKnownLevel(cleric, "pack_mule", 1);
            Sim.SetLevel(cleric, 3);
            Sim.Gold = 200;
            var reader = new SkillsReader(Sim.World, _stage.Panel.Roster, new StashCounts(Sim.World), _stage.Panel.Assets, _content, cleric);

            _stage.Refresh();
            reader.Read();

            var rows = reader.Snapshot.Value.Rows;
            Assert.That(rows.Select(row => (row.Skill, row.IsKnown)), Is.EqualTo(new[] { (Id("battle_cry"), true), (Id("second_wind"), false), (Id("toughness"), true), (Id("pack_mule"), true) }));
            Assert.That((rows[2].SkillLevel, rows[2].MaxLevel, rows[2].IsRaisable, rows[2].HasEverything), Is.EqualTo((1, 2, true, true)));

            Sim.Raise(cleric, "toughness");
            _stage.Refresh();
            reader.Read();
            Assert.That((Sim.KnownLevel(cleric, "toughness"), rows[2].SkillLevel, rows[2].IsRaisable), Is.EqualTo((2, 2, false)));
        }

        /// <summary>The world changes only in ticks, so a frame without one walks nothing.</summary>
        [Test]
        public void NoNewTick_SkipsWalk()
        {
            Assert.That(Read(Id("battle_cry")).SkillLevel, Is.EqualTo(1), "precondition");
            uint version = _reader.Snapshot.Version;

            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 2);
            Assert.That(ReadOnRealTicks(Id("battle_cry")).SkillLevel, Is.EqualTo(1), "not shown until the next tick");
            Assert.That(_reader.Snapshot.Version, Is.EqualTo(version));
        }

        [Test]
        public void NewTick_Reads()
        {
            Read(Id("battle_cry"));

            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 2);
            Sim.Tick();

            Assert.That(ReadOnRealTicks(Id("battle_cry")).SkillLevel, Is.EqualTo(2));
        }

        /// <summary>A save made at the tick number shown last: the load must not wait for the next tick.</summary>
        [Test]
        public void AfterLoad_SameTickNumber_Reads()
        {
            Read(Id("battle_cry"));

            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 2);
            _stage.Panel.Load.Finish(false, true);

            Assert.That(ReadOnRealTicks(Id("battle_cry")).SkillLevel, Is.EqualTo(2), "the loaded state on the next frame");
        }

        /// <summary>Review Focus 2: in a paused game too, a window shows its character at its first read.</summary>
        [Test]
        public void FirstReadBetweenTicks_ReadsAtOnce()
        {
            _stage.Refresh();
            var row = ReadOnRealTicks(Id("battle_cry"));

            Assert.That(_stage.Panel.Roster.HasWalked, Is.False, "precondition: between ticks");
            Assert.That(row.SkillLevel, Is.EqualTo(1));
            Assert.That(_reader.Snapshot.Value.Name.ToString(), Is.EqualTo("Bran"));
        }

        /// <summary>What was owed while the baked content was missing is read when it is back.</summary>
        [Test]
        public void ContentBack_NoNewTick_Reads()
        {
            Read(Id("battle_cry"));
            var content = _content.GetSingletonEntity();
            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 2);
            Sim.EntityManager.SetEnabled(content, false);
            _stage.Panel.ReadRosterOnNewTick();
            _reader.Read();
            Assert.That(_reader.Snapshot.Value.Rows.Single(row => row.Skill == Id("battle_cry")).SkillLevel, Is.EqualTo(1), "precondition: kept");

            Sim.EntityManager.SetEnabled(content, true);

            Assert.That(ReadOnRealTicks(Id("battle_cry")).SkillLevel, Is.EqualTo(2));
        }

        /// <summary>A frame as in the game: a new tick only if the simulation ticked since the last one.</summary>
        private SkillRow ReadOnRealTicks(ContentId skill)
        {
            _stage.Panel.RefreshOnRealTicks();
            _reader.Read();
            return _reader.Snapshot.Value.Rows.Single(row => row.Skill == skill);
        }

        private SkillRow Read(ContentId skill)
        {
            _stage.Refresh();
            _reader.Read();
            return _reader.Snapshot.Value.Rows.Single(row => row.Skill == skill);
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
