using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Pit.DevTools;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Sim.Combat;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Pit.UI.Common;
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
    /// <summary>The Debug window, its wrench and its key in the game's container with the dev tools installed (decisions 71 to 76, 79).</summary>
    public sealed class DebugWindowTests
    {
        private const int MaxGold = 500;
        private const int MaxSteps = 10;

        private DebugStage _stage = null!;

        private SimTestWorld Sim => _stage.Sim;

        [SetUp]
        public void CreateStage()
        {
            _stage = new DebugStage();
            _stage.Config.MaxGiveGold = MaxGold;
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

        /// <summary>Its scope gone first: the window goes with it, and the wrench does nothing more.</summary>
        [Test]
        public void Dispose_RemovesTheWindow()
        {
            _stage.Start();
            _stage.Open();

            _stage.Tools.Dispose();

            Assert.That(_stage.Windows.CanOpen(WindowId.Debug), Is.False);
            Assert.That(_stage.View == null, Is.True, "its view destroyed");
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

            var rejections = _stage.Container.Resolve<Rejections>();
            var said = Enumerable.Range(0, _stage.Config.RejectionCount + 2).Select(i => $"reason {i}").ToList();
            said.Add("The character's bag is full, so none of these many items fit into it.");
            foreach (string reason in said)
            {
                rejections.Say(reason);
                _stage.Frame();
            }

            _stage.Frame();
            _stage.Open();

            Assert.That(Lines(view), Is.EqualTo(Enumerable.Reverse(said).Take(_stage.Config.RejectionCount)));
            Assert.That(view.NoRejections.gameObject.activeSelf, Is.False);
            var rows = view.Rejections.Where(row => row.gameObject.activeSelf).ToArray();
            Assert.That(rows[0].Text.color, Is.EqualTo(_stage.Ui.Config.TextColor), "the newest");
            Assert.That(rows.Skip(1).Select(row => row.Text.color), Has.All.EqualTo(_stage.Ui.Config.HotkeyColor), "the rest dimmer");
            _stage.Hover(rows[0]);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(said[^1]), "whole in its tooltip");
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
            _stage.Container.Resolve<Rejections>().Say("reason");
            _stage.Frame(ticks: 1);
            var view = _stage.Open();
            using var clocks = Sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<SimClock>());
            var clock = clocks.GetSingletonEntity();
            // Past the digits' growth, which makes TextMeshPro's arrays bigger.
            Sim.EntityManager.SetComponentData(clock, new SimClock { Tick = 1000 });
            RunTicks(clock, 60);
            Assert.That((view.Kill.interactable, view.Status.text), Is.EqualTo((true, "Tick 1,060")), "precondition: drawn");

            Assert.That(() => RunFrames(40), Is.Not.AllocatingGCMemory());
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
            _stage.Container.Resolve<Rejections>().Say("reason");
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

        /// <summary>What a control's tooltip says now; "" for none shown.</summary>
        private string Tip(Component control)
        {
            _stage.Hover(control);
            string said = _stage.Tooltip.gameObject.activeSelf ? _stage.Tooltip.Name.text : "";
            _stage.Leave(control);
            return said;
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
