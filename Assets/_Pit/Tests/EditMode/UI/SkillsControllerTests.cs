using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Skills;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine.InputSystem;

namespace Pit.Tests.UI
{
    /// <summary>
    /// The warrior of the tests' content knows Battle cry besides its basic attack, and can learn four more: the Learn
    /// tab's rows, Pack mule, Toughness, Whirlwind and Second wind, until they are learned.
    /// </summary>
    public sealed class SkillsControllerTests
    {
        private const int PackMule = 0;
        private const int Toughness = 1;
        private const int Whirlwind = 2;

        private InventoryStage _stage = null!;

        private SimTestWorld Sim => _stage.Sim;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage();
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void LearnRows_InClassOrder_TitledWithTheName()
        {
            var view = OpenOnLearn(_stage.Hero);

            Assert.That(Shown(view).Select(row => row.Name.text), Is.EqualTo(new[] { "Pack mule", "Toughness", "Whirlwind", "Second wind" }));
            Assert.That(Shown(view).Select(row => row.Slot.IsDraggable), Has.All.False, "a skill to learn doesn't go on the bar");
            Assert.That(Shown(view).Select(row => row.Learn.gameObject.activeSelf), Has.All.True);
            Assert.That(view.Frame.Title.text, Is.EqualTo("Skills: Bran"));
        }

        [Test]
        public void Learn_EnabledOnlyWhenMet_TooltipNamesMissing()
        {
            var view = OpenOnLearn(_stage.Hero);
            var toughness = view.Rows[Toughness];
            var whirlwind = view.Rows[Whirlwind];
            AssertMissing(toughness, "Missing: level 2, 300 gold");
            AssertMissing(whirlwind, "Missing: level 5, Rare spellbook");

            _stage.Panel.Hover(toughness.LearnArea);
            Sim.SetLevel(_stage.Hero, 2);
            _stage.Refresh();
            Assert.That(_stage.Parts.Tooltip.Name.text, Is.EqualTo("Missing: 300 gold"), "under the pointer");
            Sim.Gold = 299;
            _stage.Refresh();
            AssertMissing(toughness, "Missing: 300 gold");

            Sim.Gold = 300;
            Sim.SetLevel(_stage.Hero, 5);
            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            _stage.Refresh();
            Assert.That(toughness.Learn.interactable, Is.True);
            Assert.That(whirlwind.Learn.interactable, Is.True);
            // What the row says instead.
            _stage.Panel.Hover(toughness);
            _stage.Panel.Hover(toughness.LearnArea);
            Assert.That(_stage.Parts.Tooltip.Name.text, Is.EqualTo("Toughness"));
            Assert.That(_stage.Parts.Tooltip.Description.text, Does.EndWith("Level 2\n300 gold"));
            _stage.Panel.Hover(whirlwind);
            Assert.That(default(DrawnText).Of(_stage.Parts.Tooltip.Description), Does.EndWith("Level 5\nRare spellbook (has 1, stash 0)"));

            _stage.Click(whirlwind.Learn);
            Assert.That(_stage.Panel.CharacterOrders.Learned, Is.EqualTo(new[] { (_stage.Hero, new ContentId("whirlwind")) }));
        }

        [Test]
        public void Learn_InLocation_StashBookNotCounted()
        {
            var group = Sim.CreateGroup(_stage.Hero);
            Sim.SetLevel(_stage.Hero, 5);
            Sim.Give(Sim.Stash, "rare_spellbook", 2);
            var view = OpenOnLearn(_stage.Hero);
            var row = view.Rows[Whirlwind];
            Assert.That(row.Book.text + row.BookCount.text, Is.EqualTo("Rare spellbook 0, stash 2"));
            Assert.That(row.Learn.interactable, Is.True, "in the hub");

            Sim.SendGroup(group, "arena");
            _stage.Refresh();
            Assert.That(row.Book.text + row.BookCount.text, Is.EqualTo("Rare spellbook 0"));
            AssertMissing(row, "Missing: Rare spellbook");

            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            _stage.Refresh();
            Assert.That(row.Book.text + row.BookCount.text, Is.EqualTo("Rare spellbook 1"));
            Assert.That(row.Learn.interactable, Is.True, "its own");
        }

        [Test]
        public void Learn_SentOnce_HeldUntilKnownOrTick()
        {
            Sim.Gold = 1000;
            Sim.SetLevel(_stage.Hero, 2);
            var view = OpenOnLearn(_stage.Hero);
            var row = view.Rows[PackMule];
            var other = view.Rows[Toughness];

            _stage.Click(row.Learn);
            _stage.Click(row.Learn);
            _stage.Refresh();
            _stage.Click(row.Learn);
            Assert.That(_stage.Panel.CharacterOrders.Learned, Has.Count.EqualTo(1));
            Assert.That(row.Learn.interactable, Is.False);
            Assert.That(other.Learn.interactable, Is.True, "another skill isn't held");

            // The tick that handled it refused it.
            _stage.Tick();
            Assert.That(row.Learn.interactable, Is.True);
            _stage.Click(row.Learn);
            Assert.That(_stage.Panel.CharacterOrders.Learned, Has.Count.EqualTo(2));

            Sim.Learn(_stage.Hero, "pack_mule");
            _stage.Refresh();
            Assert.That(Shown(view).Select(shown => shown.Name.text), Does.Not.Contain("Pack mule"));
            Assert.That(view.Rows[PackMule].Name.text, Is.EqualTo("Toughness"), "the next moved up");
            Assert.That(view.Rows[PackMule].Learn.interactable, Is.True, "and isn't held");
        }

        [Test]
        public void DeadCharacter_LearnDisabled()
        {
            Sim.Gold = 1000;
            var dead = Sim.CreateDeadMember();

            var view = OpenOnLearn(dead);

            Assert.That(view.Rows[PackMule].Drawn.HasEverything, Is.True, "precondition");
            AssertMissing(view.Rows[PackMule], "A dead character can't learn skills");
        }

        [Test]
        public void GridSlot_Drag_SkillPayload_GoesOn()
        {
            var view = Open(_stage.Hero);
            var slot = view.ActiveGrid.Slots[0];
            var drag = _stage.Parts.Drag;

            _stage.BeginDrag(slot);
            Assert.That(drag.IsOn, Is.True);
            Assert.That((drag.Payload.Kind, drag.Payload.Character, drag.Payload.SkillId), Is.EqualTo((DragKind.Skill, _stage.Hero, new ContentId("battle_cry"))));
            Assert.That(_stage.Parts.IsDragIconShown, Is.True);
            _stage.Refresh();
            Assert.That(drag.IsOn, Is.True, "it goes on");
            _stage.DropOn(slot, view.ActiveGrid);
            Assert.That(drag.IsOn, Is.False);
        }

        [Test]
        public void GridSlot_Drag_PutsActiveSkillOnBar()
        {
            Sim.SetLevel(_stage.Hero, 3);
            Sim.Learn(_stage.Hero, "second_wind");
            var view = Open(_stage.Hero);
            Assert.That(view.ActiveGrid.Skills[1], Is.EqualTo(new ContentId("second_wind")), "precondition");
            var slot = view.ActiveGrid.Slots[1];
            Select(_stage.Hero);
            _stage.Click(_stage.BarView.Lock.Padlock.Control);
            _stage.Refresh();

            _stage.BeginDrag(slot);
            _stage.DropOn(slot, _stage.BarView.Slots[3]);

            Assert.That(_stage.BarOrders.Sent, Is.EqualTo(new[] { new SentSlot(_stage.Hero, 3, new ContentId("second_wind"), default, false) }));
        }

        [Test]
        public void WindowClosed_DragCalledOff()
        {
            var slot = Open(_stage.Hero).ActiveGrid.Slots[0];
            _stage.BeginDrag(slot);

            _stage.Panel.Windows.Toggle(WindowId.Skills, _stage.Hero);
            Assert.That(IsOpen(WindowId.Skills), Is.False, "precondition");
            _stage.Parts.Drag.Sync();

            Assert.That(_stage.Parts.Drag.IsOn, Is.False);
        }

        /// <summary>The skills' and the stats' windows, as the inventory's.</summary>
        [Test]
        public void OpenFromBar_Keys()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            Press(input, Key.K);
            Press(input, Key.T);
            Assert.That(IsOpen(WindowId.Skills) || IsOpen(WindowId.Stats), Is.False, "nobody is selected");
            Assert.That(_stage.BarView.SkillsButton.interactable || _stage.BarView.StatsButton.interactable, Is.False);

            Select(_stage.Hero);
            Press(input, Key.K);
            Press(input, Key.T);
            Assert.That(IsOpen(WindowId.Skills), Is.True);
            Assert.That(IsOpen(WindowId.Stats), Is.True);
            Press(input, Key.T);
            Assert.That(IsOpen(WindowId.Stats), Is.False);
            _stage.Click(_stage.BarView.SkillsButton);
            Assert.That(IsOpen(WindowId.Skills), Is.False);
            _stage.Click(_stage.BarView.StatsButton);
            Assert.That(IsOpen(WindowId.Stats), Is.True);
        }

        [Test]
        public void Reopen_ForAnotherCharacter_ShowsOnlyItsData()
        {
            var other = Sim.Hire("Mira", "warrior");
            Sim.Gold = 500;
            Sim.Learn(_stage.Hero, "pack_mule");
            var hers = OpenOnLearn(_stage.Hero);
            Assert.That(hers.PassiveGrid.Skills, Is.EqualTo(new[] { new ContentId("pack_mule") }), "precondition: known");
            _stage.Panel.Windows.TryCloseFocused();

            var others = Open(other);

            Assert.That(others, Is.SameAs(hers), "the pooled view");
            Assert.That(others.Tab, Is.EqualTo(SkillTab.Active), "on Active again");
            Assert.That(others.Frame.Title.text, Is.EqualTo("Skills: Mira"));
            Assert.That(others.PassiveGrid.Skills, Is.Empty);
            Assert.That(others.Rows[PackMule].Name.text, Is.EqualTo("Pack mule"));
            Assert.That(others.Rows[PackMule].Learn.gameObject.activeSelf, Is.True);
            Assert.That(others.LearnScroll.content.anchoredPosition, Is.EqualTo(UnityEngine.Vector2.zero));
        }

        /// <summary>Only the newest opening's controller hears Learn: one order, for its character.</summary>
        [Test]
        public void Reopen_ButtonClickSendsOnce()
        {
            var other = Sim.Hire("Mira", "warrior");
            Sim.Gold = 300;
            Sim.SetLevel(other, 2);
            OpenOnLearn(_stage.Hero);
            _stage.Panel.Windows.TryCloseFocused();
            var view = OpenOnLearn(other);

            _stage.Click(view.Rows[Toughness].Learn);

            Assert.That(_stage.Panel.CharacterOrders.Learned, Is.EqualTo(new[] { (other, new ContentId("toughness")) }));
        }

        private void AssertMissing(SkillRowView row, string missing)
        {
            Assert.That(row.Learn.interactable, Is.False);
            _stage.Panel.Hover(row.LearnArea);
            Assert.That(_stage.Parts.Tooltip.Name.text, Is.EqualTo(missing));
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.True);
            _stage.Panel.Leave(row.LearnArea);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.False);
        }

        private SkillsView Open(Entity character)
        {
            return _stage.Panel.Open<SkillsView>(WindowId.Skills, character);
        }

        private SkillsView OpenOnLearn(Entity character)
        {
            var view = Open(character);
            _stage.Click(view.Tabs[(int)SkillTab.Learn]);
            return view;
        }

        private SkillRowView[] Shown(SkillsView view)
        {
            return view.Rows.Where(row => row.gameObject.activeSelf).ToArray();
        }

        private void Press(EditModeInput input, Key key)
        {
            input.Press(key);
            _stage.Loop.LateTick();
            input.Release();
            _stage.Refresh();
        }

        private void Select(Entity character)
        {
            _stage.Refresh();
            Assert.That(_stage.Panel.Selection.TrySelect(character), Is.True);
            _stage.Refresh();
        }

        private bool IsOpen(WindowId id)
        {
            return _stage.Panel.Windows.IsOpen(id, _stage.Hero);
        }
    }
}
