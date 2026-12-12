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
    /// <summary>The warrior of the tests' content knows Battle cry besides its basic attack, and can learn four more.</summary>
    public sealed class SkillsControllerTests
    {
        private const int BattleCry = 0;
        private const int PackMule = 1;
        private const int Toughness = 2;
        private const int Whirlwind = 3;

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
        public void Rows_StartingThenLearnable_InClassOrder_NoBasicAttack()
        {
            var view = Open(_stage.Hero);

            Assert.That(Shown(view).Select(row => row.Name.text), Is.EqualTo(new[] { "Battle cry", "Pack mule", "Toughness", "Whirlwind", "Second wind" }));
            Assert.That(view.Rows[BattleCry].State.text, Is.EqualTo("Known"));
            Assert.That(Shown(view).Select(row => row.State.gameObject.activeSelf), Is.EqualTo(new[] { true, false, false, false, false }));
            Assert.That(Shown(view).Select(row => row.Learn.gameObject.activeSelf), Is.EqualTo(new[] { false, true, true, true, true }));
            Assert.That(view.Frame.Title.text, Is.EqualTo("Skills: Bran"));

            Sim.Gold = 500;
            Sim.Learn(_stage.Hero, "pack_mule");
            _stage.Refresh();
            Assert.That(Shown(view).Select(row => row.Name.text).ElementAt(PackMule), Is.EqualTo("Pack mule"), "it keeps its place");
            Assert.That(view.Rows[PackMule].State.text, Is.EqualTo("Passive"));
            Assert.That(view.Rows[PackMule].Learn.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void Learn_EnabledOnlyWhenMet_TooltipNamesMissing()
        {
            var view = Open(_stage.Hero);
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
            Assert.That(_stage.Parts.Tooltip.Description.text, Does.EndWith("Level 5\nRare spellbook (has 1, stash 0)"));

            _stage.Click(whirlwind.Learn);
            Assert.That(_stage.Panel.CharacterOrders.Learned, Is.EqualTo(new[] { (_stage.Hero, new ContentId("whirlwind")) }));
        }

        [Test]
        public void Learn_InLocation_StashBookNotCounted()
        {
            var group = Sim.CreateGroup(_stage.Hero);
            Sim.SetLevel(_stage.Hero, 5);
            Sim.Give(Sim.Stash, "rare_spellbook", 2);
            var view = Open(_stage.Hero);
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
            var row = Open(_stage.Hero).Rows[PackMule];
            var other = Open(_stage.Hero).Rows[Toughness];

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
            Assert.That(row.Learn.gameObject.activeSelf, Is.False);
            Assert.That(row.State.text, Is.EqualTo("Passive"));
        }

        [Test]
        public void DeadCharacter_LearnDisabled()
        {
            Sim.Gold = 1000;
            var dead = Sim.CreateDeadMember();

            var view = Open(dead);

            Assert.That(view.Rows[PackMule].Drawn.HasEverything, Is.True, "precondition");
            AssertMissing(view.Rows[PackMule], "A dead character can't learn skills");
        }

        [Test]
        public void DragKnownActive_SkillPayload_PassiveNotDraggable()
        {
            Sim.Gold = 500;
            Sim.Learn(_stage.Hero, "pack_mule");
            var view = Open(_stage.Hero);
            var drag = _stage.Parts.Drag;

            _stage.BeginDrag(view.Rows[BattleCry].Slot);
            Assert.That(drag.IsOn, Is.True);
            Assert.That((drag.Payload.Kind, drag.Payload.Character, drag.Payload.SkillId), Is.EqualTo((DragKind.Skill, _stage.Hero, new ContentId("battle_cry"))));
            Assert.That(_stage.Parts.IsDragIconShown, Is.True);
            _stage.Refresh();
            Assert.That(drag.IsOn, Is.True, "it goes on");
            _stage.DropOn(view.Rows[BattleCry].Slot, view.Rows[PackMule]);
            Assert.That(drag.IsOn, Is.False);

            _stage.BeginDrag(view.Rows[PackMule].Slot);
            Assert.That(drag.IsOn, Is.False, "a passive");
            _stage.BeginDrag(view.Rows[Whirlwind].Slot);
            Assert.That(drag.IsOn, Is.False, "not known");
        }

        [Test]
        public void SkillDraggedOntoTheBar_TakesTheSlot()
        {
            Sim.SetLevel(_stage.Hero, 3);
            Sim.Learn(_stage.Hero, "second_wind");
            var row = Open(_stage.Hero).Rows[4];
            Select(_stage.Hero);
            _stage.Click(_stage.BarView.Lock.Padlock.Control);
            _stage.Refresh();

            _stage.BeginDrag(row.Slot);
            _stage.DropOn(row.Slot, _stage.BarView.Slots[3]);

            Assert.That(_stage.BarOrders.Sent, Is.EqualTo(new[] { new SentSlot(_stage.Hero, 3, new ContentId("second_wind"), default, false) }));
        }

        [Test]
        public void WindowClosed_DragCalledOff()
        {
            var row = Open(_stage.Hero).Rows[BattleCry];
            _stage.BeginDrag(row.Slot);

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
            var hers = Open(_stage.Hero);
            Assert.That(hers.Rows[PackMule].State.gameObject.activeSelf, Is.True, "precondition: known");
            _stage.Panel.Windows.CloseFocused();

            var others = Open(other);

            Assert.That(others, Is.SameAs(hers), "the pooled view");
            Assert.That(others.Frame.Title.text, Is.EqualTo("Skills: Mira"));
            Assert.That(others.Rows[PackMule].State.gameObject.activeSelf, Is.False);
            Assert.That(others.Rows[PackMule].Learn.gameObject.activeSelf, Is.True);
            Assert.That(others.Scroll.content.anchoredPosition, Is.EqualTo(UnityEngine.Vector2.zero));
        }

        /// <summary>Only the newest opening's controller hears Learn: one order, for its character.</summary>
        [Test]
        public void Reopen_ButtonClickSendsOnce()
        {
            var other = Sim.Hire("Mira", "warrior");
            Sim.Gold = 300;
            Sim.SetLevel(other, 2);
            Open(_stage.Hero);
            _stage.Panel.Windows.CloseFocused();
            var view = Open(other);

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
