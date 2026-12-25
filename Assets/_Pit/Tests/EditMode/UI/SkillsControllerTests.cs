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
            // Null when UseLevelledContent's new stage threw: the old one is disposed already.
            _stage?.Dispose();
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
            AssertMissing(toughness, "Missing: character level 2, 300 gold");
            AssertMissing(whirlwind, "Missing: character level 5, Rare spellbook");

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
            Assert.That(_stage.Parts.Tooltip.Description.text, Does.EndWith("Needs: character level 2, 300 gold"));
            _stage.Panel.Hover(whirlwind);
            Assert.That(default(DrawnText).Of(_stage.Parts.Tooltip.Description), Does.EndWith("Needs: character level 5, Rare spellbook"));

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

        /// <summary>A dead character's raise row says it can't raise (Plan 06 M3).</summary>
        [Test]
        public void DeadCharacter_RaiseDisabled()
        {
            UseLevelledContent();
            Sim.Gold = 1000;
            var dead = Sim.CreateDeadMember();
            var view = OpenOnLearn(dead);
            var raise = Shown(view).Single(row => row.Drawn.IsRaisable);

            AssertMissing(raise, "A dead character can't raise skills");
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

        /// <summary>
        /// The pooled view opened for another character after a raise row, the divider and a corner level were shown: none
        /// of them stays. Mira knows Battle cry at its maximum, so she has no raise row and no divider, and her icon says 3.
        /// </summary>
        [Test]
        public void Reopen_AfterRaiseRow_ForAnotherCharacter_NothingCarriesOver()
        {
            UseLevelledContent();
            var other = Sim.Hire("Mira", "warrior");
            Sim.SetKnownLevel(other, "battle_cry", 3);
            var his = OpenOnLearn(_stage.Hero);
            Assert.That(Shown(his).Select(row => row.Name.text), Has.Member("Battle cry \u2192 level 2"), "precondition: a raise row");
            Assert.That(his.RaiseDivider.gameObject.activeSelf, Is.True, "precondition: the divider");
            Assert.That(his.ActiveGrid.Slots[0].Level.text, Is.EqualTo("1"), "precondition: a corner level");
            _stage.Panel.Windows.TryCloseFocused();

            var hers = OpenOnLearn(other);

            Assert.That(hers, Is.SameAs(his), "the pooled view");
            Assert.That(Shown(hers).Select(row => row.Name.text), Is.EqualTo(new[] { "Pack mule", "Toughness", "Whirlwind", "Second wind" }));
            Assert.That(Shown(hers).Any(row => row.Drawn.IsRaisable || row.Learn.Label.text == "Raise"), Is.False, "no raise row");
            Assert.That(hers.RaiseDivider.gameObject.activeSelf, Is.False, "no divider");
            Assert.That(hers.ActiveGrid.Slots[0].Level.text, Is.EqualTo("3"));
        }

        /// <summary>Only the newest opening's controller hears Raise: one order, for its character.</summary>
        [Test]
        public void Reopen_RaiseClickSendsOnce()
        {
            UseLevelledContent();
            var other = Sim.Hire("Mira", "warrior");
            Sim.Gold = 100;
            Sim.SetLevel(other, 2);
            OpenOnLearn(_stage.Hero);
            _stage.Panel.Windows.TryCloseFocused();
            var view = OpenOnLearn(other);
            var raise = Shown(view).Single(row => row.Drawn.IsRaisable);
            Assert.That(raise.Learn.interactable, Is.True, "precondition");

            _stage.Click(raise.Learn);

            Assert.That(_stage.Panel.CharacterOrders.Raised, Is.EqualTo(new[] { (other, new ContentId("battle_cry")) }));
            Assert.That(_stage.Panel.CharacterOrders.Learned, Is.Empty);
        }

        /// <summary>
        /// The next level of each known skill comes after the learnable rows (Plan 06 M3 Task 4): "Battle cry → level 2", its
        /// needs, and Raise, enabled once everything is met; an order is sent once and held until a tick has run.
        /// </summary>
        [Test]
        public void Raise_RowAfterLearnable_SentOnceAndHeld()
        {
            UseLevelledContent();
            Sim.Gold = 100;
            var view = OpenOnLearn(_stage.Hero);
            var config = _stage.Panel.Ui.Config;
            var rows = Shown(view);
            Assert.That(rows.Select(row => row.Name.text), Is.EqualTo(new[] { "Pack mule", "Toughness", "Whirlwind", "Second wind", "Battle cry \u2192 level 2" }));
            var raise = rows[4];
            AssertDividerBetween(view, rows[3], raise);
            Assert.That(raise.Learn.Label.text, Is.EqualTo("Raise"));
            Assert.That(rows[0].Learn.Label.text, Is.EqualTo("Learn"));
            Assert.That((raise.Level.text, raise.Level.color), Is.EqualTo(("Character level 2", config.WarningColor)));
            Assert.That((raise.Gold.text, raise.Gold.color), Is.EqualTo(("100", config.DisabledTextColor)));
            AssertMissing(raise, "Missing: character level 2");

            Sim.SetLevel(_stage.Hero, 2);
            _stage.Refresh();
            Assert.That(raise.Learn.interactable, Is.True);
            _stage.Click(raise.Learn);
            _stage.Click(raise.Learn);
            Assert.That(_stage.Panel.CharacterOrders.Raised, Is.EqualTo(new[] { (_stage.Hero, new ContentId("battle_cry")) }));
            Assert.That(_stage.Panel.CharacterOrders.Learned, Is.Empty);
            Assert.That(raise.Learn.interactable, Is.False, "held");

            Sim.Raise(_stage.Hero, "battle_cry");
            _stage.Refresh();
            Assert.That(raise.Name.text, Is.EqualTo("Battle cry \u2192 level 3"));
            Assert.That(raise.Level.text, Is.EqualTo("Character level 4"));
            Assert.That(raise.Learn.interactable, Is.False, "level 4 is missing");

            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 3);
            _stage.Refresh();
            Assert.That(Shown(view).Select(row => row.Name.text), Has.None.StartsWith("Battle cry"), "at its maximum");
            Assert.That(view.RaiseDivider.gameObject.activeSelf, Is.False, "nothing to raise");
        }

        /// <summary>Without skills to learn the raise rows stand first, with no line above them.</summary>
        [Test]
        public void Raise_NothingToLearn_NoDivider()
        {
            UseLevelledContent();
            Sim.Gold = 10000;
            Sim.SetLevel(_stage.Hero, 9);
            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            foreach (string skill in new[] { "pack_mule", "toughness", "whirlwind", "second_wind" })
            {
                Sim.Learn(_stage.Hero, skill);
            }

            var view = OpenOnLearn(_stage.Hero);

            Assert.That(Shown(view).All(row => row.Drawn.IsRaisable), Is.True, "precondition: only raises");
            Assert.That(view.RaiseDivider.gameObject.activeSelf, Is.False);
        }

        /// <summary>
        /// A Learn row's tooltip tells the level it would reach (Yura, 2026-12-25): that level, the description, its values and
        /// what it takes, the unmet needs in the warning color; of a skill to learn, level 1.
        /// </summary>
        [Test]
        public void LearnRow_Tooltip_LevelItReachesAndNeeds()
        {
            UseLevelledContent();
            Sim.Gold = 100;
            var view = OpenOnLearn(_stage.Hero);
            var raise = Shown(view)[4];
            var tooltip = _stage.Parts.Tooltip;
            var config = _stage.Panel.Ui.Config;
            string warning = default(ColorTag).Of(config.WarningColor);
            string description = _stage.Panel.Assets.SkillDescription(new ContentId("battle_cry"));

            _stage.Panel.Hover(raise);

            Assert.That(tooltip.Name.text, Is.EqualTo("Battle cry"));
            Assert.That(default(DrawnText).Of(tooltip.Description), Is.EqualTo($"Level 2\n{description}\nPhysical attack +25% for 10 s\nRadius 6\nCooldown 12 s\nNeeds: character level 2, 100 gold"));
            Assert.That(tooltip.Description.text, Does.Contain($"\n{default(ColorTag).Of(config.DescriptionColor)}{default(RawText).Of(description)}</color>\n"), "the description in its color");
            Assert.That(tooltip.Description.text, Does.EndWith($"Needs: {warning}character level 2</color>, 100 gold"));

            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 2);
            _stage.Refresh();
            Assert.That(default(DrawnText).Of(tooltip.Description), Does.StartWith("Level 3\n").And.Contain("Physical attack +30% for 10 s"), "redrawn under the pointer");

            _stage.Panel.Leave(raise);
            _stage.Panel.Hover(Shown(view).Single(row => row.Drawn.Skill == new ContentId("toughness")));
            Assert.That(default(DrawnText).Of(tooltip.Description), Does.StartWith("Level 1\n").And.Contain("\nMax health +10%\n"), "a skill to learn");
        }

        /// <summary>A known skill's tooltip on its tab: its level, the description, this level's values, then the next level's values and needs.</summary>
        [Test]
        public void KnownSkill_Tooltip_LevelValuesThenNextLevelAndNeeds()
        {
            UseLevelledContent();
            Sim.Gold = 100;
            var view = Open(_stage.Hero);
            var tooltip = _stage.Parts.Tooltip;
            string description = _stage.Panel.Assets.SkillDescription(new ContentId("battle_cry"));

            _stage.Panel.Hover(view.ActiveGrid.Slots[0]);
            Assert.That(default(DrawnText).Of(tooltip.Description), Is.EqualTo($"Level 1\n{description}\nPhysical attack +20% for 10 s\nRadius 6\nCooldown 15 s"
                + "\nNext level:\nPhysical attack +25%\nCooldown 12 s\nNeeds: character level 2, 100 gold"));

            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 3);
            _stage.Refresh();
            Assert.That(default(DrawnText).Of(tooltip.Description), Does.StartWith("Level 3\n").And.EndWith("Physical attack +30% for 10 s\nRadius 6\nCooldown 10 s\nMaximum level"), "redrawn under the pointer");
        }

        /// <summary>An icon shows its skill's level in the corner, where an item shows its +N; a skill of one level shows none.</summary>
        [Test]
        public void GridIcon_LevelInCorner_OnlyWithLevels()
        {
            UseLevelledContent();
            Sim.Gold = 500;
            Sim.Learn(_stage.Hero, "pack_mule");
            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 2);
            var view = Open(_stage.Hero);

            var cry = view.ActiveGrid.Slots[0];
            Assert.That((cry.Level.enabled, cry.Level.text), Is.EqualTo((true, "2")));
            _stage.Click(view.Tabs[(int)SkillTab.Passive]);
            Assert.That(view.PassiveGrid.Slots[0].Level.enabled, Is.False, "Pack mule has one level");

            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 1);
            _stage.Refresh();
            Assert.That((cry.Level.enabled, cry.Level.text), Is.EqualTo((true, "1")));
        }

        /// <summary>The line between the skills to learn and the skills to raise lies in the gap between their rows, taking no place.</summary>
        private void AssertDividerBetween(SkillsView view, SkillRowView lastLearn, SkillRowView firstRaise)
        {
            var divider = view.RaiseDivider;
            Assert.That(divider.gameObject.activeSelf, Is.True, "a line before the raises");
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(view.LearnScroll.content);
            var above = (UnityEngine.RectTransform)lastLearn.transform;
            var below = (UnityEngine.RectTransform)firstRaise.transform;
            float top = divider.anchoredPosition.y;
            Assert.That(top, Is.LessThanOrEqualTo(above.anchoredPosition.y - above.rect.height), "below the last skill to learn");
            Assert.That(top - divider.rect.height, Is.GreaterThanOrEqualTo(below.anchoredPosition.y), "above the first skill to raise");
            Assert.That(below.anchoredPosition.y - above.anchoredPosition.y, Is.EqualTo(-view.LearnScroll.Step), "the rows stay a step apart");
            float gapMiddle = (above.anchoredPosition.y - above.rect.height + below.anchoredPosition.y) / 2f;
            Assert.That(top - divider.rect.height / 2f, Is.EqualTo(gapMiddle).Within(0.5f), "in the middle of the gap, a separator rather than a row's border");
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

        /// <summary>The stage again on the levelled test content (LevelledContent).</summary>
        private void UseLevelledContent()
        {
            _stage.Dispose();
            _stage = null!;
            _stage = new InventoryStage(content: new LevelledContent().Create());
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
