using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Skills;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI
{
    /// <summary>
    /// The shipped skills window. The warrior of the tests' content knows Battle cry besides its basic attack; the Learn
    /// tab lists Pack mule, Toughness, Second wind and Crushing blow, by the character level they need, until they are learned.
    /// </summary>
    public sealed class SkillsViewTests
    {
        private const int Toughness = 1;
        private const int CrushingBlow = 3;
        private const int RowPitch = 58;
        private const int VisibleRows = 6;
        private const float Pitch = 38f;
        // Of a book's name cut in a needs line: "Rare" and the ellipsis.
        private const float ReadableName = 30f;
        private const string LongName = "A hero with a name far too long for any title it is in";

        private readonly Vector2 _smallestCanvas = new Vector2(960f, 540f);
        private readonly List<Object> _created = new List<Object>();
        private InventoryStage _stage = null!;
        private UiLayout _layout = null!;

        private SimTestWorld Sim => _stage.Sim;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage();
            _layout = new UiLayout(_stage.Panel.Ui.Canvas);
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            foreach (var asset in _created)
            {
                Object.DestroyImmediate(asset);
            }

            _created.Clear();
        }

        [Test]
        public void Opens_OnActiveTab_KnownActiveSkillsByCategory_BasicAttackLeftOut()
        {
            Sim.SetLevel(_stage.Hero, 5);
            Sim.Learn(_stage.Hero, "second_wind");
            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            Sim.Learn(_stage.Hero, "whirlwind");
            var view = Open();
            var config = _stage.Panel.Ui.Config;

            Assert.That(view.Tab, Is.EqualTo(SkillTab.Active));
            Assert.That(view.ActiveGrid.gameObject.activeSelf, Is.True);
            Assert.That(view.PassiveGrid.gameObject.activeSelf || view.LearnScroll.gameObject.activeSelf, Is.False);
            Assert.That(view.TabLabels.Select(label => label.text), Is.EqualTo(new[] { "Active", "Passive", "Learn" }));
            Assert.That(view.Tabs.Select(tab => tab.IsChosen), Is.EqualTo(new[] { true, false, false }));
            Assert.That(view.TabLabels.Select(label => label.color), Is.EqualTo(new[] { config.TitleColor, config.TextColor, config.TextColor }));
            var grid = view.ActiveGrid;
            Assert.That(ShownHeaders(grid), Is.EqualTo(new[] { "Physical", "Buffs" }));
            Assert.That(grid.Skills, Is.EqualTo(new[] { Id("whirlwind"), Id("battle_cry"), Id("second_wind") }), "the class's order in a category, no basic attack");
            // Physical's header, its row, then Buffs' header and its row.
            Assert.That(HeaderAt(grid, 0).anchoredPosition, Is.EqualTo(new Vector2(0f, 0f)));
            Assert.That(grid.Slots[0].Rect.anchoredPosition, Is.EqualTo(new Vector2(0f, -Pitch)));
            Assert.That(HeaderAt(grid, 1).anchoredPosition, Is.EqualTo(new Vector2(0f, -2f * Pitch)));
            Assert.That(grid.Slots[1].Rect.anchoredPosition, Is.EqualTo(new Vector2(0f, -3f * Pitch)));
            Assert.That(grid.Slots[2].Rect.anchoredPosition, Is.EqualTo(new Vector2(Pitch, -3f * Pitch)));
            Assert.That(grid.Slots[0].Icon.sprite, Is.SameAs(_stage.Panel.Assets.SkillIcon(Id("whirlwind"))));
            Assert.That(grid.Headers[0].color, Is.EqualTo(config.TitleColor));
        }

        /// <summary>The warrior's stances (Plan 06 M4) stand under a header of their own, last on the Active tab, without a bar's glow.</summary>
        [Test]
        public void SkillsWindow_StancesUnderToggles()
        {
            var content = new ToggleContent().Create();
            // The window lists the class's own skills.
            content.Classes.Find(characterClass => characterClass.Key == "warrior").Skills.AddRange(new[] { ToggleContent.Berserker, ToggleContent.Guard });
            Restage(new ShippedContent().LoadCatalog(), content);
            Sim.SetKnownLevel(_stage.Hero, ToggleContent.Berserker, 1);
            Sim.SetKnownLevel(_stage.Hero, ToggleContent.Guard, 2);
            var view = Open();

            Assert.That(ShownHeaders(view.ActiveGrid), Is.EqualTo(new[] { "Buffs", "Toggles" }));
            Assert.That(view.ActiveGrid.Skills, Is.EqualTo(new[] { Id("battle_cry"), Id(ToggleContent.Berserker), Id(ToggleContent.Guard) }));
            Assert.That(view.ActiveGrid.Slots.Take(3).Select(slot => slot.Dim.enabled), Has.All.False);
        }

        [Test]
        public void ActiveTab_CategoryWithoutKnownSkill_Hidden()
        {
            var view = Open();

            Assert.That(ShownHeaders(view.ActiveGrid), Is.EqualTo(new[] { "Buffs" }));
            Assert.That(view.ActiveGrid.Skills, Is.EqualTo(new[] { Id("battle_cry") }));
            Assert.That(view.ActiveGrid.Slots.Count(slot => slot.gameObject.activeSelf), Is.EqualTo(1));
            Assert.That(view.PassiveGrid.Skills, Is.Empty, "nothing passive known yet");
            Assert.That(ShownHeaders(view.PassiveGrid), Is.Empty);
        }

        [Test]
        public void PassiveTab_KnownPassivesByCategory_NotDraggable()
        {
            Sim.Gold = 1000;
            Sim.SetLevel(_stage.Hero, 2);
            Sim.Learn(_stage.Hero, "pack_mule");
            Sim.Learn(_stage.Hero, "toughness");
            var view = Open();

            ShowTab(view, SkillTab.Passive);

            Assert.That(view.PassiveGrid.gameObject.activeSelf, Is.True);
            Assert.That(view.ActiveGrid.gameObject.activeSelf, Is.False);
            Assert.That(ShownHeaders(view.PassiveGrid), Is.EqualTo(new[] { "Class", "Items" }));
            Assert.That(view.PassiveGrid.Skills, Is.EqualTo(new[] { Id("toughness"), Id("pack_mule") }));
            _stage.BeginDrag(view.PassiveGrid.Slots[0]);
            Assert.That(_stage.Parts.Drag.IsOn, Is.False);
        }

        /// <summary>A passive the class starts with stands on the Passive tab from the hire, and is nothing to learn.</summary>
        [Test]
        public void StartingPassive_OnPassiveTab()
        {
            _stage.Dispose();
            var content = new TestContent().Create();
            content.Classes.Find(c => c.Key == "warrior").Skills.Add("dual_wield");
            _stage = new InventoryStage(content: content);
            var view = Open();

            Assert.That(view.ActiveGrid.Skills, Is.EqualTo(new[] { Id("battle_cry") }));
            ShowTab(view, SkillTab.Passive);

            Assert.That(ShownHeaders(view.PassiveGrid), Is.EqualTo(new[] { "Weapon" }));
            Assert.That(view.PassiveGrid.Skills, Is.EqualTo(new[] { Id("dual_wield") }));
            ShowTab(view, SkillTab.Learn);
            Assert.That(Names(view), Has.No.Member("Dual wield"));
        }

        [Test]
        public void LearnTab_OnlyNotKnownLearnable_RowsWithNeedsAndLearn()
        {
            var view = Open();
            ShowTab(view, SkillTab.Learn);

            Assert.That(Names(view), Is.EqualTo(new[] { "Pack mule", "Toughness", "Second wind", "Crushing blow" }), "not Battle cry, which is known");
            Assert.That(ShownRows(view).Select(row => row.Learn.gameObject.activeSelf && row.Needs.activeSelf), Has.All.True);
            Assert.That(view.NothingToLearn.gameObject.activeSelf, Is.False);

            Sim.Gold = 500;
            Sim.Learn(_stage.Hero, "pack_mule");
            _stage.Refresh();
            Assert.That(Names(view), Is.EqualTo(new[] { "Toughness", "Second wind", "Crushing blow" }));
        }

        [Test]
        public void LearnTab_NothingLeft_SaysSo()
        {
            Sim.Gold = 1000;
            Sim.SetLevel(_stage.Hero, 5);
            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            foreach (var skill in new[] { "pack_mule", "toughness", "whirlwind", "second_wind" })
            {
                Sim.Learn(_stage.Hero, skill);
            }

            var view = Open();
            ShowTab(view, SkillTab.Learn);

            Assert.That(ShownRows(view), Is.Empty);
            Assert.That(view.NothingToLearn.gameObject.activeSelf, Is.True);
            Assert.That(view.NothingToLearn.text, Is.EqualTo("Nothing left to learn."));
            _layout.LayOut();
            Assert.That(_layout.IsInside(view.LearnScroll.viewport, view.NothingToLearn), Is.True);
        }

        [Test]
        public void Learned_LeavesLearnTab_AppearsInItsCategory()
        {
            Sim.SetLevel(_stage.Hero, 5);
            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            var view = Open();
            Assert.That(Names(view), Does.Contain("Crushing blow"), "precondition");

            Sim.Learn(_stage.Hero, "whirlwind");
            _stage.Refresh();

            Assert.That(Names(view), Does.Not.Contain("Crushing blow"));
            Assert.That(ShownHeaders(view.ActiveGrid), Is.EqualTo(new[] { "Physical", "Buffs" }));
            Assert.That(view.ActiveGrid.Skills.First(), Is.EqualTo(Id("whirlwind")));
        }

        [Test]
        public void GridSlot_Hover_ShowsSkillTooltip()
        {
            var view = Open();
            var slot = view.ActiveGrid.Slots[0];
            var tooltip = _stage.Parts.Tooltip;
            var assets = _stage.Panel.Assets;

            _stage.Panel.Hover(slot);
            Assert.That(tooltip.gameObject.activeSelf, Is.True);
            Assert.That(tooltip.Name.text, Is.EqualTo("Battle cry"));
            Assert.That(default(DrawnText).Of(tooltip.Description), Is.EqualTo($"Physical attack +20%\nDuration 10 s\nRadius 6\nCooldown 15 s\n{assets.SkillDescription(Id("battle_cry"))}"));
            _stage.Panel.Leave(slot);
            Assert.That(tooltip.gameObject.activeSelf, Is.False);

            // Gone with its tab.
            _stage.Panel.Hover(slot);
            ShowTab(view, SkillTab.Learn);
            Assert.That(tooltip.gameObject.activeSelf, Is.False);
        }

        /// <summary>
        /// A known skill's own cost is in the warning color while the character's mana is short, on its tab, and follows the
        /// mana under the pointer; the row that raises it says the next level's cost, never in it, and neither says the other's.
        /// </summary>
        [Test]
        public void SkillTooltip_LacksMana_CostInWarningColor_FollowsTheMana()
        {
            var content = new LevelledContent().Create();
            var cry = content.Skills.Find(skill => skill.Key == "battle_cry");
            (cry.ManaCost, cry.Raises[0].ManaCost, cry.Raises[1].ManaCost) = (12, 13, 14);
            _stage.Dispose();
            // A stage that fails to be made leaves nothing for the tear down to dispose again.
            _stage = null!;
            _stage = new InventoryStage(content: content);
            string warning = default(ColorTag).Of(_stage.Panel.Ui.Config.WarningColor);
            string mana = default(ColorTag).Of(_stage.Panel.Ui.Config.LineColors.Mana);
            Sim.SendGroup(Sim.CreateGroup(_stage.Hero), "arena");
            Sim.SetMana(_stage.Hero, 11);
            var view = Open();
            var tooltip = _stage.Parts.Tooltip;

            _stage.Panel.Hover(view.ActiveGrid.Slots[0]);
            Assert.That(tooltip.Description.text, Does.Contain($"\n{warning}Costs 12 mana</color>\n").And.Not.Contain("Costs 13 mana"));
            Sim.SetMana(_stage.Hero, 12);
            _stage.Refresh();
            Assert.That(tooltip.Description.text, Does.Contain($"\n{mana}Costs 12 mana</color>\n"), "the mana came back");

            ShowTab(view, SkillTab.Learn);
            _stage.Panel.Hover(view.Rows.Single(row => row.gameObject.activeSelf && row.Drawn.Skill == Id("battle_cry")));
            Sim.SetMana(_stage.Hero, 11);
            _stage.Refresh();
            Assert.That(tooltip.Description.text, Does.Contain($"\n{mana}Costs 13 mana</color>\n").And.Not.Contain("Costs 12 mana").And.Not.Contain($"{warning}Costs"), "the level it would reach");
        }

        [Test]
        public void TabSwitch_KeptWhileOpen_ReopenStartsOnActive()
        {
            var view = Open();
            ShowTab(view, SkillTab.Learn);
            Assert.That(view.Tab, Is.EqualTo(SkillTab.Learn));
            Assert.That(view.LearnScroll.gameObject.activeSelf, Is.True);
            Assert.That(view.ActiveGrid.gameObject.activeSelf || view.PassiveGrid.gameObject.activeSelf, Is.False);
            Assert.That(view.Tabs.Select(tab => tab.IsChosen), Is.EqualTo(new[] { false, false, true }));
            // The chosen tab stands on the list, joining it; the others one pixel higher.
            Assert.That(view.Tabs.Select(tab => ((RectTransform)tab.transform).anchoredPosition.y), Is.EqualTo(new[] { 1f, 1f, 0f }));
            _stage.Panel.Ui.Config.TabLift = 2;
            ShowTab(view, SkillTab.Passive);
            Assert.That(view.Tabs.Select(tab => ((RectTransform)tab.transform).anchoredPosition.y), Is.EqualTo(new[] { 2f, 0f, 2f }), "the config's lift");
            ShowTab(view, SkillTab.Learn);
            Assert.That(view.Tabs.Select(tab => tab.navigation.mode), Has.All.EqualTo(UnityEngine.UI.Navigation.Mode.None), "a click doesn't leave it selected");

            Sim.Gold = 500;
            Sim.Learn(_stage.Hero, "pack_mule");
            _stage.Refresh();
            Assert.That(view.Tab, Is.EqualTo(SkillTab.Learn), "kept over a new snapshot");

            _stage.Panel.Windows.TryCloseFocused();
            var reopened = Open();
            Assert.That(reopened, Is.SameAs(view), "the pooled view");
            Assert.That(reopened.Tab, Is.EqualTo(SkillTab.Active));
            Assert.That(reopened.ActiveGrid.gameObject.activeSelf, Is.True);
            Assert.That(reopened.LearnScroll.gameObject.activeSelf, Is.False);
            Assert.That(reopened.Tabs.Select(tab => tab.IsChosen), Is.EqualTo(new[] { true, false, false }));
        }

        [Test]
        public void ManyKnownSkills_GridScrollsByWholeUnits_HeadersOnePitch()
        {
            const int Drills = 40;
            var content = new TestContent().Create();
            var catalog = Catalog();
            var warrior = content.Classes.Find(characterClass => characterClass.Key == "warrior");
            for (int i = 0; i < Drills; i++)
            {
                string key = $"drill{i}";
                content.Skills.Add(new SkillDefinition { Key = key, Target = SkillTarget.Self, CooldownTicks = 10 });
                warrior.Skills.Add(key);
                var skill = ScriptableObject.CreateInstance<SkillAsset>();
                skill.name = key;
                skill.DisplayName = $"Drill {i}";
                skill.Target = SkillTarget.Self;
                skill.Category = i < Drills / 2 ? SkillCategory.Physical : SkillCategory.Magic;
                _created.Add(skill);
                catalog.Assets.Add(skill);
            }

            Restage(catalog, content);
            var view = Open();
            var grid = view.ActiveGrid;
            _layout.LayOut();

            Assert.That(ShownHeaders(grid), Is.EqualTo(new[] { "Physical", "Magic", "Buffs" }));
            Assert.That(grid.Skills.Count, Is.EqualTo(Drills + 1));
            Assert.That(grid.Pitch, Is.EqualTo(Pitch));
            Assert.That(grid.Columns, Is.EqualTo(8));
            Assert.That(grid.Scroll.Step, Is.EqualTo(Pitch));
            Assert.That(HeaderAt(grid, 0).rect.height, Is.EqualTo(Pitch), "a header is one unit");
            var viewport = grid.Scroll.viewport.rect.height;
            var height = grid.Scroll.content.rect.height;
            Assert.That(viewport % Pitch, Is.Zero, "whole units shown");
            // Physical: a header and 3 rows; Magic too; Buffs a header and a row.
            Assert.That(height, Is.EqualTo(10 * Pitch));
            Assert.That(height, Is.GreaterThan(viewport), "it scrolls");
            Assert.That(grid.Slots[8].Rect.anchoredPosition, Is.EqualTo(new Vector2(0f, -2f * Pitch)), "8 a row");

            ExecuteEvents.Execute(grid.Scroll.gameObject, new PointerEventData(null) { scrollDelta = new Vector2(0f, -6f) }, ExecuteEvents.scrollHandler);
            float moved = grid.Scroll.content.anchoredPosition.y;
            Assert.That(moved, Is.GreaterThan(0f));
            Assert.That(moved % Pitch, Is.Zero);
            grid.Scroll.verticalScrollbar.value = 0.37f;
            Assert.That(grid.Scroll.content.anchoredPosition.y % Pitch, Is.Zero);
        }

        [Test]
        public void KnownSkillWithoutCategory_UnderOtherLast()
        {
            var catalog = Catalog();
            int index = catalog.Assets.FindIndex(asset => asset.name == "battle_cry");
            var cry = (SkillAsset)Object.Instantiate(catalog.Assets[index]);
            cry.name = "battle_cry";
            cry.Category = SkillCategory.None;
            _created.Add(cry);
            catalog.Assets[index] = cry;
            Restage(catalog, null);
            Sim.SetLevel(_stage.Hero, 3);
            Sim.Learn(_stage.Hero, "second_wind");

            var view = Open();

            Assert.That(ShownHeaders(view.ActiveGrid), Is.EqualTo(new[] { "Buffs", "Other" }));
            Assert.That(view.ActiveGrid.Skills, Is.EqualTo(new[] { Id("second_wind"), Id("battle_cry") }));
        }

        [TestCase(1366f, 768f)]
        [TestCase(960f, 540f)]
        public void LearnTab_SixRowsVisible_WindowFitsAt1366(float width, float height)
        {
            Sim.EntityManager.SetComponentData(_stage.Hero, new CharacterName { Value = LongName });
            ((RectTransform)_stage.Panel.Ui.Canvas.transform).sizeDelta = new Vector2(width, height);
            var view = Open();
            ShowTab(view, SkillTab.Learn);
            _layout.LayOut();

            Assert.That(((RectTransform)view.transform).rect.height, Is.EqualTo(401f));
            Assert.That(_layout.IsInside(_stage.Panel.Ui.Canvas, view), Is.True, "on the screen");
            Assert.That(view.LearnScroll.viewport.rect.height, Is.EqualTo(VisibleRows * RowPitch - 2f), "six rows");
            foreach (var part in new Component[] { view.LearnScroll, view.ActiveGrid, view.PassiveGrid })
            {
                Assert.That(_layout.IsInside(view, part), Is.True, part.name);
            }

            foreach (var tab in view.Tabs)
            {
                Assert.That(_layout.IsInside(view, tab), Is.True, tab.name);
                Assert.That(_layout.BoundsOf(tab).yMin, Is.GreaterThanOrEqualTo(_layout.BoundsOf(view.LearnScroll).yMax - (1f * UiStage.Scale) - 0.01f), "over the list, the chosen one into its edge");
            }
        }

        [Test]
        public void Forget_BackToActive_EveryScrollRewound_GridsDrawnAnew()
        {
            var view = Open();
            ShowTab(view, SkillTab.Learn);
            view.ActiveGrid.Scroll.content.anchoredPosition = new Vector2(0f, Pitch);
            view.LearnScroll.content.anchoredPosition = new Vector2(0f, RowPitch);
            view.ActiveGrid.Slots[0].Icon.sprite = null;
            view.ActiveGrid.Headers[0].SetText("?");

            view.Forget();

            Assert.That(view.Tab, Is.EqualTo(SkillTab.Active));
            Assert.That(view.ActiveGrid.Scroll.content.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(view.PassiveGrid.Scroll.content.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(view.LearnScroll.content.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(view.ActiveGrid.Skills, Is.Empty);
            Assert.That(view.ActiveGrid.Slots.Any(slot => slot.gameObject.activeSelf), Is.False);
            Assert.That(view.ActiveGrid.Headers.Any(header => header.transform.parent.gameObject.activeSelf), Is.False);

            var reopened = Reopen(view);
            Assert.That(reopened.ActiveGrid.Slots[0].Icon.sprite, Is.Not.Null, "drawn anew");
            Assert.That(reopened.ActiveGrid.Headers[0].text, Is.EqualTo("Buffs"));
        }

        [Test]
        public void UnchangedSnapshot_WritesNothing()
        {
            var view = Open();
            view.Frame.SetTitle("?");
            view.Rows[0].Name.SetText("?");
            view.Rows[0].Slot.Icon.sprite = null;
            view.Rows[Toughness].Level.color = Color.magenta;
            view.ActiveGrid.Slots[0].Icon.sprite = null;
            view.ActiveGrid.Headers[0].SetText("?");
            // Nothing a grid placed is written again either.
            var moved = new Vector2(3f, 5f);
            view.ActiveGrid.Slots[0].Rect.anchoredPosition = moved;
            view.ActiveGrid.Slots[0].IsDraggable = false;
            HeaderAt(view.ActiveGrid, 0).anchoredPosition = moved;

            _stage.Refresh();
            // One row's change writes that row; another gold that changes no row, none.
            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            Sim.Gold = 12;
            _stage.Refresh();

            Assert.That(view.Rows[CrushingBlow].BookCount.text, Is.EqualTo(" 1/1, stash 0"));
            Assert.That(view.Frame.Title.text, Is.EqualTo("?"));
            Assert.That(view.Rows[0].Name.text, Is.EqualTo("?"));
            Assert.That(view.Rows[0].Slot.Icon.sprite == null, Is.True);
            Assert.That(view.Rows[Toughness].Level.color, Is.EqualTo(Color.magenta));
            Assert.That(view.ActiveGrid.Slots[0].Icon.sprite == null, Is.True);
            Assert.That(view.ActiveGrid.Headers[0].text, Is.EqualTo("?"));
            Assert.That(view.ActiveGrid.Slots[0].Rect.anchoredPosition, Is.EqualTo(moved));
            Assert.That(view.ActiveGrid.Slots[0].IsDraggable, Is.False);
            Assert.That(HeaderAt(view.ActiveGrid, 0).anchoredPosition, Is.EqualTo(moved));
        }

        [Test]
        public void FitsAtSmallestCanvas()
        {
            Sim.EntityManager.SetComponentData(_stage.Hero, new CharacterName { Value = LongName });
            ((RectTransform)_stage.Panel.Ui.Canvas.transform).sizeDelta = _smallestCanvas;
            var view = Open();
            ShowTab(view, SkillTab.Learn);
            _layout.LayOut();

            Assert.That(_layout.IsInside(_stage.Panel.Ui.Canvas, view), Is.True, "on the screen");
            Assert.That(_layout.IsInside(view, view.LearnScroll), Is.True);
            Assert.That(_layout.BoundsOf(view.Frame.Title).xMax, Is.LessThan(_layout.BoundsOf(view.Frame.CloseButton).xMin));
            Assert.That(_layout.BoundsOf(view.LearnScroll.viewport).Overlaps(_layout.BoundsOf(view.LearnScroll.verticalScrollbar)), Is.False);
            var rows = ShownRows(view);
            Assert.That(rows, Has.Length.EqualTo(4), "precondition");
            foreach (var row in rows)
            {
                Assert.That(_layout.IsInside(view.LearnScroll.viewport, row), Is.True, "all of the class's skills at once");
                Assert.That(rows.Count(other => _layout.BoundsOf(other).Overlaps(_layout.BoundsOf(row))), Is.EqualTo(1), "no two overlap");
                foreach (var part in new Component[] { row.Slot, row.Name, row.Description, row.Learn })
                {
                    Assert.That(_layout.IsInside(row, part), Is.True, part.name);
                }

                Assert.That(row.Description.preferredHeight, Is.LessThanOrEqualTo(row.Description.rectTransform.rect.height), row.Name.text);
                AssertWhole(_layout.BoundsIn(view, row), row.Name.text);
            }

            ShowTab(view, SkillTab.Active);
            _layout.LayOut();
            var grid = view.ActiveGrid;
            Assert.That(_layout.BoundsOf(grid.Scroll.viewport).Overlaps(_layout.BoundsOf(grid.Scroll.verticalScrollbar)), Is.False);
            var header = HeaderAt(grid, 0);
            Assert.That(_layout.IsInside(grid.Scroll.viewport, header), Is.True);
            Assert.That(_layout.IsInside(grid.Scroll.viewport, grid.Slots[0]), Is.True);
            AssertWhole(_layout.BoundsIn(view, grid.Slots[0]), "slot");
            AssertWhole(_layout.BoundsIn(view, grid.Headers[0]), "header");
            foreach (var label in view.TabLabels)
            {
                AssertWhole(_layout.BoundsIn(view, label), label.text);
                Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width), label.text);
            }
        }

        /// <summary>The names upgrades give are longer than the skills' own; the raise row adds the level, up to the skill's last.</summary>
        [Test]
        public void ShippedUpgradedNames_FitTheRow()
        {
            var view = Open();
            ShowTab(view, SkillTab.Learn);
            _layout.LayOut();
            var name = view.Rows[Toughness].Name;
            var upgrades = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().Where(skill => skill.UpgradedName.Length > 0).ToArray();
            Assert.That(upgrades, Is.Not.Empty, "precondition");
            foreach (var upgrade in upgrades)
            {
                int lastLevel = 1 + upgrade.UpgradedSkill!.Raises.Count;
                foreach (string shown in new[] { upgrade.UpgradedName, $"{upgrade.UpgradedName} \u2192 level {lastLevel}" })
                {
                    name.SetText(shown);
                    Assert.That(name.preferredWidth, Is.LessThanOrEqualTo(name.rectTransform.rect.width), shown);
                }
            }
        }

        [TestCase("Strikes one nearby enemy with a powerful blow, and the next one too.", false)]
        [TestCase("Strikes one nearby enemy with a powerful blow, and the next one too, and then everyone else who stands anywhere near, one after another.", true)]
        public void Description_InTwoLines_ThenCut(string description, bool isCut)
        {
            var view = Open();
            ShowTab(view, SkillTab.Learn);
            var row = view.Rows[Toughness];
            row.Description.SetText(description);
            _layout.LayOut();
            row.Description.ForceMeshUpdate();

            var text = row.Description.textInfo;
            Assert.That(text.lineCount, Is.EqualTo(2));
            Assert.That(text.lineInfo[0].baseline - text.lineInfo[1].baseline, Is.EqualTo(12f).Within(0.01f));
            Assert.That(row.Description.isTextTruncated, Is.EqualTo(isCut));
            Assert.That(text.characterInfo[text.lineInfo[1].lastVisibleCharacterIndex].character, Is.EqualTo(isCut ? '…' : '.'));
            Assert.That(_layout.IsInside(row, row.Description), Is.True);
            Assert.That(_layout.BoundsOf(row.Description).Overlaps(_layout.BoundsOf(row.Learn)), Is.False);
        }

        /// <summary>What a class's skills say about themselves is whole on Learn's rows, to learn and to raise.</summary>
        [Test]
        public void ShippedDescriptions_WholeOnTheLearnRow()
        {
            var view = Open();
            ShowTab(view, SkillTab.Learn);
            var description = view.Rows[Toughness].Description;
            var skills = new ShippedContent().LoadCatalog().Assets.OfType<ClassAsset>()
                .SelectMany(shipped => shipped.Skills.Concat(shipped.Learnable.Select(entry => entry.Skill))).Distinct().ToArray();
            Assert.That(skills, Is.Not.Empty);

            var cut = new List<string>();
            foreach (var skill in skills)
            {
                description.SetText(skill!.Description);
                _layout.LayOut();
                description.ForceMeshUpdate();
                if (description.isTextTruncated)
                {
                    cut.Add(skill.name);
                }
            }

            Assert.That(cut, Is.Empty);
        }

        /// <summary>One after another left of the button, the unmet in the warning color, the book cut when there is no room.</summary>
        [Test]
        public void Needs_InARow_UnmetInWarningColor()
        {
            Sim.SetLevel(_stage.Hero, 2);
            var view = Open();
            ShowTab(view, SkillTab.Learn);
            var config = _stage.Panel.Ui.Config;
            var gold = view.Rows[Toughness];
            Assert.That(gold.Level.text, Is.EqualTo("Character level 2"));
            Assert.That(gold.Level.color, Is.EqualTo(config.DisabledTextColor));
            Assert.That(gold.Gold.text, Is.EqualTo("300"));
            Assert.That(gold.Gold.color, Is.EqualTo(config.WarningColor));
            Assert.That(gold.Book.gameObject.activeSelf, Is.False);
            var book = view.Rows[CrushingBlow];
            Assert.That(book.Gold.gameObject.activeSelf || book.GoldIcon.gameObject.activeSelf, Is.False);
            Assert.That(book.Level.color, Is.EqualTo(config.WarningColor));
            Assert.That(book.BookCount.color, Is.EqualTo(config.WarningColor));

            _layout.LayOut();
            foreach (var parts in new[] { new Component[] { gold.Level, gold.GoldIcon, gold.Gold, gold.Learn }, new Component[] { book.Level, book.Book, book.BookCount, book.Learn } })
            {
                for (int i = 0; i < parts.Length; i++)
                {
                    AssertWhole(_layout.BoundsIn(view, parts[i]), parts[i].name);
                    if (i > 0)
                    {
                        Assert.That(_layout.BoundsOf(parts[i - 1]).xMax, Is.LessThanOrEqualTo(_layout.BoundsOf(parts[i]).xMin), parts[i].name);
                    }
                }
            }

            Assert.That(book.Book.rectTransform.rect.width, Is.GreaterThanOrEqualTo(book.Book.preferredWidth), "there is room");
            // In a thin row there isn't.
            ((RectTransform)book.Learn.transform).anchoredPosition -= new Vector2(80f, 0f);
            Sim.Give(Sim.Stash, "rare_spellbook", 1);
            _stage.Refresh();
            _layout.LayOut();
            Assert.That(book.Book.rectTransform.rect.width, Is.LessThan(book.Book.preferredWidth));
            Assert.That(book.Book.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(_layout.BoundsOf(book.BookCount).xMax, Is.LessThan(_layout.BoundsOf(book.Learn).xMin));
        }

        /// <summary>
        /// The longest book line with a full stash: whole in a row that takes the level and the book; in one that takes gold
        /// too, the name is cut and the count stays clear of the button.
        /// </summary>
        [Test]
        public void Needs_FullStash_BookNameWholeWithoutGold()
        {
            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            Sim.Give(Sim.Stash, "rare_spellbook", 99);
            var view = Open();
            ShowTab(view, SkillTab.Learn);
            var row = view.Rows[CrushingBlow];

            _layout.LayOut();

            Assert.That(row.Gold.gameObject.activeSelf, Is.False, "precondition: no gold");
            Assert.That(row.BookCount.text, Is.EqualTo(" 1/1, stash 99"));
            Assert.That(row.Book.rectTransform.rect.width, Is.GreaterThanOrEqualTo(row.Book.preferredWidth), "the name whole");
            Assert.That(_layout.BoundsOf(row.BookCount).xMax, Is.LessThan(_layout.BoundsOf(row.Learn).xMin));
        }

        [Test]
        public void Needs_GoldAndBook_NameCutOnlyWithStash()
        {
            var content = new LevelledContent().Create();
            // As the dearest shipped raise: a level of two figures, four figures of gold and the book.
            var raise = content.Skills.Find(skill => skill.Key == "battle_cry").Raises[1];
            (raise.Level, raise.GoldCost, raise.Book) = (13, 3000, "rare_spellbook");
            _stage.Dispose();
            _stage = null!;
            _stage = new InventoryStage(content: content);
            _layout = new UiLayout(_stage.Panel.Ui.Canvas);
            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 2);
            var group = Sim.CreateGroup(_stage.Hero);
            Sim.Give(Sim.Stash, "rare_spellbook", 99);
            var view = Open();
            ShowTab(view, SkillTab.Learn);
            var row = ShownRows(view).Single(shown => shown.Drawn.IsRaisable && shown.Drawn.Skill == Id("battle_cry"));

            _layout.LayOut();

            Assert.That(row.Gold.gameObject.activeSelf, Is.True, "precondition: gold too");
            Assert.That(row.Book.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(row.Book.rectTransform.rect.width, Is.LessThan(row.Book.preferredWidth), "the name cut");
            Assert.That(row.Book.rectTransform.rect.width, Is.GreaterThanOrEqualTo(ReadableName), "still readable");
            Assert.That(_layout.BoundsOf(row.BookCount).xMax, Is.LessThan(_layout.BoundsOf(row.Learn).xMin));

            // Out in a location the stash isn't counted.
            Sim.SendGroup(group, "arena");
            _stage.Refresh();
            _layout.LayOut();

            Assert.That(row.BookCount.text, Is.EqualTo(" 0/1"));
            Assert.That(row.Book.rectTransform.rect.width, Is.GreaterThanOrEqualTo(row.Book.preferredWidth), "the name whole");
        }

        [Test]
        public void RowUnderPointer_TellsTheSkill()
        {
            var view = Open();
            ShowTab(view, SkillTab.Learn);
            var row = view.Rows[0];
            var tooltip = _stage.Parts.Tooltip;

            _stage.Panel.Hover(row);
            Assert.That(tooltip.gameObject.activeSelf, Is.True);
            Assert.That(tooltip.Name.text, Is.EqualTo("Pack mule"));
            Assert.That(default(DrawnText).Of(tooltip.Description), Does.Contain($"\n{row.Description.text}"));
            _stage.Panel.Leave(row);
            Assert.That(tooltip.gameObject.activeSelf, Is.False);

            // Coming off the button, back to the row it is on.
            var learnable = view.Rows[Toughness];
            _stage.Panel.Hover(learnable);
            _stage.Panel.Hover(learnable.LearnArea);
            Assert.That(tooltip.Name.text, Does.StartWith("Missing"));
            _stage.Panel.Leave(learnable.LearnArea);
            Assert.That(tooltip.Name.text, Is.EqualTo("Toughness"));
        }

        /// <summary>What it gives from the content, the skill's own words, then what learning it needs.</summary>
        [Test]
        public void SkillTooltip_FactsThenDescriptionThenMore()
        {
            var view = Open();
            ShowTab(view, SkillTab.Learn);
            var tooltip = _stage.Panel.Parts.Tooltip;
            var assets = _stage.Panel.Assets;

            _stage.Panel.Hover(view.Rows[Toughness]);
            Assert.That(default(DrawnText).Of(tooltip.Description), Does.StartWith($"Max health +10%\n{assets.SkillDescription(Id("toughness"))}\nNeeds: character level 2"));
        }

        [Test]
        public void SkillsWindow_NoAllocationSteadyState()
        {
            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            var view = Open();
            var window = _stage.Panel.Windows.Open(WindowId.Skills, _stage.Hero);
            RefreshFrames(window, 10);
            Assert.That(() => RefreshFrames(window, 60), Is.Not.AllocatingGCMemory());

            _stage.BeginDrag(view.ActiveGrid.Slots[0]);
            RefreshFrames(window, 1);
            Assert.That(_stage.Parts.Drag.IsOn, Is.True, "precondition");
            Assert.That(() => RefreshFrames(window, 60), Is.Not.AllocatingGCMemory());

            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            RefreshFrames(window, 1);
            Assert.That(view.Rows[CrushingBlow].BookCount.text, Does.StartWith(" 2"), "the frames read");
        }

        /// <summary>
        /// With levels (Plan 06 M3, LevelledContent): raise rows among the skills to learn, the icons' corner
        /// levels, a raise's book count and the known levels read each frame, all without allocation once warm.
        /// </summary>
        [Test]
        public void SkillsWindow_Levelled_NoAllocationSteadyState()
        {
            var content = new LevelledContent().Create();
            // Battle cry known at level 2: its level 3 takes the book.
            content.Skills.Find(skill => skill.Key == "battle_cry").Raises[1].Book = "rare_spellbook";
            _stage.Dispose();
            _stage = null!;
            _stage = new InventoryStage(content: content);
            Sim.SetKnownLevel(_stage.Hero, "battle_cry", 2);
            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            var view = Open();
            ShowTab(view, SkillTab.Learn);
            var window = _stage.Panel.Windows.Open(WindowId.Skills, _stage.Hero);
            RefreshFrames(window, 10);
            var raise = ShownRows(view).Single(row => row.Drawn.IsRaisable && row.Drawn.Skill == Id("battle_cry"));
            Assert.That(view.ActiveGrid.Slots[0].Level.text, Is.EqualTo("2"), "precondition: the corner level");

            Assert.That(() => RefreshFrames(window, 60), Is.Not.AllocatingGCMemory());

            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            RefreshFrames(window, 1);
            Assert.That(raise.BookCount.text, Does.StartWith(" 2"), "the frames read");
        }

        private void RefreshFrames(IWindow window, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                window.Refresh(i);
                _stage.Parts.Drag.Sync();
            }
        }

        private SkillsView Open()
        {
            return _stage.Panel.Open<SkillsView>(WindowId.Skills, _stage.Hero);
        }

        /// <summary>Its next opening, as the stack does it: forgotten, then made again.</summary>
        private SkillsView Reopen(SkillsView view)
        {
            _stage.Panel.Windows.TryCloseFocused();
            var reopened = Open();
            Assert.That(reopened, Is.SameAs(view), "the pooled view");
            return reopened;
        }

        private void ShowTab(SkillsView view, SkillTab tab)
        {
            _stage.Click(view.Tabs[(int)tab]);
        }

        /// <summary>A catalog of its own, with the shipped assets in it, that a test may change.</summary>
        private ContentCatalog Catalog()
        {
            var shipped = new ShippedContent().LoadCatalog();
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            catalog.Assets = new List<ScriptableObject>(shipped.Assets);
            _created.Add(catalog);
            return catalog;
        }

        private void Restage(ContentCatalog catalog, ContentDefinitions? content)
        {
            _stage.Dispose();
            // A stage that fails to be made leaves nothing for the tear down to dispose again.
            _stage = null!;
            _stage = new InventoryStage(catalog: catalog, content: content);
            _layout = new UiLayout(_stage.Panel.Ui.Canvas);
        }

        private string[] ShownHeaders(SkillGridView grid)
        {
            return grid.Headers.Where(header => header.transform.parent.gameObject.activeSelf).Select(header => header.text).ToArray();
        }

        private RectTransform HeaderAt(SkillGridView grid, int index)
        {
            return (RectTransform)grid.Headers[index].transform.parent;
        }

        private SkillRowView[] ShownRows(SkillsView view)
        {
            return view.Rows.Where(row => row.gameObject.activeSelf).ToArray();
        }

        private string[] Names(SkillsView view)
        {
            return ShownRows(view).Select(row => row.Name.text).ToArray();
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }

        private void AssertWhole(Rect place, string what)
        {
            Assert.That(place.x, Is.EqualTo(Mathf.Round(place.x)).Within(0.001f), what);
            Assert.That(place.yMax, Is.EqualTo(Mathf.Round(place.yMax)).Within(0.001f), what);
        }
    }
}
