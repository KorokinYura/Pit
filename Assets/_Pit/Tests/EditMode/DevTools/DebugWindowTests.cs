using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Pit.DevTools;
using Pit.Presentation.Follow;
using Pit.Presentation.Roster;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Pit.UI.TopBar;
using Pit.UI.Wiki;
using Pit.UI.Windowing;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.TestTools.Constraints;
using VContainer;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.DevTools
{
    /// <summary>The Debug window, its wrench and its key in the game's container with the dev tools installed (decisions 71 to 79, 81).</summary>
    public sealed class DebugWindowTests
    {
        private const int MaxGold = 500;
        private const int MaxXp = 400;
        private const int MaxCount = 50;
        private const int MaxSteps = 10;
        private const string Nobody = "No character selected.";
        private const string SelectOne = "Select a character.";

        private DebugStage _stage = null!;

        private SimTestWorld Sim => _stage.Sim;

        [SetUp]
        public void CreateStage()
        {
            _stage = new DebugStage();
            _stage.Config.MaxGiveGold = MaxGold;
            _stage.Config.MaxGiveXp = MaxXp;
            _stage.Config.MaxGiveCount = MaxCount;
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
        }

        [Test]
        public void Start_AddsWindow_ShowsWrench_ClosedAtStart()
        {
            Assert.That(_stage.Windows.CanOpen(WindowId.Debug), Is.False, "the game's own windows don't have it");
            Assert.That(_stage.Panel.ToolButton.gameObject.activeSelf, Is.False);

            _stage.Start();

            Assert.That(_stage.Windows.CanOpen(WindowId.Debug), Is.True);
            Assert.That(_stage.View, Is.Not.Null, "its view made at the start");
            Assert.That(_stage.Windows.IsOpen(WindowId.Debug), Is.False, "closed");
            Assert.That(_stage.Panel.ToolButton.gameObject.activeSelf, Is.True);
            _stage.Hover(_stage.Panel.ToolButton);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Debug (`)"), "its tooltip names the key");
        }

        /// <summary>The wiki's "Show all": a build without these tools has none.</summary>
        [Test]
        public void ShowAll_IsOnlyThereWithTheDevTools()
        {
            _stage.Windows.Open(WindowId.Wiki);
            _stage.Frame();
            var wiki = _stage.Ui.Canvas.GetComponentsInChildren<WikiView>().Single();
            Assert.That(wiki.ShowAll.gameObject.activeSelf, Is.False);

            _stage.Start();
            _stage.Frame();

            Assert.That((wiki.ShowAll.gameObject.activeSelf, wiki.ShowAll.IsOn), Is.EqualTo((true, false)));
        }

        /// <summary>Its scope gone first: the window and the wiki's "Show all" go with it, and the wrench does nothing more.</summary>
        [Test]
        public void Dispose_RemovesTheWindow()
        {
            _stage.Start();
            _stage.Open();

            _stage.Tools.Dispose();

            Assert.That(_stage.Windows.CanOpen(WindowId.Debug), Is.False);
            Assert.That(_stage.View == null, Is.True, "its view destroyed");
            Assert.That(_stage.Container.Resolve<WikiKnowledge>().CanShowAll, Is.False);
            Assert.DoesNotThrow(() => _stage.Click(_stage.Panel.ToolButton));
        }

        /// <summary>The key and the wrench open it, bring it to the front when it is behind and close it in front, as every window key (M3 decision 3).</summary>
        [Test]
        public void Key_AndWrench_ToggleWindow_AsAWindowKey()
        {
            using var input = new EditModeInput();
            _stage.Start();
            var toggles = new Dictionary<string, System.Action>
            {
                ["the key"] = () =>
                {
                    input.Press(Key.Backquote);
                    _stage.Frame();
                    input.Release();
                },
                ["the wrench"] = () =>
                {
                    _stage.Click(_stage.Panel.ToolButton);
                    _stage.Frame();
                },
            };
            foreach (var (name, toggle) in toggles)
            {
                toggle();
                Assert.That(_stage.Windows.IsOpen(WindowId.Debug), Is.True, $"{name} opens it");
                _stage.Windows.Open(WindowId.Quests);
                toggle();
                Assert.That(_stage.Windows.IsOpen(WindowId.Debug), Is.True, $"behind: {name} brings it to the front");
                Assert.That(_stage.Windows.Layer.GetChild(_stage.Windows.Layer.childCount - 1).GetComponent<DebugView>(), Is.Not.Null, name);
                toggle();
                Assert.That(_stage.Windows.IsOpen(WindowId.Debug), Is.False, $"in front: {name} closes it");
                _stage.Windows.Close(WindowId.Quests);
            }

            var view = _stage.Open();
            input.Focus(view.Gold.Field);
            input.Press(Key.Backquote);
            _stage.Frame();
            input.Release();
            Assert.That(_stage.Windows.IsOpen(WindowId.Debug), Is.True, "typed into the gold field");
        }

        /// <summary>Decision 71: a free window, first at the screen's right edge as the quests window; Esc closes it before the window under it.</summary>
        [Test]
        public void Window_IsFree_OpensBesideGlobalWindow_EscClosesIt()
        {
            using var input = new EditModeInput();
            _stage.Start();
            var quests = OpenView(WindowId.Quests);
            var questsCorner = TopRightOf(quests);
            _stage.Windows.Close(WindowId.Quests);
            _stage.Windows.Open(WindowId.Groups);

            var view = _stage.Open();

            Assert.That(_stage.Windows.IsOpen(WindowId.Groups), Is.True, "closes no other window");
            Assert.That(Vector2.Distance(TopRightOf(view.Frame), questsCorner), Is.LessThan(0.01f), "where the quests window first opens");
            _stage.Windows.Open(WindowId.Stash);
            Assert.That(_stage.Windows.IsOpen(WindowId.Debug), Is.True, "closed by no other window");
            _stage.Open();

            input.Press(Key.Escape);
            _stage.Frame();
            input.Release();
            Assert.That((_stage.Windows.IsOpen(WindowId.Debug), _stage.Windows.IsOpen(WindowId.Stash)), Is.EqualTo((false, true)));
        }

        [Test]
        public void QuickStart_DisabledWhileRunning_DoubleClickHiresOnce()
        {
            _stage.Start();
            var view = _stage.Open();
            Assert.That(view.QuickStart.interactable, Is.True);

            _stage.Click(view.QuickStart);
            Assert.That(view.QuickStart.interactable, Is.False, "at once, not only at the next frame");
            _stage.Click(view.QuickStart);
            var quickStart = _stage.Container.Resolve<QuickStart>();
            Assert.That(quickStart.IsRunning, Is.True);
            for (int i = 0; i < MaxSteps && quickStart.IsRunning; i++)
            {
                _stage.Frame(ticks: 1);
            }

            Assert.That(quickStart.IsRunning, Is.False);
            Assert.That(Sim.CountEntitiesWith<Character>(), Is.EqualTo(1));
            Assert.That(Sim.GetSingleton<ObservedGroup>().Group, Is.Not.EqualTo(Entity.Null));
            Assert.That(view.QuickStart.interactable, Is.False, "the watched group is out");
            Assert.That(view.Status.text, Is.EqualTo($"Tick {Sim.CurrentTick}"));
        }

        [Test]
        public void CompleteTraining_SendsItsRequest()
        {
            _stage.Start();
            var view = _stage.Open();

            _stage.Click(view.Training);

            Assert.That(Requests<CompleteTrainingRequest>(), Has.Length.EqualTo(1));
        }

        [Test]
        public void AddGold_SendsFieldValue_ClampedToMax()
        {
            _stage.Start();
            var view = _stage.Open();

            foreach (var (typed, sent) in new[] { ("250", 250), ("999", MaxGold), ("0", 1), ("", 1), ("-5", 1) })
            {
                view.Gold.Field.text = typed;
                view.Gold.Field.onEndEdit.Invoke(typed);
                _stage.Click(view.AddGold);

                Assert.That(Requests<GiveGoldRequest>().Select(request => request.Amount), Is.EqualTo(new[] { sent }), $"'{typed}'");
                Assert.That(view.Gold.Field.text, Is.EqualTo(sent.ToString()), "the field shows what was sent");
                long gold = Sim.Gold;
                _stage.Frame(ticks: 1);
                Assert.That(Sim.Gold, Is.EqualTo(gold + sent), "the world gives it");
            }
        }

        /// <summary>
        /// Decision 75: the watched group's location; the kills are the selected character's, nobody's while none lives there
        /// (a wiped group lies in its location, still watched).
        /// </summary>
        [Test]
        public void KillEnemies_OffInHub_SendsWatchedGroup_KillerSelectedWhenLivingThere()
        {
            _stage.Start();
            var view = _stage.Open();
            Assert.That(view.Kill.interactable, Is.False, "in the hub");
            _stage.Click(view.Kill);
            Assert.That(Requests<KillEnemiesRequest>(), Is.Empty);

            var first = Sim.Hire("first", "warrior");
            var second = Sim.Hire("second", "warrior");
            var group = Sim.CreateGroup(first, second);
            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            _stage.Frame();
            Assert.That(view.Kill.interactable, Is.False, "nobody to kill");
            Sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
            _stage.Frame(ticks: 1);
            Assert.That(view.Kill.interactable, Is.True);
            Assert.That(_stage.Container.Resolve<Selection>().TrySelect(second), Is.True, "precondition");
            _stage.Frame();

            _stage.Click(view.Kill);
            Assert.That(Requests<KillEnemiesRequest>().Select(request => (request.Group, request.Killer)), Is.EqualTo(new[] { (group, second) }));
            _stage.Frame(ticks: 2);
            Assert.That(view.Kill.interactable, Is.False, "killed");

            Sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
            Sim.RequestDamage(first, 100000);
            Sim.RequestDamage(second, 100000);
            _stage.Frame(ticks: 2);
            _stage.Click(view.Kill);
            Assert.That(Requests<KillEnemiesRequest>().Select(request => (request.Group, request.Killer)), Is.EqualTo(new[] { (group, Entity.Null) }), "nobody living is selected");
        }

        [Test]
        public void HealGroup_SendsSelectedCharactersGroup_OffInHubOrNobodySelected()
        {
            _stage.Start();
            var view = _stage.Open();
            Assert.That(view.Heal.interactable, Is.False, "nobody selected");
            var hurt = Sim.Hire("hurt", "warrior");
            var group = Sim.CreateGroup(hurt, Sim.Hire("other", "warrior"));
            _stage.Frame();
            Assert.That(_stage.Container.Resolve<Selection>().TrySelect(hurt), Is.True, "precondition: picked in the hub");
            _stage.Frame();
            Assert.That(view.Heal.interactable, Is.False, "in the hub");

            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            _stage.Frame();
            Assert.That(view.Heal.interactable, Is.False, "everyone is whole");
            _stage.Click(view.Heal);
            Assert.That(Requests<HealGroupRequest>(), Is.Empty);

            Sim.RequestDamage(hurt, 7);
            _stage.Frame(ticks: 1);
            Assert.That(view.Heal.interactable, Is.True, "one is hurt");
            _stage.Click(view.Heal);
            Assert.That(Requests<HealGroupRequest>().Select(request => request.Group), Is.EqualTo(new[] { group }));
            _stage.Frame(ticks: 1);
            Assert.That(view.Heal.interactable, Is.False, "healed");

            Sim.RequestDamage(hurt, 100000);
            _stage.Frame(ticks: 1);
            Assert.That(view.Heal.interactable, Is.True, "a fallen one too");
        }

        /// <summary>The heal fills mana too, so a group whose health is full but whose mana isn't is not whole.</summary>
        [Test]
        public void HealGroup_OnlyManaMissing_On()
        {
            _stage.Start();
            var view = _stage.Open();
            var hero = Sim.Hire("hero", "warrior");
            var group = Sim.CreateGroup(hero);
            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            _stage.Frame(ticks: 1);
            Assert.That(Tip(view.Heal), Is.EqualTo("Everyone is whole."), "precondition");

            Sim.EntityManager.SetComponentData(hero, new Mana { Current = 40 });
            _stage.Frame(ticks: 1);
            Assert.That(view.Heal.interactable, Is.True);
            _stage.Click(view.Heal);
            _stage.Frame(ticks: 1);

            Assert.That(Sim.EntityManager.GetComponentData<Mana>(hero).Current, Is.EqualTo(100));
            Assert.That(view.Heal.interactable, Is.False, "filled");
        }

        /// <summary>99.4 of 100 shows 100, but the heal has something to give.</summary>
        [Test]
        public void HealGroup_LessThanAPointMissing_On()
        {
            _stage.Start();
            var view = _stage.Open();
            var hero = Sim.Hire("hero", "warrior");
            var group = Sim.CreateGroup(hero);
            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            _stage.Frame(ticks: 1);
            int full = Sim.EntityManager.GetComponentData<Health>(hero).Current;

            Sim.EntityManager.SetComponentData(hero, new Health { Current = full - 60 });
            _stage.Frame(ticks: 1);
            Assert.That(view.Heal.interactable, Is.True);
            _stage.Click(view.Heal);
            _stage.Frame(ticks: 1);

            Assert.That(Sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(full));
            Assert.That(view.Heal.interactable, Is.False, "filled");
        }

        /// <summary>A wiped group lies in its location, still watched, and nobody is selected there by itself: the group is the one to raise.</summary>
        [Test]
        public void HealGroup_WatchedGroupAllFallen_NobodySelected_SendsWatchedGroup()
        {
            _stage.Start();
            var view = _stage.Open();
            var heroes = new[] { Sim.Hire("first", "warrior"), Sim.Hire("second", "warrior") };
            var group = Sim.CreateGroup(heroes);
            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            foreach (var hero in heroes)
            {
                Sim.RequestDamage(hero, 100000);
            }

            _stage.Frame(ticks: 2);
            Assert.That(_stage.Container.Resolve<Selection>().Selected, Is.EqualTo(Entity.Null), "precondition: nobody living to select");
            Assert.That(view.Heal.interactable, Is.True);
            Assert.That(Tip(view.Heal), Is.Empty);

            _stage.Click(view.Heal);
            Assert.That(Requests<HealGroupRequest>().Select(request => request.Group), Is.EqualTo(new[] { group }));
            _stage.Frame(ticks: 1);
            Assert.That(heroes.Any(hero => Sim.EntityManager.IsComponentEnabled<Fallen>(hero)), Is.False, "raised");
            Assert.That(Tip(view.Heal), Is.EqualTo("Everyone is whole."));
        }

        /// <summary>The hub view with a wiped group left in its location: no group is watched, so there is none to raise.</summary>
        [Test]
        public void HealGroup_HubView_NobodySelected_OffThoughAGroupLiesFallen()
        {
            _stage.Start();
            var view = _stage.Open();
            var hero = Sim.Hire("hero", "warrior");
            Sim.SendGroup(Sim.CreateGroup(hero), "arena");
            Sim.RequestDamage(hero, 100000);
            Sim.Observe(Entity.Null);
            _stage.Frame(ticks: 2);

            Assert.That(view.Heal.interactable, Is.False);
            Assert.That(Tip(view.Heal), Is.EqualTo("Select a character."));
        }

        /// <summary>Decision 79: the last refusals, newest first and brighter, collected while the window is closed too; a long one is cut, whole in its tooltip.</summary>
        [Test]
        public void Rejections_NewestFirst_AtMostCount_CollectedWhileClosed()
        {
            _stage.Start();
            var view = _stage.Open();
            Assert.That(Lines(view), Is.Empty);
            Assert.That(view.NoRejections.gameObject.activeSelf, Is.True);
            Assert.That(view.NoRejections.text, Is.EqualTo("None."));
            _stage.Windows.Close(WindowId.Debug);

            var refused = Enumerable.Range(0, _stage.Config.RejectionCount + 2).Select(i => $"reason {i}").ToList();
            refused.Add("The character's bag is full, so none of these many items fit into it.");
            foreach (string reason in refused)
            {
                Sim.TickRefusing(reason);
                _stage.Frame();
            }

            _stage.Frame();
            _stage.Open();

            Assert.That(Lines(view), Is.EqualTo(Enumerable.Reverse(refused).Take(_stage.Config.RejectionCount)));
            Assert.That(view.NoRejections.gameObject.activeSelf, Is.False);
            var rows = view.Rejections.Where(row => row.gameObject.activeSelf).ToArray();
            Assert.That(rows[0].Text.color, Is.EqualTo(_stage.Ui.Config.TextColor), "the newest");
            Assert.That(rows.Skip(1).Select(row => row.Text.color), Has.All.EqualTo(_stage.Ui.Config.HotkeyColor), "the rest dimmer");
            _stage.Hover(rows[0]);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(refused[^1]), "whole in its tooltip");
        }

        [Test]
        public void Speeds_FromTheConfig_TheChosenPressed()
        {
            _stage.Start();
            var view = _stage.Open();
            Assert.That(view.SpeedLabels.Select(label => label.text), Is.EqualTo(new[] { "x1", "x2", "x4", "x8" }));
            AssertChosen(view, 0);

            _stage.Click(view.Speeds[3]);
            _stage.Frame();
            Assert.That(_stage.TimeScale.Written, Is.EqualTo(new[] { 8f }));
            AssertChosen(view, 3);
        }

        /// <summary>
        /// An open window's frame writes no garbage, with a new tick to draw or without one: only TextMeshPro keeps a string
        /// copy of a changed text, in the editor alone (TMP_Text.SetText), so a new tick allocates what that does. A closed
        /// window is not drawn at all.
        /// </summary>
        [Test]
        public void Steady_NoAllocation_WhileTicksRun_ClosedReadsNothing()
        {
            _stage.Start();
            var hurt = Sim.Hire("hurt", "warrior");
            var group = Sim.CreateGroup(hurt);
            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            Sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
            Sim.Put(Sim.InventoryOf(hurt), 0, "iron_ore", 12);
            Sim.TickRefusing("reason");
            _stage.Frame();
            // The refusal lives one tick, and the ticks below are the clock's alone, so nothing else would remove it.
            _stage.Frame(ticks: 1);
            var view = _stage.Open();
            using var clocks = Sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<SimClock>());
            var clock = clocks.GetSingletonEntity();
            // Past the digits' growth, which makes TextMeshPro's arrays bigger.
            Sim.EntityManager.SetComponentData(clock, new SimClock { Tick = 1000 });
            RunTicks(clock, 60);
            Assert.That((view.Kill.interactable, view.Status.text), Is.EqualTo((true, "Tick 1,060")), "precondition: drawn");
            Assert.That((view.CharacterName.text, BagOf(view).Length), Is.EqualTo(("hurt", 1)), "precondition: the character part too");

            Assert.That(() => RunFrames(40), Is.Not.AllocatingGCMemory());
            // The first count of a test run includes one allocation of the recorder's own (the Linux CI editor, where
            // this fixture counts first: an empty count gave 1, the next 0), so an empty count goes first.
            CountAllocations(() => { });
            int ticked = CountAllocations(() => RunTicks(clock, 40));
            var text = new StringBuilder("Tick 1,100");
            Assert.That(ticked, Is.EqualTo(CountAllocations(() => Rewrite(view.Status, text, 40))), "TextMeshPro's own");

            _stage.Windows.Close(WindowId.Debug);
            view.Status.text = "mark";
            view.Kill.interactable = false;
            RunTicks(clock, 5);
            Assert.That((view.Status.text, view.Kill.interactable), Is.EqualTo(("mark", false)), "closed: nothing is read or drawn");
        }

        /// <summary>The pooled view forgets the opening; the speed, the refusals and Quick start are the dev tools', which go on.</summary>
        [Test]
        public void Reopen_ShowsNothingOfLastOpening_NoOldHandler()
        {
            _stage.Start();
            var view = _stage.Open();
            view.Gold.Field.text = "50";
            view.Gold.Field.onEndEdit.Invoke("50");
            _stage.Click(view.Speeds[2]);
            Sim.TickRefusing("reason");
            _stage.Frame();
            _stage.Click(view.QuickStart);

            _stage.Windows.Close(WindowId.Debug);
            var fresh = _stage.Windows.Open(WindowId.Debug);
            Assert.That(view.Gold.Field.text, Is.EqualTo("1"), "the typed gold is gone");
            _stage.Frame();
            _stage.Frame();
            Assert.That(_stage.View, Is.SameAs(view), "the one pooled view");
            AssertChosen(view, 2);
            Assert.That(Lines(view), Is.EqualTo(new[] { "reason" }), "the log stays");
            Assert.That(view.QuickStart.interactable, Is.False, "Quick start runs on");

            _stage.Click(view.AddGold);
            Assert.That(Requests<GiveGoldRequest>(), Has.Length.EqualTo(1), "one handler, not the last opening's too");
            _stage.Windows.Close(fresh);
            view.Forget();
            view.AddGold.onClick.Invoke();
            Assert.That(Requests<GiveGoldRequest>(), Has.Length.EqualTo(1), "a forgotten view tells nobody");
        }

        [Test]
        public void Version_InTheBottomRightCorner_UnderEverything()
        {
            _stage.Start();
            var canvas = _stage.Ui.Canvas.transform;
            string name = _stage.Config.VersionPrefab.name;
            Assert.That(canvas.GetComponentsInChildren<TMP_Text>(true).Any(text => text.name.StartsWith(name)), Is.False, "the editor's version is no build's");

            _stage.Container.Resolve<VersionLabel>().Show("0.1.23");

            var label = canvas.GetChild(0).GetComponent<TMP_Text>();
            Assert.That(label.text, Is.EqualTo("0.1.23"));
            Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width));
            Assert.That(label.raycastTarget, Is.False);
            Assert.That((label.rectTransform.anchorMin, label.rectTransform.anchorMax, label.rectTransform.pivot), Is.EqualTo((Vector2.right, Vector2.right, Vector2.right)));
        }

        [Test]
        public void Status_SaysTheTick_ThousandsGrouped()
        {
            _stage.Start();
            var view = _stage.Open();

            Sim.SetSingleton(new SimClock { Tick = 1234567 });
            _stage.Frame();

            Assert.That(view.Status.text, Is.EqualTo("Tick 1,234,567"));
        }

        /// <summary>Decision 74: every control that is off says why; one that is on says nothing.</summary>
        [Test]
        public void OffControls_TooltipSaysWhy()
        {
            _stage.Start();
            var view = _stage.Open();
            Assert.That((Tip(view.QuickStart), Tip(view.Kill), Tip(view.Heal)), Is.EqualTo(("", "Watch a location.", "Select a character.")));
            foreach (var tip in view.GetComponentsInChildren<PointerTip>())
            {
                Assert.DoesNotThrow(() => tip.OnPointerEnter(new PointerEventData(null)), tip.name);
                tip.Leave();
            }

            var hero = Sim.Hire("hero", "warrior");
            var group = Sim.CreateGroup(hero);
            _stage.Frame();
            _stage.Container.Resolve<Selection>().TrySelect(hero);
            _stage.Frame();
            Assert.That(Tip(view.Heal), Is.EqualTo("The group is in the village."));

            _stage.Click(view.QuickStart);
            Assert.That(Tip(view.QuickStart), Is.EqualTo("Running."));
            for (int i = 0; i < MaxSteps && _stage.Container.Resolve<QuickStart>().IsRunning; i++)
            {
                _stage.Frame(ticks: 1);
            }

            Assert.That(Tip(view.QuickStart), Is.EqualTo("The watched group is already out."));
            Assert.That(Tip(view.Heal), Is.EqualTo("Everyone is whole."));

            Sim.Recall(group);
            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            _stage.Frame();
            Assert.That(Tip(view.Kill), Is.EqualTo("No enemies here."));
            Sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
            _stage.Frame(ticks: 1);
            Assert.That(Tip(view.Kill), Is.EqualTo(""), "on: nothing to say");
        }

        /// <summary>Decisions 74 and 78: without a character its line, its controls off saying why, the slots dimmed; the tabs, the search and the count live.</summary>
        [Test]
        public void NobodySelected_SaysSo_CharacterControlsOff()
        {
            _stage.Start();
            var view = _stage.Open();

            Assert.That((view.NoCharacter.gameObject.activeSelf, view.NoCharacter.text), Is.EqualTo((true, Nobody)));
            Assert.That(CharacterLines(view).Select(line => line.gameObject.activeSelf), Has.All.False);
            Assert.That((view.NoBag.gameObject.activeSelf, view.NoBag.text), Is.EqualTo((true, Nobody)));
            Assert.That((view.XpAmount.Field.interactable, view.AddXp.interactable, view.NextLevel.interactable), Is.EqualTo((false, false, false)));
            Assert.That(view.XpAmount.Field.textComponent.color, Is.EqualTo(_stage.Ui.Config.DisabledTextColor));
            Assert.That(new Component[] { view.XpAmount, view.AddXp, view.NextLevel }.Select(Tip), Has.All.EqualTo(SelectOne));
            _stage.Click(view.AddXp);
            _stage.Click(view.NextLevel);
            Assert.That(Requests<GiveXpRequest>(), Is.Empty);

            var slot = view.Items.ViewAt(0);
            Assert.That(ShownSlots(view).Select(shown => shown.Slot.Dim.enabled), Has.All.True);
            Assert.That(TipBody(slot), Does.EndWith(SelectOne));
            _stage.Click(slot.Slot);
            Assert.That(Requests<GiveItemRequest>(), Is.Empty);

            Assert.That(view.Count.Field.interactable, Is.True);
            Filter(view, ItemCategory.Weapons);
            Find(view, "sword");
            Assert.That(AllShown(view), Is.Not.Empty.And.EqualTo(Expected(ItemCategory.Weapons, "sword")));
        }

        [Test]
        public void Selected_ShowsNameClassLevelXpHealthMana_FromRoster_DeadAndHubCases()
        {
            _stage.Start();
            var view = _stage.Open();
            var hero = HireSelected("Aldric");
            var group = Sim.CreateGroup(hero);
            SetXp(hero, 1234, level: 12);
            _stage.Frame();
            Assert.That(_stage.Container.Resolve<RosterReader>().Snapshot.Value.TryFindCharacter(hero, out var row), Is.True);
            int full = row.MaxHealth;
            Assert.That(view.NoCharacter.gameObject.activeSelf, Is.False);
            Assert.That(CharacterLines(view).Select(line => line.gameObject.activeSelf), Has.All.True);
            Assert.That(Texts(view), Is.EqualTo(new[] { "Aldric", $"{row.ClassName}, level 12", $"XP 1,234 / {Grouped(row.XpToNext)}", $"HP {Grouped(full)} / {Grouped(full)}", $"MP {Grouped(row.MaxMana)} / {Grouped(row.MaxMana)}" }), "in the hub: its whole health and mana");

            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            Sim.RequestDamage(hero, 7);
            _stage.Frame(ticks: 1);
            Assert.That(view.Health.text, Is.EqualTo($"HP {Grouped(full - 7)} / {Grouped(full)}"));
            Sim.EntityManager.SetComponentData(hero, new Mana { Current = row.MaxMana - 9 });
            _stage.Frame(ticks: 1);
            Assert.That(view.Mana.text, Is.EqualTo($"MP {Grouped(row.MaxMana - 9)} / {Grouped(row.MaxMana)}"));

            view.DrawCharacter(new RosterCharacter(hero, 1, "Aldric", row.ClassId, row.ClassName, 13, 0, row.XpToNext, 0, full, isHealthFull: false, 0, row.MaxMana, isDead: true, isLeader: false, isByHand: false, isAttacked: false, 0, 0));
            Assert.That((view.Health.text, view.Mana.text, view.ClassLevel.text), Is.EqualTo(("HP: dead", "", $"{row.ClassName}, level 13")));
        }

        /// <summary>A dead member the player selected: the column is its, its group can be healed, and the kills are nobody's.</summary>
        [Test]
        public void DeadOneSelected_Shown_GroupHealed_KillsNobodys()
        {
            _stage.Start();
            var view = _stage.Open();
            var living = Sim.Hire("Living", "warrior");
            var dead = Sim.Hire("Dead", "warrior");
            var group = Sim.CreateGroup(living, dead);
            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            Sim.RequestDamage(dead, 100000);
            _stage.Frame(ticks: 1);
            Assert.That(view.CharacterName.text, Is.EqualTo("Living"), "precondition");
            long goldBefore = Sim.Gold;
            KillRat(view);
            long xp = Xp(living);
            long gold = Sim.Gold;
            Assert.That((xp > 0, gold > goldBefore), Is.EqualTo((true, true)), "precondition: a living one's kill pays");
            Assert.That(_stage.Container.Resolve<Selection>().TrySelect(dead), Is.True, "precondition");
            _stage.Frame();

            Assert.That((view.CharacterName.text, view.Health.text, view.Mana.text), Is.EqualTo(("Dead", "HP: dead", "")));
            Assert.That((view.AddXp.interactable, view.Heal.interactable), Is.EqualTo((true, true)));

            KillRat(view);
            Assert.That((Xp(dead), Xp(living), Sim.Gold), Is.EqualTo((0L, xp, gold)), "to nobody's credit");

            _stage.Click(view.Heal);
            Assert.That(Requests<HealGroupRequest>().Select(request => request.Group), Is.EqualTo(new[] { group }));
            _stage.Frame(ticks: 1);
            Assert.That(_stage.Container.Resolve<Selection>().Selected, Is.EqualTo(dead), "raised, still the chosen one");
        }

        /// <summary>Decision 77: Add XP gives the field's number, within its cap; To next level what the level still takes, past the cap too.</summary>
        [Test]
        public void AddXp_ClampedCount_ToNextLevel_SendsMissing()
        {
            _stage.Start();
            var view = _stage.Open();
            var hero = HireSelected("hero");
            Assert.That((view.XpAmount.Field.interactable, view.AddXp.interactable, view.NextLevel.interactable), Is.EqualTo((true, true, true)));
            Assert.That(view.XpAmount.Field.textComponent.color, Is.EqualTo(_stage.Ui.Config.DigitColor));
            Assert.That(new Component[] { view.XpAmount, view.AddXp, view.NextLevel }.Select(Tip), Has.All.EqualTo(""), "on: nothing to say");
            foreach (var (typed, sent) in new[] { ("5", 5), ("999", MaxXp), ("0", 1), ("", 1), ("-5", 1) })
            {
                Type(view.XpAmount, typed);
                _stage.Click(view.AddXp);

                Assert.That(Requests<GiveXpRequest>().Select(request => (request.Character, request.Amount)), Is.EqualTo(new[] { (hero, (long)sent) }), $"'{typed}'");
                Assert.That(view.XpAmount.Field.text, Is.EqualTo(sent.ToString()), "the field shows what was sent");
                _stage.Frame(ticks: 1);
            }

            SetXp(hero, 30, level: 10);
            _stage.Frame(ticks: 1);
            long missing = Sim.GetSingleton<LevelingRules>().CalculateXpToNextLevel(10) - 30;
            Assert.That(missing, Is.GreaterThan(MaxXp), "precondition: above the field's cap");
            _stage.Click(view.NextLevel);
            Assert.That(Requests<GiveXpRequest>().Select(request => (request.Character, request.Amount)), Is.EqualTo(new[] { (hero, missing) }));
            _stage.Frame(ticks: 1);
            var character = Sim.EntityManager.GetComponentData<Character>(hero);
            Assert.That((character.Level, character.Xp), Is.EqualTo((11, 0L)), "the world levels it");
            Assert.That(view.ClassLevel.text, Does.EndWith(", level 11"));
        }

        /// <summary>A repeat before the first one's tick is drawn would give the missing experience twice; another character's is its own.</summary>
        [Test]
        public void NextLevel_RepeatBeforeTheTick_SentOnce_AnotherCharacterNotHeld()
        {
            _stage.Start();
            var view = _stage.Open();
            var rules = Sim.GetSingleton<LevelingRules>();
            var first = Sim.Hire("First", "warrior");
            var second = Sim.Hire("Second", "warrior");
            SetXp(first, 30, level: 10);
            Select(first);
            _stage.Click(view.NextLevel);
            _stage.Click(view.NextLevel);
            _stage.Frame();
            _stage.Click(view.NextLevel);
            Assert.That(Requests<GiveXpRequest>().Select(request => (request.Character, request.Amount)), Is.EqualTo(new[] { (first, rules.CalculateXpToNextLevel(10) - 30) }));

            Select(second);
            _stage.Click(view.NextLevel);
            Select(first);
            _stage.Click(view.NextLevel);
            Assert.That(Requests<GiveXpRequest>().Select(request => request.Character), Is.EquivalentTo(new[] { first, second }));

            Sim.Tick();
            _stage.Click(view.NextLevel);
            Assert.That(Requests<GiveXpRequest>(), Is.Empty, "the tick has run, but the roster still has the old level");
            _stage.Frame();
            _stage.Click(view.NextLevel);
            Assert.That(Requests<GiveXpRequest>().Select(request => (request.Character, request.Amount)), Is.EqualTo(new[] { (first, rules.CalculateXpToNextLevel(11)) }));
        }

        [Test]
        public void AddXp_Repeated_AddsUp()
        {
            _stage.Start();
            var view = _stage.Open();
            var hero = HireSelected("hero");
            Type(view.XpAmount, "5");
            _stage.Click(view.AddXp);
            _stage.Click(view.AddXp);

            Assert.That(Requests<GiveXpRequest>().Select(request => (request.Character, request.Amount)), Is.EqualTo(new[] { (hero, 5L), (hero, 5L) }));
        }

        /// <summary>Decision 78: every item by its name; the shop's tabs and search, its empty texts; a new tab or search from the top.</summary>
        [Test]
        public void ItemGrid_AllItems_Alphabetical_TabsAndSearchAsShop()
        {
            _stage.Start();
            var view = _stage.Open();
            HireSelected("hero");
            Assert.That(AllShown(view), Has.Length.EqualTo(_stage.Rig.Assets.ItemIds.Count).And.EqualTo(Expected(ItemCategory.All, "")));
            Assert.That(ShownSlots(view).Select(slot => slot.Slot.Dim.enabled), Has.All.False);
            AssertFilter(view, 0);

            var row = _stage.Container.Resolve<ItemCategories>().Row;
            for (int i = 1; i < row.Count; i++)
            {
                ScrollToRow(view, 1);
                Filter(view, row[i]);
                Assert.That(view.Items.FirstRow, Is.EqualTo(0), $"{row[i]}: from the top");
                AssertFilter(view, i);
                Assert.That(AllShown(view), Is.EqualTo(Expected(row[i], "")), row[i].ToString());
                Assert.That(view.NoItems.gameObject.activeSelf, Is.EqualTo(Expected(row[i], "").Length == 0), row[i].ToString());
            }

            Filter(view, ItemCategory.All);
            ScrollToRow(view, 1);
            Find(view, "SWORD");
            Assert.That(view.Items.FirstRow, Is.EqualTo(0), "a search shows from the top");
            Assert.That(AllShown(view), Is.Not.Empty.And.EqualTo(Expected(ItemCategory.All, "sword")), "case ignored");
            Filter(view, ItemCategory.Armor);
            Assert.That(AllShown(view), Is.EqualTo(Expected(ItemCategory.Armor, "sword")), "both apply");
            Find(view, "no such item");
            Assert.That((view.NoItems.gameObject.activeSelf, view.NoItems.text), Is.EqualTo((true, ListTexts.NothingFound)));
            Find(view, "");
            Assert.That(view.NoItems.gameObject.activeSelf, Is.False);
            Assert.That(AllShown(view), Is.EqualTo(Expected(ItemCategory.Armor, "")));
        }

        [Test]
        public void ItemClick_GivesCountToSelected_TooltipSaysSo()
        {
            _stage.Start();
            var view = _stage.Open();
            var hero = HireSelected("hero");
            Find(view, _stage.Rig.Assets.ItemName(new ContentId("iron_ore")));
            var slot = ShownSlots(view).First();
            Assert.That(slot.Item.Id, Is.EqualTo(new ContentId("iron_ore")), "precondition");
            Assert.That(TipBody(slot), Does.EndWith("Left click: give 1"));
            _stage.Hover(slot.Slot);
            Type(view.Count, "12");
            Assert.That(_stage.Tooltip.Description.text, Does.EndWith("Left click: give 12"), "under the pointer too");

            ExecuteEvents.Execute(slot.gameObject, new PointerEventData(null) { button = PointerEventData.InputButton.Right }, ExecuteEvents.pointerClickHandler);
            Assert.That(Requests<GiveItemRequest>(), Is.Empty, "a right click does nothing");
            _stage.Click(slot.Slot);
            Assert.That(Requests<GiveItemRequest>().Select(request => (request.Character, request.ItemId, request.Count)), Is.EqualTo(new[] { (hero, new ContentId("iron_ore"), 12) }));
            _stage.Frame(ticks: 1);
            Assert.That(BagOf(view), Is.EqualTo(new[] { $"{_stage.Rig.Assets.ItemName(new ContentId("iron_ore"))} \u00d712" }), "the bag has them");

            Type(view.Count, "999");
            _stage.Click(slot.Slot);
            Assert.That(Requests<GiveItemRequest>().Select(request => request.Count), Is.EqualTo(new[] { MaxCount }), "clamped");
        }

        /// <summary>The pooled view forgets the character part too, and no click reaches the last opening's controller.</summary>
        [Test]
        public void Reopen_FirstTabNoSearchCountOne()
        {
            _stage.Start();
            var view = _stage.Open();
            var hero = HireSelected("hero");
            for (int i = 0; i < 8; i++)
            {
                Sim.Put(Sim.InventoryOf(hero), i, "iron_sword", 1);
            }

            Type(view.XpAmount, "50");
            Type(view.Count, "7");
            _stage.Frame();
            ScrollToRow(view, 1);
            view.BagScroll.content.anchoredPosition = new Vector2(0f, 2 * view.BagPitch);
            Filter(view, ItemCategory.Weapons);
            Find(view, "sword");
            _stage.Windows.Close(WindowId.Debug);
            _stage.Container.Resolve<Selection>().Sync();

            _stage.Windows.Open(WindowId.Debug);
            Assert.That((view.Search.Text, view.Count.Value, view.XpAmount.Value), Is.EqualTo(("", 1, 1)));
            Assert.That((view.Count.Field.text, view.XpAmount.Field.text), Is.EqualTo(("1", "1")));
            Assert.That(ShownSlots(view), Is.Empty, "nothing of the last opening before the first draw");
            Assert.That(BagOf(view), Is.Empty);
            _stage.Frame();
            AssertFilter(view, 0);
            Assert.That(AllShown(view), Is.EqualTo(Expected(ItemCategory.All, "")));
            Assert.That(view.BagScroll.content.anchoredPosition.y, Is.EqualTo(0f));
            Assert.That(BagOf(view), Has.Length.EqualTo(view.BagRows), "the bag read anew");

            _stage.Click(view.Items.ViewAt(0).Slot);
            _stage.Click(view.AddXp);
            _stage.Click(view.NextLevel);
            Assert.That((Requests<GiveItemRequest>().Length, Requests<GiveXpRequest>().Length), Is.EqualTo((1, 2)), "one handler each");
            _stage.Windows.Close(WindowId.Debug);
            view.Forget();
            view.Items.ViewAt(0).Slot.Clicked!(PointerEventData.InputButton.Left);
            view.AddXp.onClick.Invoke();
            view.NextLevel.onClick.Invoke();
            view.Filters[1].onClick.Invoke();
            view.Search.Field.text = "x";
            view.Count.Field.onEndEdit.Invoke("3");
            Assert.That((Requests<GiveItemRequest>().Length, Requests<GiveXpRequest>().Length), Is.EqualTo((1, 2)), "a forgotten view tells nobody");
        }

        [Test]
        public void Bag_LinesLockedEmpty_ReadOnlyWhenChanged()
        {
            _stage.Start();
            var view = _stage.Open();
            var hero = HireSelected("hero");
            Assert.That((view.NoBag.gameObject.activeSelf, view.NoBag.text), Is.EqualTo((true, "The bag is empty.")));

            string ore = _stage.Rig.Assets.ItemName(new ContentId("iron_ore"));
            string sword = _stage.Rig.Assets.ItemName(new ContentId("iron_sword"));
            var bag = Sim.InventoryOf(hero);
            Sim.Put(bag, 0, "iron_ore", 12);
            Sim.Put(bag, 2, "iron_sword", 1, isLocked: true);
            _stage.Frame();
            Assert.That(BagOf(view), Is.EqualTo(new[] { $"{ore} \u00d712", $"{sword} \u00d71 (locked)" }), "in slot order, no line for an empty slot");
            Assert.That(view.NoBag.gameObject.activeSelf, Is.False);

            view.Bag.Rows[0].Text.text = "mark";
            _stage.Frame(ticks: 3);
            Assert.That(view.Bag.Rows[0].Text.text, Is.EqualTo("mark"), "an unchanged bag is not drawn again");

            for (int i = 3; i < 10; i++)
            {
                Sim.Put(bag, i, "iron_ore", i);
            }

            _stage.Frame();
            Assert.That(BagOf(view), Has.Length.EqualTo(view.BagRows));
            view.BagScroll.content.anchoredPosition = new Vector2(0f, 4 * view.BagPitch);
            _stage.Frame();
            Assert.That(BagOf(view).Last(), Is.EqualTo($"{ore} \u00d79"), "scrolled to the last");
            for (int i = 0; i < 10; i++)
            {
                Sim.CreateItemContainers().Set(bag, i, default);
            }

            _stage.Frame();
            Assert.That((BagOf(view).Length, view.NoBag.gameObject.activeSelf), Is.EqualTo((0, true)));
        }

        [Test]
        public void SelectionChanges_CharacterPartFollows()
        {
            _stage.Start();
            var view = _stage.Open();
            var first = Sim.Hire("First", "warrior");
            var second = Sim.Hire("Second", "warrior");
            for (int i = 0; i < 8; i++)
            {
                Sim.Put(Sim.InventoryOf(first), i, "iron_ore", 1);
                Sim.Put(Sim.InventoryOf(second), i, "iron_sword", 1);
            }

            _stage.Frame();
            Assert.That(ShownSlots(view).Select(shown => shown.Slot.Dim.enabled), Has.All.True);
            Select(first);
            Assert.That(view.CharacterName.text, Is.EqualTo("First"));
            Assert.That(ShownSlots(view).Select(shown => shown.Slot.Dim.enabled), Has.All.False, "the same items, now to give");
            string[] bag = BagOf(view);
            view.BagScroll.content.anchoredPosition = new Vector2(0f, 2 * view.BagPitch);
            _stage.Frame();

            Select(second);
            Assert.That(view.CharacterName.text, Is.EqualTo("Second"));
            Assert.That(BagOf(view), Is.Not.EqualTo(bag));
            Assert.That(view.BagScroll.content.anchoredPosition.y, Is.EqualTo(0f), "another bag from its top");
            _stage.Click(view.AddXp);
            _stage.Click(view.Items.ViewAt(0).Slot);
            Assert.That(Requests<GiveXpRequest>().Single().Character, Is.EqualTo(second));
            Assert.That(Requests<GiveItemRequest>().Single().Character, Is.EqualTo(second));

            var group = Sim.CreateGroup(first);
            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            _stage.Frame();
            Assert.That(view.CharacterName.text, Is.EqualTo("First"), "the watched group's");
            Sim.RequestDamage(first, 100000);
            _stage.Frame(ticks: 2);
            Assert.That((view.NoCharacter.gameObject.activeSelf, view.AddXp.interactable, BagOf(view).Length), Is.EqualTo((true, false, 0)), "nobody is left alive");
            Assert.That(ShownSlots(view).Select(shown => shown.Slot.Dim.enabled), Has.All.True);
        }

        [Test]
        public void LongTexts_Cut_WholeInTooltip_FitsAtSmallestCanvas()
        {
            var canvas = (RectTransform)_stage.Ui.Canvas.transform;
            canvas.sizeDelta = new Vector2(960f, 540f);
            _stage.Start();
            var view = _stage.Open();
            var hero = HireSelected("hero");
            Sim.Put(Sim.InventoryOf(hero), 0, "iron_ore", 1);
            _stage.Frame();
            string name = new string('W', 60);
            string className = "Stormcaller of the Northern Wastes";
            view.DrawCharacter(new RosterCharacter(hero, 1, name, default, className, 100, 99_999_999, 99_999_999, 99_999, 99_999, isHealthFull: true, 99_999, 99_999, isDead: false, isLeader: false, isByHand: false, isAttacked: false, 0, 0));
            string line = new string('m', 60);
            view.Bag.Rows[0].Show(line);
            var layout = new UiLayout(_stage.Ui.Canvas);
            layout.LayOut();

            foreach (var (text, whole) in new[] { (view.CharacterName, name), (view.ClassLevel, $"{className}, level 100"), (view.Bag.Rows[0].Text, line) })
            {
                Assert.That(text.preferredWidth, Is.GreaterThan(text.rectTransform.rect.width), $"precondition: {text.name} is too long");
                Assert.That(text.isTextTruncated, Is.True, $"{text.name} ends with an ellipsis");
                _stage.Hover(text);
                Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(whole), text.name);
                _stage.Leave(text);
            }

            Assert.That((view.Xp.text, view.Health.text, view.Mana.text), Is.EqualTo(("XP 99,999,999 / 99,999,999", "HP 99,999 / 99,999", "MP 99,999 / 99,999")));
            foreach (var text in new[] { view.Xp, view.Health, view.Mana, view.AddXp.Label, view.NextLevel.Label, view.FilterLabel })
            {
                Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.rect.width), text.name);
            }

            var frame = layout.BoundsOf(view.Frame);
            Assert.That(layout.IsInside(_stage.Ui.Canvas, view.Frame), Is.True, "on the screen");
            Assert.That(frame.yMin, Is.GreaterThanOrEqualTo(layout.BoundsOf(_stage.Container.Resolve<BottomBarView>()).yMax), "above the bottom bar");
            Assert.That(frame.yMax, Is.LessThanOrEqualTo(layout.BoundsOf(_stage.Container.Resolve<TopBarView>()).yMin), "under the top bar");
            Assert.That(layout.IsInside(view.Frame.Content, view.Character), Is.True);
            foreach (RectTransform part in view.Character)
            {
                // A line's own rect is 2 above and 2 below its 12 px.
                Assert.That(layout.IsInside(view.Frame, part), Is.True, part.name);
            }

            foreach (var slot in ShownSlots(view))
            {
                Assert.That(layout.IsInside(view.ItemScroll.viewport, slot), Is.True, $"{slot.name} shown whole");
            }
        }

        /// <summary>What a control's tooltip says now; "" for none shown.</summary>
        private string Tip(Component control)
        {
            _stage.Hover(control);
            string said = _stage.Tooltip.gameObject.activeSelf ? _stage.Tooltip.Name.text : "";
            _stage.Leave(control);
            return said;
        }

        /// <summary>What a slot's tooltip says under the item's name now.</summary>
        private string TipBody(ItemSlotView slot)
        {
            _stage.Hover(slot.Slot);
            string said = _stage.Tooltip.Description.text;
            _stage.Leave(slot.Slot);
            return said;
        }

        private Entity HireSelected(string name)
        {
            var hero = Sim.Hire(name, "warrior");
            Select(hero);
            return hero;
        }

        /// <summary>Picked in the hub, and a frame drawn.</summary>
        private void Select(Entity character)
        {
            _stage.Frame();
            Assert.That(_stage.Container.Resolve<Selection>().TrySelect(character), Is.True, "precondition: picked in the hub");
            _stage.Frame();
        }

        private long Xp(Entity character)
        {
            return Sim.EntityManager.GetComponentData<Character>(character).Xp;
        }

        /// <summary>Kills a new rat in the arena, the watched location, with the panel's button.</summary>
        private void KillRat(DebugView view)
        {
            Sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
            _stage.Frame(ticks: 1);
            _stage.Click(view.Kill);
            _stage.Frame(ticks: 1);
            Assert.That(view.Kill.interactable, Is.False, "killed");
        }

        private void SetXp(Entity hero, long xp, int level)
        {
            var character = Sim.EntityManager.GetComponentData<Character>(hero);
            character.Xp = xp;
            character.Level = level;
            Sim.EntityManager.SetComponentData(hero, character);
        }

        private void Type(CountField field, string text)
        {
            field.Field.text = text;
            field.Field.onEndEdit.Invoke(text);
        }

        private void Find(DebugView view, string text)
        {
            view.Search.Field.text = text;
            _stage.Frame();
        }

        private void Filter(DebugView view, ItemCategory category)
        {
            var row = _stage.Container.Resolve<ItemCategories>().Row;
            _stage.Click(view.Filters[Enumerable.Range(0, row.Count).Single(i => row[i] == category)]);
            _stage.Frame();
        }

        /// <summary>The tab at a place of the row chosen, its glyph lit and its name said; the others not.</summary>
        private void AssertFilter(DebugView view, int index)
        {
            Assert.That(view.Filters.Select(tab => tab.IsChosen), Is.EqualTo(view.Filters.Select((_, i) => i == index)));
            Assert.That(view.FilterGlyphs.Select(glyph => glyph.color), Is.EqualTo(view.Filters.Select((_, i) => i == index ? _stage.Ui.Config.DigitColor : _stage.Ui.Config.TextColor)));
            Assert.That(view.FilterLabel.text, Is.EqualTo(view.FilterNames[index]));
        }

        private void ScrollToRow(DebugView view, int row)
        {
            view.ItemScroll.content.anchoredPosition = new Vector2(0f, row * view.SlotPitch);
            _stage.Frame();
        }

        private ItemSlotView[] ShownSlots(DebugView view)
        {
            return view.Items.Views.Where(slot => slot.gameObject.activeSelf).ToArray();
        }

        /// <summary>The whole grid's items in its order, scrolled from the top to the bottom and back.</summary>
        private ContentId[] AllShown(DebugView view)
        {
            var found = new List<ContentId>();
            int rows = Mathf.RoundToInt(view.ItemScroll.content.sizeDelta.y / view.SlotPitch);
            for (int row = 0; row < Mathf.Max(rows - view.ItemRows, 0) + 1; row++)
            {
                ScrollToRow(view, row);
                found.AddRange(ShownSlots(view).Select(slot => slot.Item.Id).Except(found).ToArray());
            }

            ScrollToRow(view, 0);
            return found.ToArray();
        }

        /// <summary>The content's items by name under the shop's rules of a tab and a search.</summary>
        private ContentId[] Expected(ItemCategory category, string search)
        {
            var assets = _stage.Rig.Assets;
            var categories = _stage.Container.Resolve<ItemCategories>();
            return assets.ItemIds.Where(id => categories.Shows(category, id) && categories.IsFound(id, search)).OrderBy(assets.ItemName, System.StringComparer.OrdinalIgnoreCase).ToArray();
        }

        private TMP_Text[] CharacterLines(DebugView view)
        {
            return new[] { view.CharacterName, view.ClassLevel, view.Xp, view.Health, view.Mana };
        }

        private string[] Texts(DebugView view)
        {
            return CharacterLines(view).Select(line => line.text).ToArray();
        }

        private string[] BagOf(DebugView view)
        {
            return view.Bag.Rows.Where(line => line.gameObject.activeSelf).Select(line => line.Text.text).ToArray();
        }

        private string Grouped(long value)
        {
            return value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Frames in which only the clock moves: what the window does with a new tick, without the simulation's own work.</summary>
        private void RunTicks(Entity clock, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                Sim.EntityManager.SetComponentData(clock, new SimClock { Tick = Sim.EntityManager.GetComponentData<SimClock>(clock).Tick + 1 });
                _stage.Frame();
            }
        }

        private void RunFrames(int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                _stage.Frame();
            }
        }

        private void Rewrite(TMP_Text text, StringBuilder value, int times)
        {
            for (int i = 0; i < times; i++)
            {
                text.SetText(value);
            }
        }

        private int CountAllocations(System.Action action)
        {
            var recorder = Recorder.Get("GC.Alloc");
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            action();
            recorder.enabled = false;
            return recorder.sampleBlockCount;
        }

        private void AssertChosen(DebugView view, int index)
        {
            Assert.That(view.Speeds.Select(button => button.IsChosen), Is.EqualTo(view.Speeds.Select((_, i) => i == index)));
            Assert.That(view.SpeedLabels.Select(label => label.color), Is.EqualTo(view.Speeds.Select((_, i) => i == index ? _stage.Ui.Config.ChosenColor : _stage.Ui.Config.TextColor)));
        }

        private string[] Lines(DebugView view)
        {
            return view.Rejections.Where(row => row.gameObject.activeSelf).Select(row => row.Text.text).ToArray();
        }

        private WindowView OpenView(WindowId id)
        {
            _stage.Windows.Open(id);
            return _stage.Windows.Layer.GetChild(_stage.Windows.Layer.childCount - 1).GetComponent<WindowView>();
        }

        private Vector2 TopRightOf(WindowView window)
        {
            var corners = new Vector3[4];
            window.Rect.GetWorldCorners(corners);
            return corners[2];
        }

        /// <summary>The requests of a kind waiting for the next tick.</summary>
        private T[] Requests<T>() where T : unmanaged, IComponentData
        {
            using var query = Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            using var requests = query.ToComponentDataArray<T>(Allocator.Temp);
            return requests.ToArray();
        }
    }
}
