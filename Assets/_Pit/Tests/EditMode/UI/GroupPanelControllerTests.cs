using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Locations;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI.GroupPanel;
using Pit.UI.Stash;
using Pit.UI.Wiki;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Pit.Tests.UI
{
    public sealed class GroupPanelControllerTests
    {
        private GroupPanelStage _stage = null!;
        // Away and watched, away, in the hub; two members each.
        private Entity _watched;
        private Entity _away;
        private Entity _home;

        [SetUp]
        public void CreateStage()
        {
            _stage = new GroupPanelStage();
            _watched = _stage.CreateGroup(2, "arena");
            _away = _stage.CreateGroup(2, "field");
            _home = _stage.CreateGroup(2);
            _stage.Sim.Observe(_watched);
            _stage.Refresh();
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
        }

        [Test]
        public void ClickLocationGroup_ObservesIt()
        {
            _stage.Click(_stage.Shown[1]);

            AssertObserved(_away);
        }

        [Test]
        public void ClickWatchedGroup_SendsNothing()
        {
            _stage.Click(Entry(0, 1));
            var selected = _stage.Selection.Selected;

            _stage.Click(_stage.Shown[0]);

            AssertObserved();
            Follow();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(selected));
        }

        [Test]
        public void ClickHubGroup_HubViewAndPicksFirstLivingMember()
        {
            Fell(_stage.Member(_home, 0));
            _stage.Refresh();

            _stage.Click(_stage.Shown[2]);

            AssertObserved(Entity.Null);
            Follow();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(_home, 1)));
            _stage.Click(_stage.Shown[2]);
            AssertObserved();
        }

        [Test]
        public void ClickHubGroup_AllFallen_PicksNobody()
        {
            Fell(_stage.Member(_home, 0));
            Fell(_stage.Member(_home, 1));
            _stage.Refresh();

            _stage.Click(_stage.Shown[2]);

            AssertObserved(Entity.Null);
            Follow();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void ClickMember_WatchedLocation_SelectsIt()
        {
            _stage.Click(Entry(0, 1));

            AssertObserved();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(_watched, 1)));
        }

        /// <summary>As a click on the drawn character does.</summary>
        [Test]
        public void ClickSelectedMember_AfterAPan_CameraFollowsAgain()
        {
            _stage.Camera.Pan(new Vector2(10f, 0f));
            Assert.That(_stage.Camera.IsFollowing, Is.False, "precondition: panned away");
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(_watched, 0)), "precondition: selected");

            _stage.Click(Entry(0, 0));

            Assert.That(_stage.Camera.IsFollowing, Is.True);
        }

        [Test]
        public void ClickMember_UnwatchedGroup_ObservesAndPicks()
        {
            _stage.Click(Entry(1, 1));

            AssertObserved(_away);
            Follow();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(_away, 1)));
        }

        /// <summary>Two groups in one location: only the watched one's members can be selected at once.</summary>
        [Test]
        public void ClickMember_AnotherGroupInTheWatchedLocation_ObservesAndPicks()
        {
            var neighbour = _stage.CreateGroup(2, "arena");
            _stage.Refresh();

            _stage.Click(Entry(3, 1));

            AssertObserved(neighbour);
            Follow();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(neighbour, 1)));
        }

        [Test]
        public void ClickDeadMember_ObservesAndPicks()
        {
            _stage.Sim.RequestDamage(_stage.Member(_away, 1), 100000);
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That(Entry(1, 1).Drawn.IsDead, Is.True, "precondition: dead");

            _stage.Click(Entry(1, 1));

            AssertObserved(_away);
            Follow();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(_away, 1)), "the clicked one, not the first living");
        }

        [Test]
        public void ClickDeadMember_WatchedGroup_SelectsIt_CameraFollows()
        {
            _stage.Sim.RequestDamage(_stage.Member(_watched, 1), 100000);
            _stage.Sim.Tick();
            _stage.Refresh();
            _stage.Camera.Pan(Vector2.right);
            Assert.That(_stage.Camera.IsFollowing, Is.False, "precondition: panned away");

            _stage.Click(Entry(0, 1));

            AssertObserved();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(_watched, 1)));
            Assert.That(_stage.Camera.IsFollowing, Is.True);
        }

        /// <summary>A loaded group's.</summary>
        [Test]
        public void ClickDeadHubMember_HubViewAndPicks()
        {
            Fell(_stage.Member(_home, 1));
            _stage.Refresh();

            _stage.Click(Entry(2, 1));

            AssertObserved(Entity.Null);
            Follow();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(_home, 1)));
        }

        [Test]
        public void ClickHubMember_HubViewAndPicks()
        {
            _stage.Click(Entry(2, 1));

            AssertObserved(Entity.Null);
            Follow();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(_home, 1)));
            _stage.Click(Entry(2, 0));
            AssertObserved();
            _stage.Refresh();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(_home, 0)));
        }

        /// <summary>Such as a watched group after its Recall.</summary>
        [Test]
        public void SelectInHub_StopsWatchingHubGroup()
        {
            _stage.Sim.Observe(_home);
            _stage.Refresh();
            Assert.That(_stage.Watched.Group, Is.EqualTo(_home), "precondition: watched, in the hub");

            _stage.Click(Entry(2, 1));
            AssertObserved(Entity.Null);
            _stage.Refresh();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(_home, 1)), "before the watch ends");
            Follow();
            Assert.That(_stage.Watched.Group, Is.EqualTo(Entity.Null));
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(_home, 1)), "and after it");

            _stage.Sim.Observe(_home);
            _stage.Refresh();
            _stage.Click(_stage.Shown[2]);
            AssertObserved(Entity.Null);
            Follow();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(_home, 0)), "a click on the group");
        }

        /// <summary>While the hub is closed its button is dimmed and says why; it comes back with the hub.</summary>
        [Test]
        public void HubButton_HubClosed_DimmedWithReason()
        {
            var button = _stage.View.HubButton;
            Assert.That(button.interactable, Is.True, "precondition: open");

            _stage.Sim.CloseLocation("hub");
            _stage.Refresh();
            _stage.Hover(button);

            Assert.That(button.interactable, Is.False);
            Assert.That((_stage.Tooltip.Name.text, _stage.Tooltip.Description.text), Is.EqualTo(("Village", LocationRefusals.HubClosed)));

            _stage.Sim.Queue(new CompleteTrainingRequest());
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That(button.interactable, Is.True);
            Assert.That(_stage.Tooltip.Description.text, Is.Not.EqualTo(LocationRefusals.HubClosed), "said while the pointer is still on it");
        }

        [Test]
        public void HubButton_ObservesNone()
        {
            _stage.Click(_stage.View.HubButton);

            AssertObserved(Entity.Null);
        }

        /// <summary>Decision 32: J toggles the quests window as G toggles the groups window, and does nothing while a field is typed in.</summary>
        [Test]
        public void Key_J_TogglesLikeG_TypingInAField_DoesNothing()
        {
            using var stage = new GroupPanelStage(hasWindows: true);
            using var input = new EditModeInput();
            stage.Controls.Start();
            stage.Refresh();

            input.Press(Key.J);
            stage.Refresh();
            input.Release();
            Assert.That(stage.Windows.IsOpen(WindowId.Quests), Is.True, "J opens it");
            input.Press(Key.G);
            stage.Refresh();
            input.Release();
            Assert.That((stage.Windows.IsOpen(WindowId.Groups), stage.Windows.IsOpen(WindowId.Quests)), Is.EqualTo((true, true)), "beside the groups window");
            input.Press(Key.J);
            stage.Refresh();
            input.Release();
            Assert.That(stage.Windows.IsOpen(WindowId.Quests), Is.True, "behind: J brings it to the front");
            input.Press(Key.J);
            stage.Refresh();
            input.Release();
            Assert.That(stage.Windows.IsOpen(WindowId.Quests), Is.False, "in front: J closes it");

            stage.Windows.Open(WindowId.Stash);
            stage.Refresh();
            var stash = stage.Ui.Canvas.GetComponentInChildren<StashView>();
            input.Focus(stash.Search.Field);
            input.Press(Key.J);
            stage.Refresh();
            input.Release();
            Assert.That(stage.Windows.IsOpen(WindowId.Quests), Is.False, "J is typed");
        }

        [Test]
        public void Key_TogglesIt()
        {
            using var stage = new GroupPanelStage(hasWindows: true);
            using var input = new EditModeInput();
            stage.Controls.Start();
            stage.Refresh();

            foreach (bool isOpen in new[] { true, false })
            {
                input.Press(Key.B);
                stage.Refresh();
                input.Release();
                Assert.That(stage.Windows.IsOpen(WindowId.Wiki), Is.EqualTo(isOpen));
            }

            stage.Windows.Open(WindowId.Wiki);
            stage.Refresh();
            input.Focus(stage.Ui.Canvas.GetComponentInChildren<WikiView>().Enemies.Search.Field);
            input.Press(Key.B);
            stage.Refresh();
            input.Release();
            Assert.That(stage.Windows.IsOpen(WindowId.Wiki), Is.True, "B is typed");
        }

        [Test]
        public void WikiButton_TogglesTheWindow()
        {
            using var stage = new GroupPanelStage(hasWindows: true);
            stage.Refresh();
            Assert.That(stage.View.WikiButton.gameObject.activeSelf, Is.True);

            stage.Click(stage.View.WikiButton);
            Assert.That(stage.Windows.IsOpen(WindowId.Wiki), Is.True);

            stage.Click(stage.View.WikiButton);
            Assert.That(stage.Windows.IsOpen(WindowId.Wiki), Is.False);
        }

        [Test]
        public void GroupsButton_DisabledWithoutTheWindow()
        {
            Assert.That(_stage.View.GroupsButton.interactable, Is.False);
        }

        /// <summary>The gear opens whatever window the Groups id has, on its group; a second click goes to another group in the open one.</summary>
        [Test]
        public void GroupGear_OpensGroupThroughInterface()
        {
            var ui = _stage.Ui;
            var factory = new GroupWindowFactory();
            ui.Add(1010, WindowKind.Global);
            _stage.Windows.Add(factory, ui.Config.WindowPrefabs.Single().Prefab);

            _stage.Click(_stage.Shown[1].GearButton);
            _stage.Click(_stage.Shown[2].GearButton);

            Assert.That(_stage.Windows.IsOpen(WindowId.Groups), Is.True);
            Assert.That(factory.Windows.Single().Opened, Is.EqualTo(new[] { _away, _home }));
        }

        [Test]
        public void ClickGroupGoneSinceDrawn_SendsNothing()
        {
            var group = _stage.Shown[1];
            var member = Entry(1, 0);
            var homeMember = Entry(2, 0);
            _stage.Sim.EntityManager.DestroyEntity(_stage.Member(_home, 0));
            _stage.Sim.EntityManager.DestroyEntity(_stage.Member(_away, 0));
            _stage.Sim.EntityManager.DestroyEntity(_away);

            _stage.Click(group);
            _stage.Click(member);
            _stage.Click(homeMember);

            AssertObserved();
        }

        /// <summary>A save made at the tick number shown last: the panel must not wait for the next tick.</summary>
        [Test]
        public void AfterLoad_SameTickNumber_ShowsLoadedState()
        {
            Fell(_stage.Member(_home, 0));
            _stage.RefreshOnRealTicks();
            Assert.That(Entry(2, 0).Drawn.IsDead, Is.False, "precondition: no tick and no load, so nothing new is read");

            _stage.Load.Finish(true);
            _stage.RefreshOnRealTicks();

            Assert.That(Entry(2, 0).Drawn.IsDead, Is.True, "the loaded state on the next frame");
        }

        private MemberEntryView Entry(int group, int member)
        {
            return _stage.MembersOf(_stage.Shown[group])[member];
        }

        private void Fell(Entity character)
        {
            _stage.Sim.EntityManager.SetComponentEnabled<Fallen>(character, true);
        }

        /// <summary>The simulation does what was sent, and the next frame shows it.</summary>
        private void Follow()
        {
            foreach (var sent in _stage.Orders.Sent.Where(sent => sent.Kind == SentCommandKind.ObserveGroup))
            {
                _stage.Sim.Queue(new ObserveGroupRequest { Group = sent.Target });
            }

            _stage.Orders.Sent.Clear();
            _stage.Sim.Tick();
            _stage.Refresh();
        }

        /// <summary>What was sent: a watch of each of these, and nothing else.</summary>
        private void AssertObserved(params Entity[] groups)
        {
            Assert.That(_stage.Orders.Sent.Select(sent => (sent.Kind, sent.Target)), Is.EqualTo(groups.Select(group => (SentCommandKind.ObserveGroup, group))));
        }

        /// <summary>A groups window of the test's own: not the controller, only what the panel asks of it.</summary>
        private sealed class GroupWindow : IWindow, IOpensOnGroup
        {
            public WindowId Id => WindowId.Groups;

            public WindowKind Kind => WindowKind.Global;

            public Entity Character => Entity.Null;

            public List<Entity> Opened { get; } = new List<Entity>();

            public void OpenGroup(Entity group)
            {
                Opened.Add(group);
            }

            public void Refresh(float now)
            {
            }

            public void Close()
            {
            }
        }

        private sealed class GroupWindowFactory : IWindowFactory
        {
            public WindowId Id => WindowId.Groups;

            public List<GroupWindow> Windows { get; } = new List<GroupWindow>();

            public void Prepare(WindowView view)
            {
            }

            public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
            {
                var window = new GroupWindow();
                Windows.Add(window);
                return window;
            }
        }
    }
}
