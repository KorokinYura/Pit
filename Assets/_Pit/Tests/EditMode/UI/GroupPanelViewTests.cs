using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Pit.UI.GroupPanel;
using Pit.UI.Windowing;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    public sealed class GroupPanelViewTests
    {
        private GroupPanelStage _stage = null!;

        [SetUp]
        public void CreateStage()
        {
            _stage = new GroupPanelStage();
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
        }

        /// <summary>The stage anew, with the shipped windows.</summary>
        private void UseWindows()
        {
            _stage.Dispose();
            _stage = new GroupPanelStage(hasWindows: true);
        }

        [Test]
        public void Entries_FollowSnapshot_ReusedNotRebuilt()
        {
            _stage.Refresh();
            Assert.That(_stage.Shown, Is.Empty);

            var first = _stage.CreateGroup(2);
            var second = _stage.CreateGroup(3);
            _stage.Refresh();
            var entries = _stage.Shown;
            Assert.That(entries.Select(entry => entry.Group), Is.EqualTo(new[] { first, second }));
            Assert.That(_stage.MembersOf(entries[1]).Select(entry => entry.Drawn.Character), Is.EqualTo(Enumerable.Range(0, 3).Select(i => _stage.Member(second, i))));
            Assert.That(_stage.MembersOf(entries[0]).Select(entry => entry.Name.text), Is.EqualTo(new[] { "hero0", "hero1" }));

            _stage.Sim.Disband(first);
            _stage.Refresh();
            Assert.That(_stage.Shown, Is.EqualTo(new[] { entries[0] }), "the first entry shows the other group");
            Assert.That(entries[0].Group, Is.EqualTo(second));
            Assert.That(_stage.MembersOf(entries[0]).Select(entry => entry.Name.text), Is.EqualTo(new[] { "hero2", "hero3", "hero4" }));

            _stage.Sim.MoveMember(_stage.Member(second, 0), Entity.Null);
            _stage.CreateGroup(1);
            _stage.Refresh();
            Assert.That(_stage.Shown, Is.EqualTo(entries), "both again, none made anew");
            Assert.That(_stage.View.Groups, Has.Count.EqualTo(2));
            Assert.That(_stage.MembersOf(entries[0]).Select(entry => entry.Name.text), Is.EqualTo(new[] { "hero3", "hero4" }));
            Assert.That(_stage.MembersOf(entries[1]), Has.Length.EqualTo(1));
        }

        [Test]
        public void DeadMark_CombatIcon_WatchedFrame_Shown()
        {
            var away = _stage.CreateGroup(2, "arena");
            _stage.CreateGroup(1);
            _stage.Sim.Rename(away, "Scouts");
            _stage.Refresh();
            var entry = _stage.Shown[0];
            var home = _stage.Shown[1];
            Assert.That(entry.Name.text, Is.EqualTo("Scouts"));
            Assert.That(home.Place.text, Is.EqualTo("Village"));
            Assert.That(entry.Place.text, Is.Not.Empty.And.Not.EqualTo("Village"));
            AssertLook(entry, isWatched: false, inCombat: false);

            var rat = _stage.Sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
            _stage.Sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = _stage.Member(away, 0) });
            _stage.Sim.RequestDamage(_stage.Member(away, 1), 100000);
            _stage.Sim.Observe(away);
            _stage.Refresh();
            AssertLook(entry, isWatched: true, inCombat: true);
            AssertLook(home, isWatched: false, inCombat: false);
            var members = _stage.MembersOf(entry);
            Assert.That(members.Select(member => member.Dead.enabled), Is.EqualTo(new[] { false, true }));
            Assert.That(members.Select(member => member.HealthFill.fillAmount), Is.EqualTo(new[] { 1f, 0f }));

            _stage.Sim.Recall(away);
            _stage.Refresh();
            AssertLook(entry, isWatched: false, inCombat: false);
            Assert.That(entry.Place.text, Is.EqualTo("Village"));
            Assert.That(members[1].Dead.enabled, Is.False);
        }

        [Test]
        public void HealthBar_ShowsTheShare()
        {
            var group = _stage.CreateGroup(1, "arena");
            _stage.Sim.RequestDamage(_stage.Member(group, 0), 7);
            _stage.Sim.Tick();
            _stage.Refresh();

            var member = _stage.MembersOf(_stage.Shown[0])[0];
            Assert.That(member.Drawn.Health, Is.LessThan(member.Drawn.MaxHealth));
            Assert.That(member.HealthFill.fillAmount, Is.EqualTo((float)member.Drawn.Health / member.Drawn.MaxHealth));
        }

        [Test]
        public void Member_ManaBar_Share()
        {
            var group = _stage.CreateGroup(1, "arena");
            _stage.Refresh();
            var member = _stage.MembersOf(_stage.Shown[0])[0];
            Assert.That(member.ManaFill.fillAmount, Is.EqualTo(1f), "full on arrival");

            _stage.Sim.EntityManager.SetComponentData(_stage.Member(group, 0), new Mana { Current = 40 });
            _stage.Refresh();

            Assert.That((member.Drawn.Mana, member.Drawn.MaxMana), Is.EqualTo((40, 100)));
            Assert.That(member.ManaFill.fillAmount, Is.EqualTo(0.4f));
            Assert.That(member.HealthFill.fillAmount, Is.EqualTo(1f));
        }

        [Test]
        public void Member_Dead_ManaEmpty()
        {
            var group = _stage.CreateGroup(2, "arena");
            _stage.Refresh();
            var members = _stage.MembersOf(_stage.Shown[0]);
            Assert.That(members[1].ManaFill.fillAmount, Is.EqualTo(1f), "precondition");

            _stage.Sim.RequestDamage(_stage.Member(group, 1), 100000);
            _stage.Sim.Tick();
            _stage.Refresh();

            Assert.That(members[1].Drawn.IsDead, Is.True, "precondition");
            Assert.That(members[1].ManaFill.fillAmount, Is.Zero);
            Assert.That(members[0].ManaFill.fillAmount, Is.EqualTo(1f));
        }

        /// <summary>Said only while the inventory is there, also when it comes under the pointer.</summary>
        [Test]
        public void Member_Tooltip_InventoryHint_ComesWithTheInventory()
        {
            UseWindows();
            _stage.Ui.Training.Hidden.Add(WindowId.Inventory);
            _stage.CreateGroup(1, "arena");
            _stage.Refresh();
            _stage.Hover(_stage.MembersOf(_stage.Shown[0])[0]);
            Assert.That(_stage.Tooltip.Description.text, Does.EndWith("\nMana: 100/100"));

            _stage.Ui.Training.Hidden.Clear();
            _stage.Refresh();

            Assert.That(_stage.Tooltip.Description.text, Does.EndWith("\nRight click: inventory"));
        }

        /// <summary>Under the health; a change of the mana alone reaches the shown tooltip.</summary>
        [Test]
        public void Member_Tooltip_HasMana()
        {
            UseWindows();
            var group = _stage.CreateGroup(1, "arena");
            _stage.Refresh();
            var member = _stage.MembersOf(_stage.Shown[0])[0];
            _stage.Hover(member);
            int health = member.Drawn.MaxHealth;
            Assert.That(_stage.Tooltip.Description.text, Does.EndWith($"\nHealth: {health}/{health}\nMana: 100/100\nRight click: inventory"));

            _stage.Sim.EntityManager.SetComponentData(_stage.Member(group, 0), new Mana { Current = 40 });
            _stage.Refresh();

            Assert.That(_stage.Tooltip.Description.text, Does.EndWith($"\nHealth: {health}/{health}\nMana: 40/100\nRight click: inventory"));
        }

        [Test]
        public void Place_InTheTextColor()
        {
            _stage.CreateGroup(1);
            _stage.Refresh();

            Assert.That(_stage.Shown[0].Place.color, Is.EqualTo(_stage.Ui.Config.TextColor));
        }

        [Test]
        public void IconButtons_SayWhatTheyDo()
        {
            foreach (var (button, name) in new[] { (_stage.View.HubButton, "Village"), (_stage.View.GroupsButton, "Groups") })
            {
                _stage.Hover(button);
                Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True, name);
                Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(name));
                Assert.That(_stage.Tooltip.Description.text, Is.Not.Empty, name);
                var panel = (RectTransform)_stage.View.transform;
                var tooltip = (RectTransform)_stage.Tooltip.transform;
                Assert.That(tooltip.TransformPoint(tooltip.rect.min).x, Is.GreaterThanOrEqualTo(panel.TransformPoint(panel.rect.max).x), "right of the panel");

                _stage.Leave(button);
                Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False, name);
            }
        }

        /// <summary>
        /// The gold is on the top bar: the header has its four buttons where the manifest's groupPanel.header puts them, the mark over
        /// the Quests button's top right; at 960x540 all are within the panel but the last, the wiki's, which passes it by 6.
        /// </summary>
        [Test]
        public void Header_HasNoGold_HubGroupsQuestsWiki()
        {
            var view = _stage.View;
            var header = view.HubButton.transform.parent;
            var block = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["groupPanel"]!["header"]!;
            ((RectTransform)_stage.Ui.Canvas.transform).sizeDelta = new Vector2(960f, 540f);
            Canvas.ForceUpdateCanvases();

            Assert.That(header.Cast<Transform>().Select(child => child.name), Is.EqualTo(new[] { view.ToolButton.name, view.HubButton.name, view.GroupsButton.name, view.QuestsButton.name, view.WikiButton.name }));
            Assert.That(view.ToolButton.gameObject.activeSelf, Is.False, "the dev tools' wrench, which only they show");
            var buttons = new[] { view.HubButton, view.GroupsButton, view.QuestsButton, view.WikiButton };
            float pitch = (float)block["buttonPitch"]!;
            var panel = (RectTransform)view.transform;
            for (int i = 0; i < buttons.Length; i++)
            {
                var rect = (RectTransform)buttons[i].transform;
                Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2((float)block["buttonX"]! + i * pitch, -(float)block["buttonY"]!)), buttons[i].name);
                var held = Bounds(panel);
                held.xMax += buttons[i] == view.WikiButton ? 6f : 0f;
                Assert.That(Holds(held, Bounds(rect)), Is.True, $"{buttons[i].name} within the panel");
            }

            Assert.That(Bounds(view.WikiButton).xMax, Is.EqualTo(Bounds(panel).xMax + 6f).Within(0.01f));
            Assert.That(view.QuestsButton.image.sprite.name, Is.EqualTo("button_quests"));
            var wiki = view.WikiButton;
            Assert.That(new[] { wiki.image.sprite, wiki.spriteState.highlightedSprite, wiki.spriteState.pressedSprite, wiki.spriteState.disabledSprite }.Select(sprite => sprite.name), Is.EqualTo(new[] { "button_wiki", "button_wiki_hover", "button_wiki_pressed", "button_wiki_disabled" }));
            var mark = block["mark"]!;
            Assert.That(view.QuestsMark.transform.parent, Is.SameAs(view.QuestsButton.transform));
            Assert.That(view.QuestsMark.rectTransform.anchoredPosition, Is.EqualTo(new Vector2((float)mark["x"]!, -(float)mark["y"]!)));
            Assert.That(view.QuestsMark.sprite.name, Is.EqualTo((string)mark["sprite"]!));
            Assert.That(view.QuestsMark.raycastTarget, Is.False, "decoration");
            Assert.That(view.GetComponentsInChildren<Image>(true).Where(image => image.sprite != null && image.sprite.name == "icon_gold"), Is.Empty);
            Assert.That(view.GetComponentsInChildren<TMP_Text>(true).Select(text => text.name), Has.None.EqualTo("Gold"));
        }

        /// <summary>
        /// Decision 72: the dev tools' wrench is hidden until they show it; then it stands first, where the manifest's
        /// groupPanel.header.tool says, and the other buttons (the quests mark with its button) move one
        /// pitch right. Shown once: a second call moves nothing more.
        /// </summary>
        [Test]
        public void Wrench_HiddenByDefault_ShowToolPutsItFirst_TheOthersAndMarkMoveOnePitch_TooltipNamesKey()
        {
            var view = _stage.View;
            var block = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["groupPanel"]!["header"]!;
            var tool = block["tool"]!;
            var sprites = tool["sprites"]!.Select(name => (string)name!).ToArray();
            Assert.That(view.ToolButton.gameObject.activeSelf, Is.False, "a release build never shows it");
            Assert.That(new[] { view.ToolButton.image.sprite.name, view.ToolButton.spriteState.highlightedSprite.name, view.ToolButton.spriteState.pressedSprite.name }, Is.EqualTo(sprites));
            Assert.That(((RectTransform)view.ToolButton.transform).rect.size, Is.EqualTo(((RectTransform)view.HubButton.transform).rect.size), "as big as the hub button (Yura, 2026-12-18)");
            float markOffset = Bounds(view.QuestsMark).xMin - Bounds(view.QuestsButton).xMin;
            int clicks = 0;

            _stage.Controller.ShowTool(() => clicks++);
            _stage.Controller.ShowTool(() => clicks++);

            Assert.That(view.ToolButton.gameObject.activeSelf, Is.True);
            var buttons = new[] { view.ToolButton, view.HubButton, view.GroupsButton, view.QuestsButton, view.WikiButton };
            for (int i = 0; i < buttons.Length; i++)
            {
                var place = new Vector2((float)tool["x"]! + i * (float)block["buttonPitch"]!, -(float)tool["y"]!);
                Assert.That(((RectTransform)buttons[i].transform).anchoredPosition, Is.EqualTo(place), buttons[i].name);
            }

            Assert.That(Bounds(view.QuestsMark).xMin - Bounds(view.QuestsButton).xMin, Is.EqualTo(markOffset).Within(0.01f), "the mark goes with its button");
            _stage.Click(view.ToolButton);
            Assert.That(clicks, Is.EqualTo(1));

            _stage.Hover(view.ToolButton);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Debug"), "no key before the input starts");
            _stage.Leave(view.ToolButton);
            _stage.Controls.Start();
            _stage.Controller.NameKeys();
            _stage.Hover(view.ToolButton);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo($"Debug ({_stage.Keys.Of(_stage.Controls.Actions!.Ui.OpenDebug)})"));
            Assert.That(_stage.Keys.Of(_stage.Controls.Actions.Ui.OpenDebug), Is.Not.Empty);
            Assert.That(_stage.Tooltip.Description.text, Is.Not.Empty);
        }

        /// <summary>The header's tooltips cover none of its buttons: they stand right of the last one, which reaches past the panel, the wrench shown or not.</summary>
        [Test]
        public void HeaderTips_RightOfTheLastButton()
        {
            var view = _stage.View;
            ((RectTransform)_stage.Ui.Canvas.transform).sizeDelta = new Vector2(960f, 540f);
            Canvas.ForceUpdateCanvases();
            float gap = _stage.Ui.Config.TooltipGap;

            view.ShowWikiButton(true);

            AssertTipsAt(Bounds(view.WikiButton).xMax + gap, view.HubButton, view.GroupsButton, view.QuestsButton, view.WikiButton);

            _stage.Controller.ShowTool(() => { });

            Assert.That(Bounds(view.WikiButton).xMax, Is.EqualTo(Bounds(view).xMax + 40f).Within(0.01f), "precondition: moved on");
            AssertTipsAt(Bounds(view.WikiButton).xMax + gap, view.ToolButton, view.HubButton, view.GroupsButton, view.QuestsButton, view.WikiButton);
        }

        [Test]
        public void WikiButton_TooltipNamesItsKey()
        {
            _stage.Controls.Start();
            _stage.Controller.NameKeys();
            _stage.View.ShowWikiButton(true);

            _stage.Hover(_stage.View.WikiButton);

            Assert.That((_stage.Tooltip.Name.text, _stage.Tooltip.Description.text), Is.EqualTo(("Wiki (B)", "Open or close the wiki: enemies and items.")));
        }

        /// <summary>
        /// Decision 39: the Quests button's tooltip names J; its mark shows while a taken quest is ready to claim, with the
        /// window closed (the shared read runs anyway), and is drawn only when that changes.
        /// </summary>
        [Test]
        public void QuestsButton_TooltipNamesKey_MarkWhileAnyReady_WindowClosed_DrawnOnlyOnChange()
        {
            _stage.Controls.Start();
            _stage.Controller.NameKeys();
            _stage.Sim.Tick();
            _stage.Refresh();
            var mark = _stage.View.QuestsMark;

            _stage.Hover(_stage.View.QuestsButton);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Quests (J)"));
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo("Open or close the quests window."));
            _stage.Leave(_stage.View.QuestsButton);
            Assert.That(mark.gameObject.activeSelf, Is.False, "nothing ready");

            var hero = _stage.Sim.Hire("hero", "warrior");
            _stage.Sim.SetLevel(hero, 3);
            _stage.Sim.TakeQuest("veteran");
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That(mark.gameObject.activeSelf, Is.True, "veteran is ready");
            Assert.That(_stage.Windows.IsOpen(Pit.UI.Windowing.WindowId.Quests), Is.False, "with the window closed");

            // A mark any write would undo.
            mark.gameObject.SetActive(false);
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That(mark.gameObject.activeSelf, Is.False, "unchanged: not drawn again");

            mark.gameObject.SetActive(true);
            _stage.Sim.TurnInQuest("veteran");
            _stage.Refresh();
            Assert.That(mark.gameObject.activeSelf, Is.False, "claimed: nothing ready");
        }

        /// <summary>The key comes from the input actions; Hub has none, so its title stays bare.</summary>
        [Test]
        public void GroupsTip_KeyFromBinding()
        {
            _stage.Controls.Start();
            _stage.Controller.NameKeys();
            _stage.Refresh();

            _stage.Hover(_stage.View.GroupsButton);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo($"Groups ({_stage.Keys.Of(_stage.Controls.Actions!.Ui.OpenGroups)})"));
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Groups (G)"));
            Assert.That(_stage.Tooltip.Description.text, Is.EqualTo("Open or close the groups window."));
            _stage.Leave(_stage.View.GroupsButton);
            _stage.Hover(_stage.View.HubButton);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Village"));
        }

        [Test]
        public void UnchangedSnapshot_WritesNothing()
        {
            var group = _stage.CreateGroup(2, "arena");
            _stage.Refresh();
            var entry = _stage.Shown[0];
            var members = _stage.MembersOf(entry);
            // Marks any write would undo.
            entry.Name.text = "mark";
            entry.Place.text = "mark";
            entry.Frame.sprite = entry.Watched;
            foreach (var member in members)
            {
                member.Name.text = "mark";
                member.HealthFill.fillAmount = 0.123f;
                member.Dead.enabled = true;
            }

            _stage.Refresh();
            Assert.That(members[0].HealthFill.fillAmount, Is.EqualTo(0.123f), "the same snapshot");

            _stage.Sim.RequestDamage(_stage.Member(group, 0), 7);
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That(members[0].HealthFill.fillAmount, Is.Not.EqualTo(0.123f), "what changed is drawn");
            Assert.That(members[1].HealthFill.fillAmount, Is.EqualTo(0.123f), "the rest is not written");
            Assert.That(members.Select(member => member.Name.text), Has.All.EqualTo("mark"));
            Assert.That(members.Select(member => member.Dead.enabled), Has.All.True);
            Assert.That(entry.Name.text, Is.EqualTo("mark"));
            Assert.That(entry.Place.text, Is.EqualTo("mark"));
            Assert.That(entry.Frame.sprite, Is.SameAs(entry.Watched));
        }

        [Test]
        public void ManyGroups_Scrolls_FitsAt768()
        {
            var canvas = (RectTransform)_stage.Ui.Canvas.transform;
            canvas.sizeDelta = new Vector2(1366f, 768f);
            for (int i = 0; i < 12; i++)
            {
                _stage.CreateGroup(4);
            }

            _stage.Refresh();
            LayOut();
            var scroll = _stage.View.Scroll;
            var panel = Bounds(_stage.View);
            var screen = Bounds(canvas);
            Assert.That(panel.xMin - screen.xMin, Is.EqualTo(4f).Within(0.01f));
            Assert.That(panel.width, Is.EqualTo(128f).Within(0.01f));
            Assert.That(screen.yMax - panel.yMax, Is.EqualTo(4f).Within(0.01f));
            Assert.That(panel.yMin - screen.yMin, Is.EqualTo(_stage.BarHeight + 4f).Within(0.01f));

            Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height), "they don't fit, so they scroll");
            Assert.That(scroll.verticalScrollbar.gameObject.activeInHierarchy, Is.True);
            var view = Bounds(scroll.viewport);
            Assert.That(view.xMin >= panel.xMin && view.xMax <= panel.xMax && view.yMin >= panel.yMin - 0.01f, Is.True, "the list is inside the panel");
            foreach (var entry in _stage.Shown)
            {
                Assert.That(Bounds(entry).xMin, Is.GreaterThanOrEqualTo(view.xMin - 0.01f));
                Assert.That(Bounds(entry).xMax, Is.LessThanOrEqualTo(view.xMax + 0.01f));
            }

            scroll.verticalNormalizedPosition = 0f;
            Assert.That(Bounds(_stage.Shown[11]).yMin, Is.GreaterThanOrEqualTo(view.yMin - 0.5f), "the last one can be reached");
        }

        /// <summary>The canvas of 1920x1080, the screen the interface is designed for.</summary>
        [Test]
        public void ThreeGroupsOfFour_FitAt1080_WithoutScrolling()
        {
            ((RectTransform)_stage.Ui.Canvas.transform).sizeDelta = new Vector2(960f, 540f);
            for (int i = 0; i < 3; i++)
            {
                _stage.CreateGroup(4);
            }

            _stage.Refresh();
            LayOut();
            LayOut();

            var view = Bounds(_stage.View.Scroll.viewport);
            foreach (var entry in _stage.Shown)
            {
                Assert.That(Holds(view, Bounds(entry)), Is.True, $"{Bounds(entry)} in {view}");
            }

            Assert.That(_stage.View.Scroll.content.rect.height, Is.LessThanOrEqualTo(_stage.View.Scroll.viewport.rect.height), "nothing to scroll");
            Assert.That(Bounds(_stage.View).yMin - Bounds(_stage.Ui.Canvas).yMin, Is.GreaterThanOrEqualTo(_stage.BarHeight), "over the bar");
        }

        /// <summary>A line is lower than the font's own, so what is drawn counts: the tallest letters stay in their line's box.</summary>
        [Test]
        public void Texts_NotCutVertically()
        {
            _stage.CreateGroup(1);
            _stage.Refresh();
            LayOut();
            var entry = _stage.Shown[0];
            var member = _stage.MembersOf(entry)[0];
            foreach (var text in new[] { entry.Name, entry.Place, member.Name })
            {
                text.SetText("Agj(|)");
                text.ForceMeshUpdate();
                Assert.That(text.textInfo.characterCount, Is.EqualTo(6), $"{text.name} is drawn whole");
                var glyphs = text.textInfo.characterInfo.Take(6).Select(info => info.textElement.glyph.metrics).ToArray();
                float top = glyphs.Max(glyph => glyph.horizontalBearingY);
                float bottom = glyphs.Min(glyph => glyph.horizontalBearingY - glyph.height);
                Assert.That(top - bottom, Is.InRange(7f, text.rectTransform.rect.height), text.name);
            }

            Assert.That(Bounds(member.Name).yMin, Is.GreaterThanOrEqualTo(Bounds(member.HealthFill.transform.parent).yMax), "over the health bar");
        }

        /// <summary>As a drag of the scrollbar does: the list stops on a whole unit, so its texts stay on whole pixels.</summary>
        [Test]
        public void Scrolled_ListOnWholePixels()
        {
            for (int i = 0; i < 12; i++)
            {
                _stage.CreateGroup(4);
            }

            _stage.Refresh();
            LayOut();
            foreach (float place in new[] { 0.37f, 0.371f, 0.9f })
            {
                _stage.View.Scroll.verticalNormalizedPosition = place;

                float y = _stage.View.Scroll.content.anchoredPosition.y;
                Assert.That(y, Is.GreaterThan(10f), "precondition: scrolled");
                Assert.That(y, Is.EqualTo(Mathf.Round(y)), $"at {place}");
            }
        }

        [Test]
        public void GroupPanel_NoAllocationSteadyState()
        {
            var away = _stage.CreateGroup(4, "arena");
            _stage.CreateGroup(4);
            _stage.Sim.Observe(away);
            for (int i = 0; i < 4; i++)
            {
                _stage.AddEffect(_stage.Member(away, i), "poison", 4000);
                _stage.AddEffect(_stage.Member(away, i), "rage_fx", 4000);
            }

            var hurt = _stage.Member(away, 1);
            RefreshFrames(hurt, 60);

            Assert.That(() => RefreshFrames(hurt, 40), Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Hover_TooltipBesideThePanel_FollowsTheMember_GoneWithIt()
        {
            UseWindows();
            var group = _stage.CreateGroup(2, "arena");
            _stage.Refresh();
            LayOut();
            var member = _stage.MembersOf(_stage.Shown[0])[1];
            var tooltip = _stage.Tooltip;

            _stage.Hover(member);
            Assert.That(tooltip.gameObject.activeSelf, Is.True);
            Assert.That(tooltip.Name.text, Is.EqualTo("hero1"));
            int max = member.Drawn.MaxHealth;
            Assert.That(default(DrawnText).Of(tooltip.Description), Is.EqualTo($"{member.Drawn.ClassName}, level 1\nExperience: 0/{member.Drawn.XpToNext}\nHealth: {max}/{max}\nMana: 100/100\nRight click: inventory"));
            Assert.That(Bounds(tooltip).xMin, Is.GreaterThanOrEqualTo(Bounds(_stage.View).xMax));

            _stage.Sim.RequestDamage(_stage.Member(group, 1), 7);
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That(member.Drawn.Health, Is.LessThan(max));
            Assert.That(tooltip.Description.text, Does.EndWith($"Health: {member.Drawn.Health}/{max}\nMana: 100/100\nRight click: inventory"));
            _stage.Sim.RequestDamage(_stage.Member(group, 1), 100000);
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That(tooltip.Description.text, Does.EndWith("\nDead\nRight click: inventory"));

            _stage.Sim.Recall(group);
            _stage.Sim.Disband(group);
            _stage.Refresh();
            Assert.That(tooltip.gameObject.activeSelf, Is.False);

            _stage.CreateGroup(1);
            _stage.Refresh();
            var other = _stage.MembersOf(_stage.Shown[0])[0];
            _stage.Hover(other);
            Assert.That(tooltip.gameObject.activeSelf, Is.True);
            ExecuteEvents.Execute(other.gameObject, new PointerEventData(null), ExecuteEvents.pointerExitHandler);
            Assert.That(tooltip.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void MemberEntry_ClassIconNameHealth_ManaUnderIt()
        {
            _stage.CreateGroup(2);
            _stage.Refresh();
            LayOut();
            var member = _stage.MembersOf(_stage.Shown[0])[1];
            var icon = Bounds(member.ClassIcon);
            var name = Bounds(member.Name);
            var health = Bounds(member.HealthFill.transform.parent);
            var mana = Bounds(member.ManaFill.transform.parent);

            Assert.That(member.ClassIcon.enabled, Is.True);
            Assert.That(member.ClassIcon.sprite, Is.Not.Null);
            Assert.That(member.ClassIcon.sprite, Is.SameAs(_stage.Assets.ClassIcon(member.Drawn.ClassId)));
            Assert.That(icon.xMax, Is.LessThan(name.xMin), "the icon on the left");
            Assert.That(icon.xMax, Is.LessThan(health.xMin));
            Assert.That(name.center.y, Is.GreaterThan(health.yMax), "the name over the bar");
            Assert.That(mana.yMax, Is.LessThan(health.yMin), "the mana bar under it");
            Assert.That(mana.size, Is.EqualTo(health.size));
            Assert.That(Holds(Bounds(member), mana), Is.True);
            Assert.That(Bounds(member.ManaFill).size, Is.EqualTo(Bounds(member.HealthFill).size));
            // The thin art, whose rows are whole pixels at this height.
            Assert.That((member.HealthFill.sprite.name, member.ManaFill.sprite.name), Is.EqualTo(("bar_health_small", "bar_mana_small")));
            foreach (var fill in new[] { member.HealthFill, member.ManaFill })
            {
                Assert.That(fill.transform.parent.GetComponent<Image>().sprite.name, Is.EqualTo("bar_back_small"));
            }

            Assert.That(member.ManaFill.transform.parent.GetComponentsInChildren<Graphic>(true).Select(graphic => graphic.raycastTarget), Has.All.False, "the entry's button takes the pointer");

            // The dead mark's picture is empty in its first and last rows.
            float jaw = Bounds(member.Dead).yMin + 1f;
            Assert.That(jaw, Is.GreaterThanOrEqualTo(health.yMax), "over the health bar");
            float skull = Bounds(_stage.MembersOf(_stage.Shown[0])[0].Dead).yMax - 1f;
            Assert.That(skull, Is.LessThanOrEqualTo(Bounds(_stage.Shown[0].Combat).yMin), "under the combat icon");
        }

        [Test]
        public void MemberTooltip_ShowsXp()
        {
            var group = _stage.CreateGroup(1);
            var hero = _stage.Member(group, 0);
            var character = _stage.Sim.EntityManager.GetComponentData<Character>(hero);
            character.Xp = 61;
            _stage.Sim.EntityManager.SetComponentData(hero, character);
            _stage.Refresh();

            _stage.Hover(_stage.MembersOf(_stage.Shown[0])[0]);

            long needed = _stage.Sim.GetSingleton<LevelingRules>().CalculateXpToNextLevel(1);
            Assert.That(default(DrawnText).Of(_stage.Tooltip.Description), Does.StartWith("Warrior, level 1\n").And.Contain($"Experience: 61/{needed}\nHealth: "));
            character.Xp = 62;
            _stage.Sim.EntityManager.SetComponentData(hero, character);
            _stage.Refresh();
            Assert.That(_stage.Tooltip.Description.text, Does.Contain($"62/{needed}"), "it follows");
        }

        [Test]
        public void Crown_OnLeader_FollowsGroupLeaders()
        {
            var group = _stage.CreateGroup(3, "arena");
            _stage.Refresh();
            var members = _stage.MembersOf(_stage.Shown[0]);
            Assert.That(members.Select(member => member.Leader.Crown.enabled), Is.EqualTo(new[] { true, false, false }));
            float crowned = members[0].Name.rectTransform.offsetMin.x;
            float plain = members[1].Name.rectTransform.offsetMin.x;
            Assert.That(crowned, Is.EqualTo(plain + members[0].Leader.Shift));

            _stage.Sim.RequestDamage(_stage.Member(group, 0), 100000);
            _stage.Sim.Tick();
            _stage.Refresh();

            Assert.That(members.Select(member => member.Leader.Crown.enabled), Is.EqualTo(new[] { false, true, false }), "the first one is dead");
            Assert.That(members[0].Name.rectTransform.offsetMin.x, Is.EqualTo(plain));
            Assert.That(members[1].Name.rectTransform.offsetMin.x, Is.EqualTo(crowned));
        }

        [Test]
        public void EffectsRow_ShowsActiveEffects_BuffDebuffFrames()
        {
            var group = _stage.CreateGroup(2, "arena");
            _stage.AddEffect(_stage.Member(group, 1), "battle_cry_fx", 90);
            _stage.AddEffect(_stage.Member(group, 1), "poison", 40);
            _stage.Refresh();
            LayOut();
            var entry = _stage.Shown[0];
            Assert.That(entry.EffectRows, Has.Count.EqualTo(2));
            Assert.That(IconsOf(entry.EffectRows[0]), Is.Empty);

            var row = entry.EffectRows[1];
            var icons = IconsOf(row);
            Assert.That(icons.Select(icon => icon.Icon.sprite), Is.EqualTo(new[] { _stage.Assets.EffectIcon(new ContentId("battle_cry_fx")), _stage.Assets.EffectIcon(new ContentId("poison")) }));
            Assert.That(icons.Select(icon => icon.Icon.sprite != null), Has.All.True);
            Assert.That(icons.Select(icon => icon.Frame.sprite), Is.EqualTo(new[] { icons[0].Buff, icons[0].Debuff }));
            Assert.That(icons[0].Buff, Is.Not.SameAs(icons[0].Debuff));
            foreach (var icon in icons)
            {
                var layers = new[] { icon.Back.transform, icon.Icon.transform, icon.Frame.transform };
                Assert.That(layers.Select(layer => layer.parent), Has.All.SameAs(icon.transform));
                Assert.That(layers.Select(layer => layer.GetSiblingIndex()), Is.EqualTo(new[] { 0, 1, 2 }), "the ground behind, the frame's ring over the picture");
                Assert.That(icon.Back.color.a, Is.EqualTo(1f), "the map doesn't show through");
                Assert.That(Holds(Bounds(icon.Back), Bounds(icon.Icon)), Is.True);
            }

            Assert.That(row.More.gameObject.activeInHierarchy, Is.False);

            var member = Bounds(_stage.MembersOf(entry)[1]);
            var layout = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["groupPanel"]!["entry"]!["member"]!["effects"]!;
            Assert.That(Bounds(icons[0].Frame).xMin - Bounds(_stage.View).xMax, Is.EqualTo(2f).Within(0.01f), "right of the panel");
            Assert.That(Bounds(icons[1].Frame).xMin - Bounds(icons[0].Frame).xMin, Is.EqualTo((float)layout["pitch"]!).Within(0.01f));
            Assert.That(Bounds(icons[0].Frame).size, Is.EqualTo(new Vector2((float)layout["size"]!, (float)layout["size"]!)));
            Assert.That(member.yMax - Bounds(icons[0].Frame).yMax, Is.EqualTo((float)layout["y"]!).Within(0.01f), "beside its member");

            _stage.Sim.EntityManager.GetBuffer<ActiveEffect>(_stage.Member(group, 1)).RemoveAt(0);
            _stage.Refresh();
            Assert.That(IconsOf(row).Select(icon => icon.Frame.sprite), Is.EqualTo(new[] { icons[0].Debuff }));
            _stage.Sim.Recall(group);
            _stage.Refresh();
            Assert.That(IconsOf(row), Is.Empty);
        }

        /// <summary>The list's mask lets that room through.</summary>
        [Test]
        public void EffectsWidth_HoldsTheIconsAndTheNumberOfTheOthers()
        {
            var config = _stage.Ui.Config;

            Assert.That(config.GroupEffectsWidth, Is.GreaterThan(config.MaxEffectIcons * config.EffectIconPitch));
        }

        [Test]
        public void EffectsRow_OverflowShowsPlusN()
        {
            _stage.Ui.Config.MaxEffectIcons = 2;
            var group = _stage.CreateGroup(1, "arena");
            var hero = _stage.Member(group, 0);
            foreach (string key in new[] { "battle_cry_fx", "poison", "rage_fx", "battle_cry_fx" })
            {
                _stage.AddEffect(hero, key, 90);
            }

            _stage.Refresh();
            LayOut();
            var row = _stage.Shown[0].EffectRows[0];
            var icons = IconsOf(row);
            Assert.That(icons, Has.Length.EqualTo(2));
            Assert.That(row.More.gameObject.activeInHierarchy, Is.True);
            Assert.That(row.More.text, Is.EqualTo("+2"));
            Assert.That(Bounds(row.More).xMin, Is.GreaterThanOrEqualTo(Bounds(icons[1].Frame).xMax));

            _stage.Sim.EntityManager.GetBuffer<ActiveEffect>(hero).RemoveRange(0, 2);
            _stage.Refresh();
            Assert.That(IconsOf(row), Has.Length.EqualTo(2));
            Assert.That(row.More.gameObject.activeInHierarchy, Is.False);
        }

        /// <summary>One switch per group, kept while the game runs.</summary>
        [Test]
        public void EffectsToggle_HidesAndShows_PerGroup()
        {
            var first = _stage.CreateGroup(1, "arena");
            var second = _stage.CreateGroup(1, "arena");
            foreach (var group in new[] { first, second })
            {
                _stage.AddEffect(_stage.Member(group, 0), "poison", 4000);
            }

            _stage.Refresh();
            var entry = _stage.Shown[0];
            var other = _stage.Shown[1];
            Assert.That(entry.EffectRows, Has.Count.EqualTo(1));
            Assert.That(IconsOf(entry.EffectRows[0]), Has.Length.EqualTo(1), "shown at first");
            Assert.That(entry.Effects.Control.image.sprite, Is.SameAs(entry.Effects.On));

            _stage.Click(entry.Effects);
            _stage.Refresh();
            Assert.That(IconsOf(entry.EffectRows[0]), Is.Empty);
            Assert.That(entry.Effects.Control.image.sprite, Is.SameAs(entry.Effects.Off));
            Assert.That(IconsOf(other.EffectRows[0]), Has.Length.EqualTo(1), "the other group's stay");
            Assert.That(_stage.Orders.Sent, Is.Empty, "the group isn't watched for it");

            // The first entry shows the other group now.
            _stage.Sim.Recall(first);
            _stage.Sim.Disband(first);
            _stage.Refresh();
            Assert.That(IconsOf(entry.EffectRows[0]), Has.Length.EqualTo(1));
            Assert.That(entry.Effects.Control.image.sprite, Is.SameAs(entry.Effects.On));

            _stage.Click(entry.Effects);
            _stage.Refresh();
            _stage.Click(entry.Effects);
            _stage.Refresh();
            Assert.That(IconsOf(entry.EffectRows[0]), Has.Length.EqualTo(1));
        }

        [Test]
        public void SmallButtons_SayWhatTheyDo()
        {
            _stage.CreateGroup(1);
            _stage.Refresh();
            var entry = _stage.Shown[0];

            _stage.Hover(entry.GearButton);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Settings"));
            _stage.Leave(entry.GearButton);
            _stage.Hover(entry.Effects);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Effects"));
            string hides = _stage.Tooltip.Description.text;
            _stage.Click(entry.Effects);
            _stage.Refresh();
            Assert.That(_stage.Tooltip.Description.text, Is.Not.EqualTo(hides), "it says what the next click does");
        }

        /// <summary>The list masks and scrolls them with its members, and nothing but an icon takes the pointer out there.</summary>
        [Test]
        public void EffectIcons_ScrollWithTheList_HitOnlyWhereTheyShow()
        {
            for (int i = 0; i < 12; i++)
            {
                var group = _stage.CreateGroup(4, "arena");
                _stage.AddEffect(_stage.Member(group, 0), "poison", 4000);
            }

            _stage.Refresh();
            LayOut();
            Assert.That(_stage.Shown[0].EffectRows, Is.Not.Empty);
            var top = IconsOf(_stage.Shown[0].EffectRows[0])[0];
            var bottom = IconsOf(_stage.Shown[11].EffectRows[0])[0];
            Assert.That(IsHit(top.Back), Is.True);
            Assert.That(IsHit(bottom.Back), Is.False, "below the list");
            float before = Bounds(top.Frame).yMin;
            float member = Bounds(_stage.MembersOf(_stage.Shown[0])[0]).yMin;

            _stage.View.Scroll.verticalNormalizedPosition = 0f;

            Assert.That(IsHit(top.Back), Is.False, "scrolled away");
            Assert.That(IsHit(bottom.Back), Is.True);
            Assert.That(Bounds(top.Frame).yMin - before, Is.EqualTo(Bounds(_stage.MembersOf(_stage.Shown[0])[0]).yMin - member).Within(0.01f), "as far as its member");
            float edge = Bounds(_stage.View).xMax;
            var outside = _stage.View.GetComponentsInChildren<Graphic>(true).Where(graphic => graphic.raycastTarget && graphic != _stage.View.WikiButton.image && Bounds(graphic).xMax > edge + 0.01f);
            Assert.That(outside.Select(graphic => graphic.GetComponentInParent<EffectIconView>(true) != null), Has.All.True, "but for the wiki's button, only icons take the pointer right of the panel");
        }

        [Test]
        public void EffectIcon_TooltipNameAndTimeLeft()
        {
            var group = _stage.CreateGroup(1, "arena");
            var hero = _stage.Member(group, 0);
            _stage.AddEffect(hero, "poison", 41);
            _stage.Refresh();
            LayOut();
            Assert.That(_stage.Shown[0].EffectRows, Is.Not.Empty);
            var icon = IconsOf(_stage.Shown[0].EffectRows[0])[0];

            _stage.Hover(icon);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Poison"));
            Assert.That(_stage.Tooltip.Description.text, Does.EndWith("5 s left"));
            Assert.That(Bounds(_stage.Tooltip).xMin, Is.GreaterThanOrEqualTo(Bounds(icon.Frame).xMax));

            var effects = _stage.Sim.EntityManager.GetBuffer<ActiveEffect>(hero);
            effects[0] = new ActiveEffect { EffectId = effects[0].EffectId, RemainingTicks = 10, Level = 1, PowerPercent = 100 };
            _stage.Refresh();
            Assert.That(_stage.Tooltip.Description.text, Does.EndWith("1 s left"), "it counts down");
            _stage.Click(icon);
            Assert.That(_stage.Orders.Sent, Is.Empty);

            _stage.Sim.EntityManager.GetBuffer<ActiveEffect>(hero).Clear();
            _stage.Refresh();
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False, "gone with the effect");
        }

        /// <summary>The effect's description, what it does from the content, then the time left.</summary>
        [Test]
        public void EffectTip_PoisonSaysDamagePerSecond()
        {
            var group = _stage.CreateGroup(1, "arena");
            _stage.AddEffect(_stage.Member(group, 0), "poison", 41, hitDamage: 3);
            _stage.Refresh();
            LayOut();
            var icon = IconsOf(_stage.Shown[0].EffectRows[0])[0];

            _stage.Hover(icon);

            string description = _stage.Assets.EffectDescription(new ContentId("poison"));
            Assert.That(description, Is.Not.Empty, "precondition");
            Assert.That(default(DrawnText).Of(_stage.Tooltip.Description), Is.EqualTo($"{description}\nPhysical damage 3 per second\n5 s left"));
        }

        /// <summary>A stronger archer's bleeding in place of the first one's: the open tooltip says the new damage (Plan 07 M1).</summary>
        [Test]
        public void EffectTip_AnotherSourcesHit_SaysTheNewDamage()
        {
            var hero = _stage.Member(_stage.CreateGroup(1, "arena"), 0);
            _stage.AddEffect(hero, "poison", 41, hitDamage: 3);
            _stage.Refresh();
            LayOut();
            _stage.Hover(IconsOf(_stage.Shown[0].EffectRows[0])[0]);
            Assert.That(default(DrawnText).Of(_stage.Tooltip.Description), Does.EndWith("\nPhysical damage 3 per second\n5 s left"), "precondition");

            _stage.Sim.EntityManager.GetBuffer<ActiveEffect>(hero).ElementAt(0).HitDamage = PointReads.Hundredths(9);
            _stage.Refresh();

            Assert.That(default(DrawnText).Of(_stage.Tooltip.Description), Does.EndWith("\nPhysical damage 9 per second\n5 s left"));
        }

        /// <summary>A toggle's effect has no end (Plan 06 M4): it lasts while its toggle works.</summary>
        [Test]
        public void EffectTip_Endless_NoSeconds()
        {
            var group = _stage.CreateGroup(1, "arena");
            _stage.AddEffect(_stage.Member(group, 0), "battle_cry_fx", ActiveEffect.Endless);
            _stage.Refresh();
            LayOut();

            _stage.Hover(IconsOf(_stage.Shown[0].EffectRows[0])[0]);

            string text = default(DrawnText).Of(_stage.Tooltip.Description);
            Assert.That(text, Does.EndWith("\nWhile switched on"));
            Assert.That(text, Does.Not.Contain("s left"));
        }

        /// <summary>
        /// A buff tells the strength it has on the unit (Plan 06 M3): Battle cry applied at level 3, power 150, gives +30%
        /// attack where its asset says +20%.
        /// </summary>
        [Test]
        public void EffectTip_SaysTheStrengthOnTheUnit()
        {
            var group = _stage.CreateGroup(1, "arena");
            _stage.AddEffect(_stage.Member(group, 0), "battle_cry_fx", 41, powerPercent: 150);
            _stage.Refresh();
            LayOut();
            var icon = IconsOf(_stage.Shown[0].EffectRows[0])[0];

            _stage.Hover(icon);

            Assert.That(default(DrawnText).Of(_stage.Tooltip.Description), Does.EndWith("\nPhysical attack +30%\n5 s left"));
        }

        /// <summary>
        /// A hovered icon describes its effect again as its time runs and writes no string of its own: it allocates no more than
        /// the tooltip's text does when given the same body (TMP keeps a string copy of a text set in the editor only).
        /// </summary>
        [Test]
        public void EffectTip_Redescribed_AllocatesNoStringOfItsOwn()
        {
            var group = _stage.CreateGroup(1, "arena");
            _stage.AddEffect(_stage.Member(group, 0), "poison", 41, hitDamage: 3);
            _stage.Refresh();
            LayOut();
            var icon = IconsOf(_stage.Shown[0].EffectRows[0])[0];
            _stage.Hover(icon);
            var tooltip = _stage.Tooltip;
            string name = tooltip.Name.text;
            var body = new System.Text.StringBuilder(tooltip.Description.text);
            Assert.That(body.ToString(), Does.EndWith("Physical damage 3 per second\n5 s left"), "precondition");
            var rect = (RectTransform)icon.transform;

            int ownText = AllocationsOf(() => tooltip.ShowBeside(rect, rect, name, body));

            Assert.That(AllocationsOf(() => icon.Refresh()), Is.LessThanOrEqualTo(ownText));
            Assert.That(tooltip.Description.text, Is.EqualTo(body.ToString()));
        }

        /// <summary>How many allocations a warm run of the code makes on this thread.</summary>
        private int AllocationsOf(TestDelegate code)
        {
            code();
            code();
            var recorder = UnityEngine.Profiling.Recorder.Get("GC.Alloc");
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            try
            {
                code();
            }
            finally
            {
                recorder.enabled = false;
                recorder.CollectFromAllThreads();
            }

            return recorder.sampleBlockCount;
        }

        /// <summary>A member's tooltip leaves its effects to be seen.</summary>
        [Test]
        public void MemberTooltip_RightOfItsEffects()
        {
            var group = _stage.CreateGroup(1, "arena");
            _stage.AddEffect(_stage.Member(group, 0), "poison", 4000);
            _stage.AddEffect(_stage.Member(group, 0), "rage_fx", 4000);
            _stage.Refresh();
            LayOut();

            _stage.Hover(_stage.MembersOf(_stage.Shown[0])[0]);

            Assert.That(_stage.Shown[0].EffectRows, Is.Not.Empty);
            Assert.That(Bounds(_stage.Tooltip).xMin, Is.GreaterThanOrEqualTo(Bounds(IconsOf(_stage.Shown[0].EffectRows[0])[1].Frame).xMax));
        }

        [TestCase(1366f, 768f)]
        [TestCase(960f, 540f)]
        public void TitleRow_NameAndPlaceNeverOverlap(float width, float height)
        {
            // 1920x1080 is drawn at twice the size.
            ((RectTransform)_stage.Ui.Canvas.transform).sizeDelta = new Vector2(width, height);
            var group = _stage.CreateGroup(1, "arena");
            _stage.Sim.Rename(group, new string('W', FixedString32Bytes.UTF8MaxLengthInBytes));
            for (int i = 0; i < 12; i++)
            {
                // The list scrolls, so an entry is at its narrowest.
                _stage.CreateGroup(4);
            }

            var rat = _stage.Sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
            _stage.Sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = _stage.Member(group, 0) });
            _stage.Sim.Tick();
            _stage.Refresh();
            var entry = _stage.Shown[0];
            entry.Place.SetText("A faraway place with a name much too long for it");
            LayOut();
            Assert.That(entry.Combat.enabled, Is.True, "precondition: at its fullest");
            Assert.That(_stage.View.Scroll.verticalScrollbar.gameObject.activeInHierarchy, Is.True, "precondition: at its narrowest");

            var parts = new Component[] { entry.Name, entry.Place, entry.Combat, entry.GearButton, entry.Effects };
            for (int i = 0; i < parts.Length; i++)
            {
                Assert.That(Holds(Bounds(entry), Bounds(parts[i])), Is.True, $"{parts[i].name} inside the entry");
                for (int k = 0; k < i; k++)
                {
                    Assert.That(Bounds(parts[i]).Overlaps(Bounds(parts[k])), Is.False, $"{parts[i].name} and {parts[k].name}");
                }

                Assert.That(Bounds(parts[i]).yMin, Is.GreaterThanOrEqualTo(Bounds(_stage.MembersOf(entry)[0]).yMax - 0.01f), $"{parts[i].name} over the members");
            }

            foreach (var text in new[] { entry.Name, entry.Place })
            {
                text.ForceMeshUpdate();
                Assert.That(text.textInfo.characterInfo.Take(text.textInfo.characterCount).Select(info => info.character), Does.Contain('\u2026'), text.name);
                Assert.That(text.textBounds.max.x, Is.LessThanOrEqualTo(text.rectTransform.rect.xMax + 0.5f), "drawn inside its box");
            }
        }

        [Test]
        public void CutGroupName_ShownInFullByTheTooltip()
        {
            var group = _stage.CreateGroup(1);
            _stage.Refresh();
            LayOut();
            var entry = _stage.Shown[0];
            _stage.Hover(entry.Name);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False, "it fits");
            _stage.Leave(entry.Name);

            string name = new string('W', 24);
            _stage.Sim.Rename(group, name);
            _stage.Refresh();
            LayOut();
            _stage.Hover(entry.Name);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(name));
            Assert.That(entry.Name.raycastTarget, Is.True, "the pointer finds it");
        }

        [Test]
        public void LongTexts_StayInTheirBoxes()
        {
            var group = _stage.CreateGroup(2, "arena");
            _stage.Sim.Rename(group, "The long and winding name");
            _stage.Sim.EntityManager.SetComponentData(_stage.Member(group, 0), new CharacterName { Value = "A hero with a name far too long" });
            _stage.Sim.Tick();
            _stage.Refresh();
            LayOut();
            var entry = _stage.Shown[0];
            var name = _stage.MembersOf(entry)[0].Name;
            Assert.That(Bounds(name).xMax, Is.LessThan(Bounds(entry).xMax));
            foreach (var text in new[] { entry.Name, entry.Place, name })
            {
                Assert.That(text.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis), text.name);
                Assert.That(text.textWrappingMode, Is.EqualTo(TextWrappingModes.NoWrap), text.name);
            }

            name.ForceMeshUpdate();
            Assert.That(name.textInfo.characterInfo.Take(name.textInfo.characterCount).Select(info => info.character), Does.Contain('…'));
        }

        /// <summary>At scale 1 a canvas unit is a pixel: a glyph off it would draw unevenly.</summary>
        [Test]
        public void Texts_LieOnWholePixels()
        {
            _stage.CreateGroup(1);
            _stage.Refresh();
            LayOut();
            var entry = _stage.Shown[0];
            foreach (string value in new[] { "Village", "i", "Group 11", "Rat cellar" })
            {
                foreach (var text in new[] { entry.Name, entry.Place, _stage.MembersOf(entry)[0].Name })
                {
                    text.SetText(value);
                    text.ForceMeshUpdate();
                    var vertices = text.mesh.vertices;
                    for (int i = 0; i < vertices.Length; i += 4)
                    {
                        if (vertices[i] == vertices[i + 2])
                        {
                            continue;
                        }

                        var point = _stage.View.transform.InverseTransformPoint(text.transform.TransformPoint(vertices[i]));
                        Assert.That(point.x, Is.EqualTo(Mathf.Round(point.x)).Within(0.05f), $"{text.name} '{value}' x");
                        Assert.That(point.y, Is.EqualTo(Mathf.Round(point.y)).Within(0.05f), $"{text.name} '{value}' y");
                    }
                }
            }
        }

        [Test]
        public void Hand_OnMembersUnderManualControl_InTheVillageAndOut([Values] bool isOut)
        {
            var group = _stage.CreateGroup(2, isOut ? "arena" : null);
            SetByHand(_stage.Member(group, 1));
            _stage.Refresh();
            var members = _stage.MembersOf(_stage.Shown[0]);

            Assert.That(members.Select(member => member.ByHand.enabled), Is.EqualTo(new[] { false, true }));
            Assert.That(members.Select(member => member.Attacked.enabled), Has.All.False);
            Assert.That(members[1].ByHand.sprite.name, Is.EqualTo("icon_by_hand"));

            _stage.Sim.SetControlMode(_stage.Member(group, 1), ControlMode.Auto);
            _stage.Refresh();
            Assert.That(members[1].ByHand.enabled, Is.False);
        }

        [Test]
        public void MemberTooltip_SaysAutobattleIsOff_WhileHovered()
        {
            var group = _stage.CreateGroup(1);
            _stage.Refresh();
            _stage.Hover(_stage.MembersOf(_stage.Shown[0])[0]);
            Assert.That(_stage.Tooltip.Description.text, Does.Not.Contain("Autobattle"));

            SetByHand(_stage.Member(group, 0));
            _stage.Refresh();
            Assert.That(default(DrawnText).Of(_stage.Tooltip.Description), Does.EndWith("Mana: 100/100\nAutobattle: off"));

            _stage.Sim.SetControlMode(_stage.Member(group, 0), ControlMode.Auto);
            _stage.Refresh();
            Assert.That(_stage.Tooltip.Description.text, Does.Not.Contain("Autobattle"));
        }

        /// <summary>Nobody watches their groups; the one on autobattle is hit too.</summary>
        [Test]
        public void Attacked_BlinksBesideTheHand_AllTogether_UntilTheTimeIsOut()
        {
            var first = _stage.CreateGroup(2, "arena");
            var second = _stage.CreateGroup(1, "arena");
            SetByHand(_stage.Member(first, 0));
            SetByHand(_stage.Member(second, 0));
            Hit(_stage.Member(first, 0), _stage.Member(first, 1), _stage.Member(second, 0));
            _stage.Refresh();
            var members = _stage.Shown.SelectMany(group => _stage.MembersOf(group)).ToArray();
            Assert.That(members.Select(member => member.Attacked.enabled), Is.EqualTo(new[] { true, false, true }));
            float half = _stage.Ui.Config.AttackedBlinkSeconds;

            for (int i = 0; i < 4; i++)
            {
                _stage.View.Animate((i + 0.5f) * half);
                string sprite = i % 2 == 0 ? "icon_attacked" : "icon_attacked_dim";
                Assert.That((members[0].Attacked.sprite.name, members[2].Attacked.sprite.name), Is.EqualTo((sprite, sprite)), $"half {i}");
            }

            _stage.Sim.Tick((int)(new ShippedPresentation().LoadConfig().AttackedSeconds * _stage.Sim.GetSingleton<SimConfig>().TicksPerSecond));
            _stage.Refresh();
            Assert.That(members[0].Attacked.enabled, Is.True, "the last tick of it");
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That(members.Select(member => member.Attacked.enabled), Has.All.False);
            Assert.That(members[0].ByHand.enabled, Is.True);
        }

        /// <summary>A mark that comes in the dark half is dark, as the others.</summary>
        [Test]
        public void Attacked_StartsInThePhaseOfTheOthers()
        {
            var group = _stage.CreateGroup(2, "arena");
            SetByHand(_stage.Member(group, 0));
            SetByHand(_stage.Member(group, 1));
            float dark = 1.5f * _stage.Ui.Config.AttackedBlinkSeconds;
            Hit(_stage.Member(group, 0));
            _stage.ReadRosterOnNewTick();
            _stage.Controller.Refresh(dark);

            Hit(_stage.Member(group, 1));
            _stage.ReadRosterOnNewTick();
            _stage.Controller.Refresh(dark);

            Assert.That(_stage.MembersOf(_stage.Shown[0]).Select(member => (member.Attacked.enabled, member.Attacked.sprite.name)), Has.All.EqualTo((true, "icon_attacked_dim")));
        }

        [Test]
        public void Attacked_SwitchedToAutobattle_Goes()
        {
            var group = _stage.CreateGroup(1, "arena");
            SetByHand(_stage.Member(group, 0));
            Hit(_stage.Member(group, 0));
            _stage.Refresh();
            var member = _stage.MembersOf(_stage.Shown[0])[0];
            Assert.That(member.Attacked.enabled, Is.True, "precondition");

            _stage.Sim.SetControlMode(_stage.Member(group, 0), ControlMode.Auto);
            _stage.Refresh();

            Assert.That((member.Attacked.enabled, member.ByHand.enabled), Is.EqualTo((false, false)));
            Assert.That(NameEnd(member), Is.Zero);
        }

        [Test]
        public void Attacked_NotOnTheSelectedOne_FollowsTheSelection()
        {
            var group = _stage.CreateGroup(2, "arena");
            SetByHand(_stage.Member(group, 0));
            SetByHand(_stage.Member(group, 1));
            _stage.Sim.Observe(group);
            Hit(_stage.Member(group, 0), _stage.Member(group, 1));
            _stage.Refresh();
            var members = _stage.MembersOf(_stage.Shown[0]);
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(group, 0)), "precondition");
            Assert.That(members.Select(member => (member.ByHand.enabled, member.Attacked.enabled)), Is.EqualTo(new[] { (true, false), (true, true) }));

            Assert.That(_stage.Selection.TrySelect(_stage.Member(group, 1)), Is.True);
            _stage.RefreshOnRealTicks();

            Assert.That(members.Select(member => (member.ByHand.enabled, member.Attacked.enabled)), Is.EqualTo(new[] { (true, true), (true, false) }));
        }

        /// <summary>The widest name in every set of marks: it ends before the leftmost one and gets its room back.</summary>
        [Test]
        public void Marks_NameEndsBeforeThem_AndGetsItsRoomBack()
        {
            var group = _stage.CreateGroup(1, "arena");
            var hero = _stage.Member(group, 0);
            _stage.Sim.EntityManager.SetComponentData(hero, new CharacterName { Value = new string('W', 40) });
            _stage.Refresh();
            var member = _stage.MembersOf(_stage.Shown[0])[0];
            AssertNameEndsBefore(member, null);

            SetByHand(hero);
            _stage.Refresh();
            AssertNameEndsBefore(member, member.ByHand);

            Hit(hero);
            _stage.Refresh();
            AssertNameEndsBefore(member, member.Attacked);
            Assert.That(Bounds(member.ByHand).xMin - Bounds(member.Attacked).xMax, Is.EqualTo(2f).Within(0.01f));

            _stage.Sim.RequestDamage(hero, 100000);
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That((member.Dead.enabled, member.ByHand.enabled, member.Attacked.enabled), Is.EqualTo((true, true, false)));
            AssertNameEndsBefore(member, member.ByHand);
            Assert.That(Bounds(member.Dead).xMin - Bounds(member.ByHand).xMax, Is.EqualTo(2f).Within(0.01f), "left of the skull");

            _stage.Sim.SetControlMode(hero, ControlMode.Auto);
            _stage.Refresh();
            AssertNameEndsBefore(member, member.Dead);

            _stage.Sim.Recall(group);
            _stage.Refresh();
            AssertNameEndsBefore(member, null);
        }

        /// <summary>Between the blink's halves nothing is drawn anew, and a half turned redraws the marks alone.</summary>
        [Test]
        public void Attacked_Blink_NoAllocation_RedrawsTheMarkAlone()
        {
            var group = _stage.CreateGroup(2, "arena");
            SetByHand(_stage.Member(group, 0));
            Hit(_stage.Member(group, 0));
            _stage.Refresh();
            float half = _stage.Ui.Config.AttackedBlinkSeconds;
            _stage.Controller.Refresh(0f);
            LayOut();
            var member = _stage.MembersOf(_stage.Shown[0])[0];
            int marks = 0;
            int others = 0;
            int layouts = 0;
            foreach (var graphic in _stage.View.GetComponentsInChildren<Graphic>())
            {
                graphic.RegisterDirtyLayoutCallback(() => layouts++);
                if (graphic == member.Attacked)
                {
                    graphic.RegisterDirtyVerticesCallback(() => marks++);
                }
                else
                {
                    graphic.RegisterDirtyVerticesCallback(() => others++);
                }
            }

            _stage.Controller.Refresh(0.3f * half);
            _stage.Controller.Refresh(0.6f * half);
            Assert.That((marks, others, layouts), Is.EqualTo((0, 0, 0)), "the same half");

            _stage.Controller.Refresh(1.5f * half);
            Assert.That(marks, Is.GreaterThan(0), "the other half");
            Assert.That((others, layouts), Is.EqualTo((0, 0)));

            Assert.That(() => Blink(half), Is.Not.AllocatingGCMemory());
        }

        /// <summary>The sizes the art manifest's group panel block says.</summary>
        [Test]
        public void Layout_AsTheManifestSays()
        {
            var layout = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["groupPanel"]!;
            var entryLayout = layout["entry"]!;
            var config = _stage.Ui.Config;
            _stage.CreateGroup(2);
            _stage.CreateGroup(1);
            _stage.Refresh();
            LayOut();

            Assert.That(config.GroupPanelWidth, Is.EqualTo((float)layout["w"]!));
            Assert.That(config.GroupPanelMargin, Is.EqualTo((float)layout["x"]!));
            Assert.That(config.GroupEntrySpacing, Is.EqualTo((float)entryLayout["gap"]!));
            var entries = _stage.Shown;
            Assert.That(Bounds(entries[0]).yMin - Bounds(entries[1]).yMax, Is.EqualTo(config.GroupEntrySpacing).Within(0.01f));
            var members = _stage.MembersOf(entries[0]);
            Assert.That(Bounds(members[0]).height, Is.EqualTo((float)entryLayout["member"]!["h"]!).Within(0.01f));
            Assert.That(Bounds(members[0]).yMin - Bounds(members[1]).yMax, Is.EqualTo((float)entryLayout["member"]!["gap"]!).Within(0.01f));
            Assert.That(Bounds(members[0]).xMin - Bounds(entries[0]).xMin, Is.EqualTo((float)entryLayout["padding"]!).Within(0.01f));
            Assert.That(Bounds(entries[0]).yMax - Bounds(entries[0].Name.transform.parent).yMax, Is.EqualTo((float)entryLayout["padding"]!).Within(0.01f));
            Assert.That(Bounds(members[^1]).yMin - Bounds(entries[0]).yMin, Is.EqualTo((float)entryLayout["paddingBottom"]!).Within(0.01f));
            Assert.That(Bounds(members[0].HealthFill.transform.parent).height, Is.EqualTo((float)entryLayout["member"]!["health"]!["h"]!).Within(0.01f));
            Assert.That(Bounds(entries[0].Name.transform.parent).height, Is.EqualTo((float)entryLayout["title"]!["h"]!).Within(0.01f));
            AssertPlace(entries[0].GearButton, Bounds(entries[0].Name.transform.parent), xFromRight: 0f, y: (float)entryLayout["buttons"]!["y"]!);
            AssertPlace(entries[0].Effects, Bounds(entries[0].Name.transform.parent), xFromRight: (float)entryLayout["buttons"]!["size"]! + 1f, y: (float)entryLayout["buttons"]!["y"]!);
            var member = entryLayout["member"]!;
            Assert.That(Place(members[0], members[0].ClassIcon), Is.EqualTo(PlaceOf(member["classIcon"]!)));
            Assert.That(Place(members[0], members[0].Leader.Crown), Is.EqualTo(PlaceOf(member["crown"]!)));
            Assert.That(Place(members[0], members[0].HealthFill.transform.parent), Is.EqualTo(PlaceOf(member["health"]!)));
            Assert.That(Place(members[0], members[0].ManaFill.transform.parent), Is.EqualTo(PlaceOf(member["mana"]!)));
            Assert.That(Bounds(members[1].Name).xMin - Bounds(members[1]).xMin, Is.EqualTo((float)member["name"]!["x"]!).Within(0.01f));
            Assert.That(Bounds(members[0].Name).xMin - Bounds(members[1].Name).xMin, Is.EqualTo(13f).Within(0.01f), "the crown's room");
            SetByHand(members[0].Drawn.Character);
            _stage.Refresh();
            LayOut();
            AssertPlace(members[0].ByHand, Bounds(members[0]), xFromRight: -(float)member["byHand"]!["right"]!, y: (float)member["byHand"]!["y"]!);
            Assert.That(Bounds(members[0]).yMax - Bounds(members[0].Attacked).yMax, Is.EqualTo((float)member["attacked"]!["y"]!).Within(0.01f));
            Assert.That(Bounds(members[0].ByHand).xMax, Is.EqualTo(Bounds(members[0].HealthFill.transform.parent).xMax).Within(0.01f));
            foreach (var mark in new[] { members[0].ByHand, members[0].Attacked })
            {
                Assert.That(mark.rectTransform.rect.size, Is.EqualTo(mark.sprite.rect.size), mark.name);
                Assert.That(Bounds(mark).yMin, Is.GreaterThanOrEqualTo(Bounds(members[0].HealthFill.transform.parent).yMax - 0.01f), $"{mark.name} over the health bar");
            }

            Assert.That(config.AttackedBlinkSeconds, Is.EqualTo((float)member["attacked"]!["seconds"]!));
        }

        private void SetByHand(Entity character)
        {
            _stage.Sim.SetControlMode(character, ControlMode.Manual);
        }

        /// <summary>A blow of an enemy on each, landed.</summary>
        private void Hit(params Entity[] characters)
        {
            var rat = _stage.Sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
            foreach (var character in characters)
            {
                _stage.Sim.RequestDamage(character, 1, source: rat);
            }

            _stage.Sim.Tick();
        }

        /// <summary>Frames of several turns of the blink.</summary>
        private void Blink(float half)
        {
            for (int i = 0; i < 20; i++)
            {
                _stage.Controller.Refresh(i * 0.5f * half);
            }
        }

        /// <summary>From the name's right end to the member's.</summary>
        private float NameEnd(MemberEntryView member)
        {
            return Bounds(member).xMax - Bounds(member.Name).xMax;
        }

        /// <summary>The name ends 2 before the mark, or at the entry's end without one, and its letters stay in its box.</summary>
        private void AssertNameEndsBefore(MemberEntryView member, Image? mark)
        {
            LayOut();
            float end = mark == null ? Bounds(member).xMax : Bounds(mark).xMin - 2f;
            Assert.That(Bounds(member.Name).xMax, Is.EqualTo(end).Within(0.01f));
            member.Name.ForceMeshUpdate();
            Assert.That(member.Name.textBounds.max.x, Is.LessThanOrEqualTo(member.Name.rectTransform.rect.xMax + 0.01f));
            Assert.That(member.Name.textInfo.characterCount, Is.GreaterThan(1), "something of it is left");
        }

        /// <summary>A part's top left corner, from its owner's.</summary>
        private Vector2 Place(Component owner, Component part)
        {
            var from = Bounds(owner);
            var to = Bounds(part);
            return new Vector2(Mathf.Round(to.xMin - from.xMin), Mathf.Round(from.yMax - to.yMax));
        }

        private void AssertTipsAt(float x, params Component[] buttons)
        {
            foreach (var button in buttons)
            {
                _stage.Hover(button);
                Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True, button.name);
                Assert.That(Bounds(_stage.Tooltip).xMin, Is.EqualTo(x).Within(0.01f), button.name);
                _stage.Leave(button);
            }
        }

        private Vector2 PlaceOf(JToken layout)
        {
            return new Vector2((float)layout["x"]!, (float)layout["y"]!);
        }

        private void AssertPlace(Component part, Rect box, float xFromRight, float y)
        {
            Assert.That(box.xMax - Bounds(part).xMax, Is.EqualTo(xFromRight).Within(0.01f), part.name);
            Assert.That(box.yMax - Bounds(part).yMax, Is.EqualTo(y).Within(0.01f), part.name);
        }

        private EffectIconView[] IconsOf(EffectsRowView row)
        {
            return row.Icons.Where(icon => icon.gameObject.activeInHierarchy).ToArray();
        }

        private bool Holds(Rect box, Rect part)
        {
            const float Slack = 0.01f;
            return part.xMin >= box.xMin - Slack && part.xMax <= box.xMax + Slack && part.yMin >= box.yMin - Slack && part.yMax <= box.yMax + Slack;
        }

        /// <summary>Whether a pointer at its middle hits it: the list's mask refuses what it cuts away.</summary>
        private bool IsHit(Graphic graphic)
        {
            var screen = RectTransformUtility.WorldToScreenPoint(null, graphic.rectTransform.TransformPoint(graphic.rectTransform.rect.center));
            return graphic.raycastTarget && graphic.Raycast(screen, null);
        }

        private void AssertLook(GroupEntryView entry, bool isWatched, bool inCombat)
        {
            Assert.That(entry.Frame.sprite, Is.SameAs(isWatched ? entry.Watched : entry.Plain));
            Assert.That(entry.Combat.enabled, Is.EqualTo(inCombat));
        }

        /// <summary>Frames in which one member's health changes.</summary>
        private void RefreshFrames(Entity member, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                _stage.Sim.EntityManager.SetHealth(member, 1 + i % 10);
                _stage.Refresh();
            }
        }

        private void LayOut()
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_stage.View.Scroll.content);
        }

        private Rect Bounds(Component component)
        {
            var corners = new Vector3[4];
            ((RectTransform)component.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
