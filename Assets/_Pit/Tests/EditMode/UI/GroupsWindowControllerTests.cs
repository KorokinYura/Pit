using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Groups;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Pit.Tests.UI
{
    public sealed class GroupsWindowControllerTests
    {
        private GroupsWindowStage _stage = null!;
        // In the pool, by id.
        private Entity _first;
        private Entity _second;
        private Entity _third;

        [SetUp]
        public void CreateStage()
        {
            _stage = new GroupsWindowStage();
            _first = _stage.HirePool("first");
            _second = _stage.HirePool("second");
            _third = _stage.HirePool("third");
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
        }

        [Test]
        public void Open_IsGlobal_ClosesOtherGlobal()
        {
            using var ui = new UiStage();
            ui.UseShippedWindows();
            var shipped = ui.Config.WindowPrefabs;
            var other = ui.Add(1010, WindowKind.Global);
            ui.Config.WindowPrefabs = shipped.Concat(ui.Config.WindowPrefabs).ToArray();
            var panel = _stage.Panel;
            panel.Refresh();
            using var windows = ui.CreateStack(panel.CreateGroupsFactory(ui));
            windows.Open(other);

            var window = windows.Open(WindowId.Groups);

            Assert.That(window.Kind, Is.EqualTo(WindowKind.Global));
            Assert.That(window.Character, Is.EqualTo(Entity.Null));
            Assert.That(windows.IsOpen(other), Is.False);
            Assert.That(ui.Canvas.GetComponentInChildren<WindowView>().Title.color, Is.EqualTo(ui.Config.TitleColor));
            Assert.That(windows.IsOpen(WindowId.Groups), Is.True);
        }

        /// <summary>Closed by its X, by Esc or by another global window.</summary>
        [Test]
        public void MovedWindow_ReopensWhereItWas()
        {
            using var ui = new UiStage();
            ui.UseShippedWindows();
            var shipped = ui.Config.WindowPrefabs;
            var other = ui.Add(1010, WindowKind.Global);
            ui.Config.WindowPrefabs = shipped.Concat(ui.Config.WindowPrefabs).ToArray();
            var panel = _stage.Panel;
            panel.Refresh();
            using var windows = ui.CreateStack(panel.CreateGroupsFactory(ui));
            var view = OpenIn(ui, windows);
            Assert.That(view.Rect.anchoredPosition, Is.EqualTo(Vector2.zero), "in the middle the first time");
            ui.DragTitle(view, new Vector2(120f, 80f));
            var place = new Vector2(120f, 80f) / UiStage.Scale;
            Assert.That(view.Rect.anchoredPosition, Is.EqualTo(place));

            view.CloseButton.onClick.Invoke();
            view = OpenIn(ui, windows);
            Assert.That(view.Rect.anchoredPosition, Is.EqualTo(place), "after its X");

            windows.TryCloseFocused();
            view = OpenIn(ui, windows);
            Assert.That(view.Rect.anchoredPosition, Is.EqualTo(place), "after Esc");

            windows.Open(other);
            Assert.That(windows.IsOpen(WindowId.Groups), Is.False);
            view = OpenIn(ui, windows);
            Assert.That(view.Rect.anchoredPosition, Is.EqualTo(place), "after another global window");
        }

        [Test]
        public void GroupsButton_OpensTheWindow()
        {
            _stage.Panel.Refresh();
            Assert.That(_stage.Panel.View.GroupsButton.interactable, Is.True);

            _stage.Click(_stage.Panel.View.GroupsButton);

            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Groups), Is.True);
        }

        [Test]
        public void GroupsKey_Toggles()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            _stage.Panel.Refresh();

            input.Press(Key.G);
            _stage.Panel.Refresh();
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Groups), Is.True);
            input.Release();
            _stage.Panel.Refresh();

            input.Press(Key.G);
            _stage.Panel.Refresh();

            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Groups), Is.False);
        }

        /// <summary>A group's gear shows its settings and a member's right click its inventory, and they close nothing.</summary>
        [Test]
        public void RightClickMember_And_GearButton_DoNotToggle()
        {
            var group = _stage.Panel.CreateGroup(1);
            _stage.Open();
            var member = _stage.Panel.MembersOf(_stage.Panel.Shown[0])[0];
            _stage.Panel.RightClick(member);
            _stage.Panel.RightClick(member);
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Inventory, _stage.Panel.Member(group, 0)), Is.True);

            _stage.Click(_stage.Panel.Shown[0].GearButton);
            _stage.Click(_stage.Panel.Shown[0].GearButton);
            _stage.Panel.Refresh();
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Groups), Is.True);
            Assert.That(_stage.View.Settings.gameObject.activeSelf, Is.True);

            _stage.Click(_stage.Panel.View.GroupsButton);
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Groups), Is.False);
        }

        [Test]
        public void CharacterPayloadOnTile_SendsMove()
        {
            var group = _stage.Panel.CreateGroup(2);
            var other = _stage.Panel.CreateGroup(1);
            var member = _stage.Panel.Member(group, 1);
            _stage.OpenSettings(group);
            var plain = _stage.Tile(other).Control.image.sprite;
            _stage.BeginDrag(MemberRow(member));
            Assert.That(_stage.Tile(other).Control.image.sprite, Is.Not.SameAs(plain), "a tile it can go to is lit");

            _stage.DropOn(MemberRow(member), _stage.Tile(other));
            AssertMoved((member, other));
            Assert.That(_stage.Tile(other).Control.image.sprite, Is.SameAs(plain));
            _stage.Panel.GroupOrders.Moves.Clear();
            _stage.Drag(MemberRow(member), _stage.View.PoolTile);
            AssertMoved((member, Entity.Null));
        }

        [Test]
        public void DropPoolCharacterOnGroupTile_SendsMove()
        {
            var group = _stage.Panel.CreateGroup(2);
            _stage.Open();

            Assert.That(_stage.BeginDrag(_stage.PoolRow(_second)), Is.False, "a drag is no click");
            Assert.That(_stage.Panel.Parts.IsDragIconShown, Is.True);
            Assert.That(_stage.Panel.Parts.DragIcon.Name.text, Is.EqualTo("second"));
            _stage.DropOn(_stage.PoolRow(_second), _stage.Tiles[0]);

            AssertMoved((_second, group));
            Assert.That(_stage.Panel.Parts.IsDragIconShown, Is.False);
            Assert.That(_stage.Panel.Orders.Sent, Is.Empty, "and nothing else");
        }

        [Test]
        public void DropPoolCharacterOnTileOfGroupInLocation_Lit_Joins()
        {
            var group = _stage.Panel.CreateGroup(1, "arena");
            _stage.Open();
            var plain = _stage.Tile(group).Control.image.sprite;

            _stage.BeginDrag(_stage.PoolRow(_second));
            Assert.That(_stage.Tile(group).Control.image.sprite, Is.Not.SameAs(plain), "lit");
            _stage.DropOn(_stage.PoolRow(_second), _stage.Tile(group));

            AssertMoved((_second, group));
            _stage.Sim.MoveMember(_second, group);
            Assert.That(_stage.Sim.RejectionReasons(), Is.Empty);
            _stage.OpenSettings(group);
            AssertOrder(_stage.Panel.Member(group, 0), _second);
        }

        /// <summary>Every tile but its own lights, also where the simulation refuses the move: the refusal says why.</summary>
        [Test]
        public void DropMemberOfGroupInLocationOnAnotherTile_Lit_Refused()
        {
            var from = _stage.Panel.CreateGroup(1, "arena");
            var to = _stage.Panel.CreateGroup(1);
            var member = _stage.Panel.Member(from, 0);
            _stage.Open();
            _stage.OpenSettings(from);
            var plain = _stage.Tile(to).Control.image.sprite;

            _stage.BeginDrag(MemberRow(member));
            Assert.That(_stage.Tile(to).Control.image.sprite, Is.Not.SameAs(plain), "lit");
            _stage.DropOn(MemberRow(member), _stage.Tile(to));

            AssertMoved((member, to));
            _stage.Sim.MoveMember(member, to);
            Assert.That(_stage.Sim.RejectionReasons(), Is.EqualTo(new[] { "Only in the village." }));
            Assert.That(Members(from), Is.EqualTo(new[] { member }));
        }

        /// <summary>The pool view has no one in a group; the member list (Task 10b) drags the same way, so the tile is asked directly.</summary>
        [Test]
        public void DropOnPoolTile_SendsMoveToPool()
        {
            var group = _stage.Panel.CreateGroup(2);
            _stage.Open();
            _stage.BeginDrag(_stage.PoolRow(_second));
            // It joins a group while it is dragged.
            _stage.Sim.MoveMember(_second, group);
            _stage.Panel.Refresh();

            _stage.DropOn(_stage.View.Pool.Rows[0], _stage.View.PoolTile);

            AssertMoved((_second, Entity.Null));
        }

        [Test]
        public void DropOnOwnGroup_SendsNothing()
        {
            var group = _stage.Panel.CreateGroup(1);
            _stage.Open();
            _stage.Drag(_stage.PoolRow(_first), _stage.View.PoolTile);
            Assert.That(_stage.Panel.GroupOrders.Moves, Is.Empty, "already in the pool");

            _stage.BeginDrag(_stage.PoolRow(_first));
            _stage.Sim.MoveMember(_first, group);
            _stage.Panel.Refresh();
            _stage.DropOn(_stage.View.Pool.Rows[0], _stage.Tiles[0]);

            Assert.That(_stage.Panel.GroupOrders.Moves, Is.Empty);
        }

        [Test]
        public void DropOnAddTile_OrNowhere_SendsNothing()
        {
            _stage.Open();

            _stage.Drag(_stage.PoolRow(_first), _stage.View.AddTile);
            _stage.Drag(_stage.PoolRow(_first), _stage.View.Pool);

            Assert.That(_stage.Panel.GroupOrders.Moves, Is.Empty);
            Assert.That(_stage.Panel.Orders.Sent, Is.Empty);
        }

        [Test]
        public void DropCharacterChangedSinceDrawn_SendsNothing()
        {
            var group = _stage.Panel.CreateGroup(1);
            var gone = _stage.Panel.CreateGroup(1);
            _stage.Open();

            _stage.BeginDrag(_stage.PoolRow(_first));
            _stage.Sim.EntityManager.SetComponentData(_first, new PersistentId { Value = 987654 });
            _stage.DropOn(_stage.PoolRow(_first), _stage.Tiles[0]);

            _stage.BeginDrag(_stage.PoolRow(_second));
            _stage.Sim.EntityManager.DestroyEntity(_second);
            _stage.DropOn(_stage.PoolRow(_second), _stage.Tiles[0]);

            _stage.BeginDrag(_stage.PoolRow(_third));
            _stage.Sim.EntityManager.DestroyEntity(gone);
            _stage.DropOn(_stage.PoolRow(_third), _stage.Tiles[1]);

            Assert.That(_stage.Panel.GroupOrders.Moves, Is.Empty);
            Assert.That(_stage.Sim.EntityManager.Exists(group), Is.True, "precondition: that tile's group is there");
        }

        /// <summary>Its row goes, and with it the event that would end the drag.</summary>
        [Test]
        public void DraggedCharacterGone_DragStops()
        {
            _stage.Open();
            _stage.BeginDrag(_stage.PoolRow(_first));
            Assert.That(_stage.Panel.Parts.IsDragIconShown, Is.True, "precondition: dragged");

            _stage.Sim.EntityManager.DestroyEntity(_first);
            _stage.Panel.Refresh();

            Assert.That(_stage.Panel.Parts.IsDragIconShown, Is.False);
        }

        [Test]
        public void Create_SendsChosenInOrderWithModeAndName()
        {
            _stage.OpenCreate();
            var create = _stage.View.Create;
            Choose(_third);
            Choose(_first);
            Choose(_second);
            Choose(_third);
            Choose(_third);
            AssertChosen(_first, _second, _third);
            // The last one to the front: over the first row's upper half.
            _stage.BeginDrag(_stage.Row(create.Members, _third));
            DropAtPlace(_third, 0);
            AssertChosen(_third, _first, _second);
            // And the first behind the second: a place past itself.
            _stage.BeginDrag(_stage.Row(create.Members, _first));
            DropAtPlace(_first, 3);
            AssertChosen(_third, _second, _first);
            // Over the second's lower half: after it.
            _stage.BeginDrag(_stage.Row(create.Members, _third));
            DropAtPlace(_third, 2);
            AssertChosen(_second, _third, _first);
            Assert.That(create.Modes.Defend.IsChosen, Is.True, "the preset");
            _stage.Click(create.Modes.Spread);
            create.Name.Field.text = "Scouts";
            _stage.Panel.Refresh();
            Assert.That(create.Modes.Spread.IsChosen, Is.True);
            Assert.That(create.Modes.Defend.IsChosen, Is.False);

            _stage.Click(create.CreateButton);

            var sent = _stage.Panel.Orders.Created.Single();
            Assert.That(sent.Characters, Is.EqualTo(new[] { _second, _third, _first }));
            Assert.That(sent.Mode, Is.EqualTo(GroupTargetMode.Spread));
            Assert.That(sent.Name, Is.EqualTo("Scouts"));
            Assert.That(_stage.Panel.GroupOrders.Reorders, Is.Empty, "the order is the window's own until then");
        }

        [Test]
        public void TypingInNameField_GameKeysIgnored()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            _stage.OpenCreate();
            var controls = _stage.Panel.Controls;
            var keys = new[]
            {
                (Key.Space, controls.Actions!.World.ToggleAuto), (Key.Enter, controls.Actions.World.Follow),
                (Key.G, controls.Actions.Ui.OpenGroups), (Key.Digit1, controls.Actions.Ui.Slot1), (Key.Digit0, controls.Actions.Ui.Slot10),
            };
            foreach (var (key, action) in keys)
            {
                input.Press(key);
                Assert.That(controls.IsPressed(action), Is.True, $"precondition: {key} works");
                input.Release();
            }

            input.Focus(_stage.View.Create.Name.Field);
            Assert.That(_stage.View.Create.Name.Field.isFocused, Is.True, "precondition: typing");
            foreach (var (key, action) in keys)
            {
                input.Press(key);
                Assert.That(controls.IsPressed(action), Is.False, key.ToString());
                input.Release();
            }

            Assert.That(controls.TryLeaveField(), Is.True, "Esc leaves the field");
            Assert.That(_stage.View.Create.Name.Field.isFocused, Is.False);
            Assert.That(controls.TryLeaveField(), Is.False, "and then closes the window");
            input.Press(Key.G);
            Assert.That(controls.IsPressed(controls.Actions.Ui.OpenGroups), Is.True);
        }

        /// <summary>G doesn't bring the window to the front, and Esc, through the UI loop, leaves the field and only then closes the window.</summary>
        [Test]
        public void TypingInNameField_PanelAndLoopObeyIt()
        {
            using var input = new EditModeInput();
            using var bar = new BottomBarStage();
            var panel = _stage.Panel;
            panel.Controls.Start();
            _stage.OpenCreate();
            var loop = _stage.CreateLoop(bar);
            var window = _stage.View.transform;
            window.SetAsFirstSibling();
            input.Focus(_stage.View.Create.Name.Field);

            input.Press(Key.G);
            panel.Refresh();
            Assert.That(window.GetSiblingIndex(), Is.Zero, "G is typed");
            input.Release();

            input.Press(Key.Escape);
            loop.LateTick();
            input.Release();
            Assert.That(panel.Windows.IsOpen(WindowId.Groups), Is.True, "the first Esc leaves the field");
            Assert.That(_stage.View.Create.Name.Field.isFocused, Is.False);

            input.Press(Key.Escape);
            loop.LateTick();
            Assert.That(panel.Windows.IsOpen(WindowId.Groups), Is.False, "the second closes the window");
        }

        /// <summary>Enter and Esc end the typing in the middle of the frame; that frame's keys are still the field's.</summary>
        [Test]
        public void TypingEndedThisFrame_KeysStillIgnored()
        {
            using var input = new EditModeInput();
            var controls = _stage.Panel.Controls;
            controls.Start();
            _stage.OpenCreate();
            input.Focus(_stage.View.Create.Name.Field);
            input.Press(Key.G);
            controls.Tick();
            _stage.View.Create.Name.Field.DeactivateInputField();
            Assert.That(controls.IsPressed(controls.Actions!.Ui.OpenGroups), Is.False);
            Assert.That(controls.TryLeaveField(), Is.True);

            controls.Tick();
            Assert.That(controls.IsTyping, Is.False, "the next frame");
        }

        [TestCase("abcdefghijklmnopqrstuvwxyz0123456789", "abcdefghijklmnopqrstuvwx")]
        // Two bytes each: 29 bytes hold 14 of them.
        [TestCase("АБВГДЕЖЗИЙКЛМНОПРСТ", "АБВГДЕЖЗИЙКЛМН")]
        [TestCase("Scouts", "Scouts")]
        public void NameField_HoldsNoMoreThanTheSimulationDoes(string typed, string kept)
        {
            _stage.OpenCreate();

            _stage.View.Create.Name.Field.text = typed;

            Assert.That(_stage.View.Create.Name.Text, Is.EqualTo(kept));
        }

        [Test]
        public void NameHint_IsTheDefaultName()
        {
            _stage.Sim.Rename(_stage.Panel.CreateGroup(1), "Group 2");
            _stage.OpenCreate();
            Assert.That(_stage.View.Create.Name.Hint.text, Is.EqualTo("Group 1"));

            var group = _stage.Panel.CreateGroup(1);
            _stage.Panel.Refresh();

            Assert.That(_stage.Sim.EntityManager.GetComponentData<GroupName>(group).Value.ToString(), Is.EqualTo("Group 1"), "what the simulation gave");
            Assert.That(_stage.View.Create.Name.Hint.text, Is.EqualTo("Group 3"));
        }

        [Test]
        public void Create_DisabledWhenNoneChosenOrPastLimit()
        {
            _stage.Panel.CreateGroup(2);
            _stage.Sim.SetSingleton(new ActiveCharacterLimit { Value = 4 });
            _stage.OpenCreate();
            var button = _stage.View.Create.CreateButton;
            Assert.That(button.interactable, Is.False, "nobody");
            _stage.Click(button);

            Choose(_first);
            Choose(_second);
            Assert.That(button.interactable, Is.True, "up to the limit");

            Choose(_third);
            Assert.That(button.interactable, Is.False, "past it");
            _stage.Click(button);
            Assert.That(_stage.Panel.Orders.Created, Is.Empty);
        }

        [Test]
        public void Create_ChosenLeftPool_DroppedFromList()
        {
            var group = _stage.Panel.CreateGroup(1);
            _stage.OpenCreate();
            Choose(_first);
            Choose(_second);
            Choose(_third);

            _stage.Sim.MoveMember(_first, group);
            _stage.Sim.EntityManager.DestroyEntity(_second);
            _stage.Panel.Refresh();
            AssertChosen(_third);
            _stage.Sim.MoveMember(_first, Entity.Null);
            _stage.Panel.Refresh();
            AssertChosen(_third);

            _stage.Sim.EntityManager.DestroyEntity(_third);
            _stage.Click(_stage.View.Create.CreateButton);
            Assert.That(_stage.Panel.Orders.Created, Is.Empty, "gone since the frame was drawn");
        }

        [Test]
        public void Create_ReturnsToPoolView_SecondClickSendsNothing()
        {
            _stage.OpenCreate();
            Choose(_first);
            _stage.View.Create.Name.Field.text = "Scouts";
            var button = _stage.View.Create.CreateButton;

            _stage.Click(button);
            _stage.Click(button);
            _stage.Panel.Refresh();
            _stage.Click(button);

            Assert.That(_stage.Panel.Orders.Created, Has.Count.EqualTo(1));
            Assert.That(_stage.View.Pool.gameObject.activeSelf, Is.True);
            Assert.That(_stage.View.Create.gameObject.activeSelf, Is.False);
            _stage.Click(_stage.View.AddTile.Control);
            _stage.Panel.Refresh();
            AssertChosen();
            Assert.That(_stage.View.Create.Name.Text, Is.Empty, "a new one starts blank");
        }

        [Test]
        public void ClickChosenMember_RemovesIt()
        {
            _stage.OpenCreate();
            Choose(_first);
            Choose(_second);

            _stage.Click(_stage.Row(_stage.View.Create.Members, _first));
            _stage.Panel.Refresh();

            AssertChosen(_second);
        }

        [Test]
        public void PoolTile_LeavesTheCreateView()
        {
            _stage.OpenCreate();
            Assert.That(_stage.View.Create.gameObject.activeSelf, Is.True);
            Assert.That(_stage.View.Pool.gameObject.activeSelf, Is.False);
            Assert.That(_stage.View.AddTile.Control.IsChosen, Is.True);

            _stage.Click(_stage.View.PoolTile.Control);
            _stage.Panel.Refresh();

            Assert.That(_stage.View.Create.gameObject.activeSelf, Is.False);
            Assert.That(_stage.View.Pool.gameObject.activeSelf, Is.True);
            Assert.That(_stage.View.PoolTile.Control.IsChosen, Is.True);
            Assert.That(_stage.View.AddTile.Control.IsChosen, Is.False);
        }

        [Test]
        public void ClickHubCharacter_HubViewAndPick()
        {
            var away = _stage.Panel.CreateGroup(1, "arena");
            _stage.Sim.Observe(away);
            _stage.Open();

            _stage.Click(_stage.PoolRow(_second));

            Assert.That(_stage.Panel.Orders.Sent.Single().Kind, Is.EqualTo(SentCommandKind.ObserveGroup));
            Assert.That(_stage.Panel.Orders.Sent.Single().Target, Is.EqualTo(Entity.Null));
            _stage.Sim.Observe(Entity.Null);
            _stage.Panel.Refresh();
            Assert.That(_stage.Panel.Selection.Selected, Is.EqualTo(_second));

            _stage.Click(_stage.PoolRow(_third));
            _stage.Panel.Refresh();
            Assert.That(_stage.Panel.Orders.Sent, Has.Count.EqualTo(1), "already in the hub view");
            Assert.That(_stage.Panel.Selection.Selected, Is.EqualTo(_third));
        }

        /// <summary>The watched group came back with its Recall.</summary>
        [Test]
        public void ClickPoolCharacter_StopsWatchingHubGroup()
        {
            var home = _stage.Panel.CreateGroup(1);
            _stage.Sim.Observe(home);
            _stage.Open();

            _stage.Click(_stage.PoolRow(_second));

            var sent = _stage.Panel.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Target), Is.EqualTo((SentCommandKind.ObserveGroup, Entity.Null)));
            _stage.Panel.Refresh();
            Assert.That(_stage.Panel.Selection.Selected, Is.EqualTo(_second));
        }

        [Test]
        public void GearButton_OpensGroupsWindowAtGroup()
        {
            var first = _stage.Panel.CreateGroup(1);
            var second = _stage.Panel.CreateGroup(1);
            _stage.Panel.Refresh();

            _stage.Click(_stage.Panel.Shown[1].GearButton);
            _stage.Panel.Refresh();
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Groups), Is.True);
            Assert.That(_stage.View.Settings.isActiveAndEnabled, Is.True);
            Assert.That(_stage.Tile(second).Control.IsChosen, Is.True);

            _stage.Click(_stage.Panel.Shown[0].GearButton);
            _stage.Panel.Refresh();
            Assert.That(_stage.Tile(first).Control.IsChosen, Is.True, "the open window goes to the other one");
            Assert.That(_stage.Shown(_stage.View.Settings.Members).Single().Drawn.Character, Is.EqualTo(_stage.Panel.Member(first, 0)));
            Assert.That(_stage.Panel.Orders.Sent, Is.Empty, "no group is watched for it");

            _stage.Sim.EntityManager.DestroyEntity(second);
            _stage.Click(_stage.Panel.Shown[1].GearButton);
            _stage.Panel.Refresh();
            Assert.That(_stage.View.Pool.gameObject.activeSelf, Is.True, "gone since it was drawn: the Pool");
        }

        [Test]
        public void ClickCharacterGoneSinceDrawn_SendsNothing()
        {
            var away = _stage.Panel.CreateGroup(1, "arena");
            _stage.Sim.Observe(away);
            _stage.Open();
            var row = _stage.PoolRow(_second);
            _stage.Sim.EntityManager.DestroyEntity(_second);

            _stage.Click(row);

            Assert.That(_stage.Panel.Orders.Sent, Is.Empty);
        }

        [Test]
        public void ActiveCount_Shown()
        {
            _stage.Panel.CreateGroup(2);
            _stage.Open();
            Assert.That(_stage.View.Active.text, Is.EqualTo("Active: 2 / 100"));

            _stage.Sim.SetSingleton(new ActiveCharacterLimit { Value = 7 });
            _stage.Panel.CreateGroup(1);
            _stage.Panel.Refresh();

            Assert.That(_stage.View.Active.text, Is.EqualTo("Active: 3 / 7"));
        }

        [Test]
        public void SingleClickTile_OpensSettings()
        {
            var group = _stage.Panel.CreateGroup(3);
            var other = _stage.Panel.CreateGroup(1);
            var members = Members(group);
            _stage.Sim.Reorder(group, members[2], members[0], members[1]);
            _stage.Open();

            _stage.Click(_stage.Tile(group));
            _stage.Panel.Refresh();
            var settings = _stage.View.Settings;
            Assert.That(settings.gameObject.activeSelf, Is.True);
            Assert.That(_stage.View.Pool.gameObject.activeSelf, Is.False);
            AssertOrder(members[2], members[0], members[1]);
            Assert.That(settings.Name.Text, Is.EqualTo("Group 1"));
            Assert.That(settings.Place.text, Is.EqualTo("Village"));
            Assert.That(_stage.Tile(group).Control.IsChosen, Is.True);
            Assert.That(_stage.Tile(other).Control.IsChosen, Is.False);
            Assert.That(_stage.View.PoolTile.Control.IsChosen, Is.False);

            _stage.Click(_stage.Tile(other));
            _stage.Panel.Refresh();
            AssertOrder(_stage.Panel.Member(other, 0));
            Assert.That(settings.Name.Text, Is.EqualTo("Group 2"));
            Assert.That(_stage.Tile(group).Control.IsChosen, Is.False);

            _stage.Click(settings.BackButton);
            _stage.Panel.Refresh();
            AssertPoolShown();
            Assert.That(_stage.Tile(other).Control.IsChosen, Is.False);
        }

        [Test]
        public void Settings_OtherGroupOpened_ListAtTop()
        {
            var group = _stage.Panel.CreateGroup(3);
            var other = _stage.Panel.CreateGroup(3);
            _stage.OpenSettings(group);
            var scroll = _stage.View.Settings.Members.Scroll;
            scroll.content.anchoredPosition = new Vector2(0f, 30f);

            _stage.Sim.Rename(group, "Wolves");
            _stage.Panel.Refresh();
            Assert.That(_stage.View.Settings.Name.Text, Is.EqualTo("Wolves"), "precondition: drawn again");
            Assert.That(scroll.content.anchoredPosition.y, Is.EqualTo(30f), "the same group");

            _stage.Click(_stage.Tile(other));
            _stage.Panel.Refresh();
            Assert.That(scroll.content.anchoredPosition.y, Is.Zero);
        }

        [Test]
        public void CreateOpened_ListsAtTop()
        {
            _stage.OpenCreate();
            var create = _stage.View.Create;
            var lists = new[] { create.Candidates, create.Members };
            foreach (var list in lists)
            {
                list.Scroll.content.anchoredPosition = new Vector2(0f, 30f);
            }

            _stage.Click(_stage.View.PoolTile.Control);
            _stage.Panel.Refresh();
            _stage.Click(_stage.View.AddTile.Control);
            _stage.Panel.Refresh();

            Assert.That(lists.Select(list => list.Scroll.content.anchoredPosition.y), Is.All.Zero);
        }

        [Test]
        public void ClickTile_GroupGoneSinceDrawn_PoolShown()
        {
            var group = _stage.Panel.CreateGroup(1);
            _stage.Panel.CreateGroup(1);
            _stage.OpenCreate();

            _stage.Sim.Disband(group);
            _stage.Click(_stage.Tile(group));
            _stage.Panel.Refresh();

            AssertPoolShown();
        }

        [Test]
        public void ClickTile_LocationsShown_SettingsAgain()
        {
            var group = _stage.Panel.CreateGroup(1);
            _stage.OpenSettings(group);
            _stage.Click(_stage.View.Settings.SendButton);
            _stage.Panel.Refresh();
            Assert.That(_stage.View.Locations.gameObject.activeSelf, Is.True, "precondition");

            _stage.Click(_stage.Tile(group));
            _stage.Panel.Refresh();

            Assert.That(_stage.View.Settings.gameObject.activeSelf, Is.True);
            Assert.That(_stage.View.Locations.gameObject.activeSelf, Is.False);
        }

        /// <summary>A character dragged from the group a tile opened, onto another group's tile: it moves, and that tile opens nothing.</summary>
        [Test]
        public void DragFromTile_StillMoves()
        {
            var group = _stage.Panel.CreateGroup(2);
            var other = _stage.Panel.CreateGroup(1);
            var member = _stage.Panel.Member(group, 1);
            _stage.OpenSettings(group);

            _stage.Drag(_stage.Row(_stage.View.Settings.Members, member), _stage.Tile(other));
            _stage.Panel.Refresh();

            Assert.That(_stage.Panel.GroupOrders.Moves, Is.EqualTo(new[] { (member, other) }));
            Assert.That(_stage.Tile(group).Control.IsChosen, Is.True, "its settings stay");
            Assert.That(_stage.Tile(other).Control.IsChosen, Is.False);
        }

        [Test]
        public void DragMember_SendsReorderWithWholeOrder()
        {
            var group = _stage.Panel.CreateGroup(3);
            var members = Members(group);
            _stage.OpenSettings(group);

            DragMember(members[2], 0);

            AssertReorders(group, new[] { members[2], members[0], members[1] });
            AssertOrder(members[2], members[0], members[1]);
        }

        [Test]
        public void DragMemberToItsOwnPlace_SendsNothing()
        {
            var group = _stage.Panel.CreateGroup(3);
            var members = Members(group);
            _stage.OpenSettings(group);

            DragMember(members[1], 1);
            DragMember(members[1], 2);

            Assert.That(_stage.Panel.GroupOrders.Reorders, Is.Empty);
            AssertOrder(members);
        }

        [Test]
        public void ReorderInLocation_Sent()
        {
            var group = _stage.Panel.CreateGroup(2, "arena");
            var members = Members(group);
            _stage.OpenSettings(group);

            DragMember(members[0], 2);

            AssertReorders(group, new[] { members[1], members[0] });
        }

        [Test]
        public void DragMemberOnPoolTile_SendsMoveToPool()
        {
            var group = _stage.Panel.CreateGroup(2);
            var members = Members(group);
            _stage.OpenSettings(group);

            _stage.Drag(MemberRow(members[0]), _stage.View.PoolTile);

            AssertMoved((members[0], Entity.Null));
            _stage.Sim.MoveMember(members[0], Entity.Null);
            _stage.Panel.Refresh();
            AssertOrder(members[1]);
            _stage.Sim.MoveMember(members[1], Entity.Null);
            _stage.Panel.Refresh();
            AssertPoolShown();
        }

        [Test]
        public void DragMemberOnOtherTile_SendsMove()
        {
            var group = _stage.Panel.CreateGroup(2);
            var other = _stage.Panel.CreateGroup(1);
            var member = _stage.Panel.Member(group, 1);
            _stage.OpenSettings(group);

            _stage.Drag(MemberRow(member), _stage.Tile(group));
            Assert.That(_stage.Panel.GroupOrders.Moves, Is.Empty, "its own group");
            _stage.Drag(MemberRow(member), _stage.Tile(other));

            AssertMoved((member, other));
            Assert.That(_stage.Panel.GroupOrders.Reorders, Is.Empty);
        }

        [Test]
        public void ClickMember_SelectsIt()
        {
            var group = _stage.Panel.CreateGroup(2);
            _stage.OpenSettings(group);

            _stage.Click(MemberRow(_stage.Panel.Member(group, 1)));
            _stage.Panel.Refresh();

            Assert.That(_stage.Panel.Selection.Selected, Is.EqualTo(_stage.Panel.Member(group, 1)));
        }

        [Test]
        public void ClickDeadMember_SelectsIt()
        {
            var group = _stage.Panel.CreateGroup(2, "arena");
            var dead = _stage.Panel.Member(group, 1);
            _stage.Sim.Observe(group);
            _stage.Sim.RequestDamage(dead, 100000);
            _stage.Sim.Tick();
            _stage.OpenSettings(group);

            _stage.Click(MemberRow(dead));
            _stage.Panel.Refresh();

            Assert.That(_stage.Panel.Selection.Selected, Is.EqualTo(dead));
        }

        [Test]
        public void ModeToggle_SendsTargetMode()
        {
            var group = _stage.Panel.CreateGroup(1);
            _stage.OpenSettings(group);
            var modes = _stage.View.Settings.Modes;
            Assert.That(modes.Defend.IsChosen, Is.True, "the group's");

            _stage.Click(modes.Focus);

            var sent = _stage.Panel.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Target, sent.GroupMode), Is.EqualTo((SentCommandKind.GroupMode, group, GroupTargetMode.Focus)));
            Assert.That(modes.Focus.IsChosen, Is.False, "until the simulation has it");
            _stage.Sim.SetGroupTargetMode(group, GroupTargetMode.Focus);
            _stage.Panel.Refresh();
            Assert.That(modes.Focus.IsChosen, Is.True);
            Assert.That(modes.Defend.IsChosen, Is.False);
        }

        [Test]
        public void RenameField_SendsOnceOnCommit_UnchangedSendsNothing()
        {
            using var input = new EditModeInput();
            var group = _stage.Panel.CreateGroup(1);
            _stage.OpenSettings(group);
            var field = _stage.View.Settings.Name.Field;
            var renames = _stage.Panel.GroupOrders.Renames;

            input.Focus(field);
            field.DeactivateInputField();
            input.Focus(field);
            field.text = "  Group 1 ";
            field.DeactivateInputField();
            Assert.That(renames, Is.Empty, "unchanged");
            Assert.That(field.text, Is.EqualTo("Group 1"));

            input.Focus(field);
            field.text = " Scouts ";
            Assert.That(renames, Is.Empty, "still typing");
            field.DeactivateInputField();
            _stage.Panel.Refresh();

            Assert.That(renames, Is.EqualTo(new[] { (group, "Scouts") }));
            Assert.That(field.text.Trim(), Is.EqualTo("Scouts"));
            _stage.Sim.Rename(group, "Scouts");
            _stage.Panel.Refresh();
            Assert.That(field.text, Is.EqualTo("Scouts"));
            Assert.That(renames, Has.Count.EqualTo(1));
        }

        [Test]
        public void RenameField_Blank_ReturnsToTheName()
        {
            using var input = new EditModeInput();
            _stage.OpenSettings(_stage.Panel.CreateGroup(1));
            var field = _stage.View.Settings.Name.Field;

            input.Focus(field);
            field.text = "   ";
            field.DeactivateInputField();

            Assert.That(_stage.Panel.GroupOrders.Renames, Is.Empty);
            Assert.That(field.text, Is.EqualTo("Group 1"));
        }

        [Test]
        public void RenameField_LeftByEsc_DiscardsTheEdit()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            var group = _stage.Panel.CreateGroup(1);
            _stage.OpenSettings(group);
            var field = _stage.View.Settings.Name.Field;
            input.Focus(field);
            field.text = "Scouts";

            Assert.That(_stage.Panel.Controls.TryLeaveField(), Is.True);

            Assert.That(field.isFocused, Is.False);
            Assert.That(_stage.Panel.GroupOrders.Renames, Is.Empty);
            Assert.That(field.text, Is.EqualTo("Group 1"));

            // Renamed while it was typed in: Esc shows the newest name.
            input.Focus(field);
            field.text = "Scouts";
            _stage.Sim.Rename(group, "Rats");
            _stage.Panel.Refresh();
            _stage.Panel.Controls.TryLeaveField();
            Assert.That(field.text, Is.EqualTo("Rats"));
        }

        /// <summary>A new group's name isn't an edit of one: Esc only leaves the field.</summary>
        [Test]
        public void CreateName_LeftByEsc_TextStays()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            _stage.OpenCreate();
            var field = _stage.View.Create.Name.Field;
            input.Focus(field);
            field.text = "Scouts";

            Assert.That(_stage.Panel.Controls.TryLeaveField(), Is.True);

            Assert.That(field.isFocused, Is.False);
            Assert.That(field.text, Is.EqualTo("Scouts"));
        }

        [Test]
        public void RenamedWhileTyping_TypedTextStays()
        {
            using var input = new EditModeInput();
            var group = _stage.Panel.CreateGroup(1);
            _stage.OpenSettings(group);
            var field = _stage.View.Settings.Name.Field;

            input.Focus(field);
            field.text = "Sco";
            _stage.Sim.Rename(group, "Rats");
            _stage.Panel.Refresh();
            Assert.That(field.text, Is.EqualTo("Sco"));
            Assert.That(_stage.Tile(group).Name.text, Is.EqualTo("Rats"), "precondition: the new name was drawn");
            field.text = "Scouts";
            field.DeactivateInputField();
            Assert.That(_stage.Panel.GroupOrders.Renames, Is.EqualTo(new[] { (group, "Scouts") }));

            input.Focus(field);
            _stage.Sim.Rename(group, "Cats");
            _stage.Panel.Refresh();
            field.DeactivateInputField();
            Assert.That(_stage.Panel.GroupOrders.Renames, Has.Count.EqualTo(1), "nothing was typed");
            Assert.That(field.text, Is.EqualTo("Cats"));
        }

        [Test]
        public void RenameField_LeftByOpeningAnotherGroup_RenamesTheFirst()
        {
            using var input = new EditModeInput();
            var group = _stage.Panel.CreateGroup(1);
            var other = _stage.Panel.CreateGroup(1);
            _stage.OpenSettings(group);
            var field = _stage.View.Settings.Name.Field;
            input.Focus(field);
            field.text = "Scouts";

            // The press on the tile takes the keyboard, then the click comes.
            EventSystem.current.SetSelectedGameObject(null);
            _stage.Click(_stage.Tile(other));
            _stage.Panel.Refresh();

            Assert.That(_stage.Panel.GroupOrders.Renames, Is.EqualTo(new[] { (group, "Scouts") }));
            Assert.That(field.text, Is.EqualTo("Group 2"));
        }

        [Test]
        public void Send_OnlyInHub_ShowsLocations_ChoiceSendsGroup()
        {
            var group = _stage.Panel.CreateGroup(1);
            var away = _stage.Panel.CreateGroup(1, "arena");
            _stage.OpenSettings(away);
            var view = _stage.View;
            Assert.That(view.Settings.SendButton.interactable, Is.False);
            _stage.Click(_stage.Tile(group));
            _stage.Panel.Refresh();
            Assert.That(view.Settings.SendButton.interactable, Is.True);

            _stage.Click(view.Settings.SendButton);
            _stage.Panel.Refresh();
            Assert.That(view.Locations.gameObject.activeSelf, Is.True);
            Assert.That(view.Settings.gameObject.activeSelf, Is.False);
            Assert.That(_stage.Tile(group).Control.IsChosen, Is.True);
            _stage.Click(view.Locations.BackButton);
            _stage.Panel.Refresh();
            Assert.That(view.Settings.gameObject.activeSelf, Is.True, "back to the settings");
            Assert.That(_stage.Panel.Orders.Sent, Is.Empty);

            _stage.Click(view.Settings.SendButton);
            _stage.Panel.Refresh();
            var button = Locations()[1];
            _stage.Click(button);
            _stage.Click(button);
            _stage.Panel.Refresh();

            var sent = _stage.Panel.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Target, sent.LocationId), Is.EqualTo((SentCommandKind.SendGroup, group, _stage.Panel.Locations.All[1].Id)));
            Assert.That(view.Settings.gameObject.activeSelf, Is.True, "the settings again");
            Assert.That(view.Locations.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void SentElsewhereWhileChoosing_ShowsSettings()
        {
            var group = _stage.Panel.CreateGroup(1);
            OpenLocations(group);
            Assert.That(_stage.View.Locations.gameObject.activeSelf, Is.True, "precondition");

            _stage.Sim.SendGroup(group, "arena");
            _stage.Panel.Refresh();

            Assert.That(_stage.View.Settings.gameObject.activeSelf, Is.True);
            Assert.That(_stage.View.Locations.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void LocationList_InLocationOrder_WithoutHub()
        {
            OpenLocations(_stage.Panel.CreateGroup(1));

            Assert.That(Locations().Select(button => button.Label.text), Is.EqualTo(_stage.Panel.Locations.All.Select(location => location.DisplayName)));
            Assert.That(Locations()[0].Label.text, Is.EqualTo("Old field"));
            Assert.That(Locations().Select(button => button.Label.text), Has.None.EqualTo("Village"));
        }

        [Test]
        public void LocationList_SaysWhichGroup()
        {
            var group = _stage.Panel.CreateGroup(1);
            OpenLocations(group);
            var title = _stage.View.Locations.Title;
            Assert.That(title.text, Is.EqualTo("Send Group 1 to"));

            _stage.Sim.Rename(group, "Scouts");
            _stage.Panel.Refresh();
            Assert.That(title.text, Is.EqualTo("Send Scouts to"));

            title.text = "mark";
            _stage.Sim.RequestDamage(_stage.Panel.Member(_stage.Panel.CreateGroup(1, "arena"), 0), 1);
            _stage.Sim.Tick();
            _stage.Panel.Refresh();
            Assert.That(title.text, Is.EqualTo("mark"), "unchanged, not written");
            Assert.That(title.overflowMode, Is.EqualTo(TMPro.TextOverflowModes.Ellipsis));
            Assert.That(title.richText, Is.False, "a name may look like a tag");
        }

        [Test]
        public void Recall_OnlyInLocation()
        {
            var group = _stage.Panel.CreateGroup(1);
            _stage.OpenSettings(group);
            var button = _stage.View.Settings.RecallButton;
            Assert.That(button.interactable, Is.False);

            _stage.Sim.SendGroup(group, "arena");
            _stage.Panel.Refresh();
            Assert.That(button.interactable, Is.True);
            Assert.That(_stage.View.Settings.Place.text, Is.EqualTo(_stage.Tile(group).Place.text));
            _stage.Click(button);

            AssertSent(SentCommandKind.RecallGroup, group);
        }

        /// <summary>A group out while the hub is closed has nowhere to be recalled to: the button says so.</summary>
        [Test]
        public void Recall_HubClosed_OffWithReason()
        {
            var group = _stage.Panel.CreateGroup(1, "arena");
            _stage.OpenSettings(group);
            var button = _stage.View.Settings.RecallButton;
            _stage.Panel.Hover(button);
            Assert.That((button.interactable, _stage.Panel.Tooltip.gameObject.activeSelf), Is.EqualTo((true, false)), "precondition: open, nothing to say");

            _stage.Sim.CloseLocation("hub");
            _stage.Panel.Refresh();

            Assert.That(button.interactable, Is.False);
            Assert.That((_stage.Panel.Tooltip.Name.text, _stage.Panel.Tooltip.Description.text), Is.EqualTo(("Recall", LocationRefusals.HubClosed)));
        }

        /// <summary>A location that opens while the list is shown is on it at once, with nothing new in the roster.</summary>
        [Test]
        public void LocationOpens_WhileTheListIsShown_Listed()
        {
            _stage.Sim.CloseLocation("field");
            var group = _stage.Panel.CreateGroup(1);
            OpenLocations(group);
            Assert.That(Locations().Select(button => button.Label.text), Has.None.EqualTo("Old field"), "precondition");
            uint version = _stage.Panel.Roster.Snapshot.Version;

            using var query = _stage.Sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<OpenedLocation>());
            query.GetSingletonBuffer<OpenedLocation>().Add(new OpenedLocation { LocationId = new ContentId("field") });
            _stage.Panel.Refresh();

            Assert.That(_stage.Panel.Roster.Snapshot.Version, Is.EqualTo(version), "precondition: the roster didn't change");
            Assert.That(Locations()[0].Label.text, Is.EqualTo("Old field"));
        }

        [Test]
        public void Rejoin_OnlyWhenCanRejoin()
        {
            var config = _stage.Sim.GetSingleton<SimConfig>();
            config.RejoinDelayTicks = 3;
            _stage.Sim.SetSingleton(config);
            var group = _stage.Panel.CreateGroup(2, "arena");
            _stage.OpenSettings(group);
            var button = _stage.View.Settings.RejoinButton;
            _stage.Sim.RequestDamage(_stage.Panel.Member(group, 1), 100000);
            _stage.Sim.Tick();
            _stage.Panel.Refresh();
            Assert.That(button.interactable, Is.False, "too early");

            _stage.Sim.Tick(5);
            _stage.Panel.Refresh();
            Assert.That(button.interactable, Is.True);
            _stage.Click(button);

            AssertSent(SentCommandKind.RejoinGroup, group);
        }

        [Test]
        public void Disband_AsksFirst_SendsOnlyOnYes()
        {
            var group = _stage.Panel.CreateGroup(1, "arena");
            _stage.OpenSettings(group);
            var button = _stage.View.Settings.DisbandButton;
            Assert.That(button.interactable, Is.False);

            _stage.Sim.Recall(group);
            _stage.Panel.Refresh();
            Assert.That(button.interactable, Is.True);
            _stage.Click(button);
            var confirm = _stage.Panel.Parts.Confirm;
            Assert.That(confirm.IsOpen, Is.True);
            Assert.That(confirm.Title.text, Is.EqualTo("Disband"));
            Assert.That(confirm.Question.text, Is.EqualTo($"Disband {_stage.Sim.EntityManager.GetComponentData<GroupName>(group).Value}?"));
            _stage.Click(confirm.NoButton);
            _stage.Panel.Refresh();
            Assert.That(_stage.Panel.Orders.Sent, Is.Empty);
            Assert.That(_stage.View.Settings.gameObject.activeSelf, Is.True);

            _stage.Click(button);
            _stage.Click(confirm.YesButton);
            _stage.Panel.Refresh();

            AssertSent(SentCommandKind.DisbandGroup, group);
            AssertPoolShown();
        }

        [Test]
        public void Disband_YesAfterGroupChanged_SendsNothing()
        {
            var group = _stage.Panel.CreateGroup(2);
            _stage.OpenSettings(group);
            _stage.Click(_stage.View.Settings.DisbandButton);
            _stage.Sim.Disband(group);
            // In the frame it went.
            _stage.Click(_stage.Panel.Parts.Confirm.YesButton);
            _stage.Panel.Refresh();
            Assert.That(_stage.Panel.Orders.Sent, Is.Empty);

            // Another group's settings came under the question.
            var asked = _stage.Panel.CreateGroup(1);
            var other = _stage.Panel.CreateGroup(1);
            _stage.OpenSettings(asked);
            _stage.Click(_stage.View.Settings.DisbandButton);
            _stage.Click(_stage.Tile(other));
            _stage.Click(_stage.Panel.Parts.Confirm.YesButton);
            Assert.That(_stage.Panel.Orders.Sent, Is.Empty);
        }

        [Test]
        public void Disband_GroupLeftHubBeforeYes_SendsNothing()
        {
            var group = _stage.Panel.CreateGroup(2);
            _stage.OpenSettings(group);
            _stage.Click(_stage.View.Settings.DisbandButton);
            _stage.Sim.SendGroup(group, "arena");

            _stage.Click(_stage.Panel.Parts.Confirm.YesButton);

            Assert.That(_stage.Panel.Orders.Sent, Is.Empty);
            Assert.That(_stage.Panel.Parts.Confirm.IsOpen, Is.False);
        }

        [Test]
        public void GroupGoneWhileOpen_ShowsPool()
        {
            var group = _stage.Panel.CreateGroup(2);
            _stage.OpenSettings(group);
            Assert.That(_stage.View.Settings.gameObject.activeSelf, Is.True, "precondition");
            _stage.Sim.Disband(group);
            // Clicked in the frame it went.
            _stage.Click(_stage.View.Settings.Modes.Focus);
            _stage.Click(_stage.View.Settings.SendButton);
            _stage.Panel.Refresh();
            AssertPoolShown();
            Assert.That(_stage.Panel.Orders.Sent, Is.Empty);

            var other = _stage.Panel.CreateGroup(1);
            _stage.Panel.Refresh();
            _stage.Click(_stage.Tile(other));
            _stage.Panel.Refresh();
            _stage.Click(_stage.View.Settings.SendButton);
            _stage.Panel.Refresh();
            _stage.Sim.Disband(other);
            _stage.Click(Locations()[0]);
            _stage.Panel.Refresh();
            AssertPoolShown();
            Assert.That(_stage.Panel.Orders.Sent, Is.Empty);
        }

        [TestCase(null)]
        [TestCase("arena")]
        public void SecondDragBeforeSnapshot_SentAfterIt_NewestOrderWins(string? location)
        {
            var group = _stage.Panel.CreateGroup(3, location);
            var members = Members(group);
            var sent = new[] { members[2], members[0], members[1] };
            _stage.OpenSettings(group);

            DragMember(members[2], 0);
            DragMember(members[0], 3);
            DragMember(members[1], 0);
            var newest = new[] { members[1], members[2], members[0] };
            AssertOrder(newest);
            AssertReorders(group, sent);

            _stage.Sim.Reorder(group, sent);
            _stage.Panel.Refresh();
            AssertOrder(newest);
            AssertReorders(group, sent, newest);

            _stage.Panel.Refresh();
            _stage.Sim.Reorder(group, newest);
            _stage.Panel.Refresh();
            AssertOrder(newest);
            AssertReorders(group, sent, newest);

            // Settled: another is sent at once.
            DragMember(members[0], 0);
            AssertReorders(group, sent, newest, new[] { members[0], members[1], members[2] });
        }

        /// <summary>The order of a group isn't lost while another group's settings are shown.</summary>
        [Test]
        public void SecondDragBeforeSnapshot_SentAfterIt_AnotherGroupOpen()
        {
            var group = _stage.Panel.CreateGroup(3);
            var other = _stage.Panel.CreateGroup(2);
            var members = Members(group);
            var sent = new[] { members[2], members[0], members[1] };
            _stage.OpenSettings(group);
            DragMember(members[2], 0);
            DragMember(members[0], 3);
            _stage.Click(_stage.Tile(other));
            _stage.Panel.Refresh();
            AssertOrder(Members(other));

            _stage.Sim.Reorder(group, sent);
            _stage.Panel.Refresh();

            AssertReorders(group, sent, new[] { members[2], members[1], members[0] });
            AssertOrder(Members(other));
        }

        [Test]
        public void PendingReorder_MembersChanged_Dropped()
        {
            var group = _stage.Panel.CreateGroup(3);
            var members = Members(group);
            var sent = new[] { members[2], members[0], members[1] };
            _stage.OpenSettings(group);
            DragMember(members[2], 0);
            DragMember(members[0], 3);
            _stage.Drag(MemberRow(members[2]), _stage.View.PoolTile);

            // The simulation handles moves first, so it refuses the reorder.
            _stage.Sim.MoveMember(members[2], Entity.Null);
            _stage.Panel.Refresh();
            _stage.Panel.Refresh();

            AssertReorders(group, sent);
            AssertOrder(members[0], members[1]);
            DragMember(members[1], 0);
            AssertReorders(group, sent, new[] { members[1], members[0] });
        }

        [Test]
        public void PendingReorder_NoSnapshotChange_ReleasedAfterTick()
        {
            var group = _stage.Panel.CreateGroup(3);
            var members = Members(group);
            var refused = new[] { members[2], members[0], members[1] };
            _stage.OpenSettings(group);
            DragMember(members[2], 0);
            _stage.Panel.Refresh();
            AssertOrder(refused);

            _stage.Sim.Tick();
            _stage.Panel.Refresh();
            AssertOrder(members);
            AssertReorders(group, refused);

            // A newer one waiting behind a refused one still goes out.
            DragMember(members[2], 0);
            DragMember(members[1], 0);
            var newest = new[] { members[1], members[2], members[0] };
            _stage.Sim.Tick();
            _stage.Panel.Refresh();
            AssertOrder(newest);
            AssertReorders(group, refused, refused, newest);
            _stage.Sim.Tick();
            _stage.Panel.Refresh();
            AssertOrder(members);
            AssertReorders(group, refused, refused, newest);
        }

        /// <summary>The order is refused, and the one dragged back meanwhile is what the roster shows already: it still waits for its tick.</summary>
        [Test]
        public void PendingReorder_DraggedBack_HeldUntilATick()
        {
            var group = _stage.Panel.CreateGroup(3);
            var members = Members(group);
            var refused = new[] { members[2], members[0], members[1] };
            _stage.OpenSettings(group);
            DragMember(members[2], 0);
            DragMember(members[2], 3);

            _stage.Sim.Tick();
            _stage.Panel.Refresh();
            AssertReorders(group, refused, members);
            _stage.Panel.Refresh();
            DragMember(members[1], 0);
            AssertReorders(group, refused, members);

            _stage.Sim.Tick();
            _stage.Panel.Refresh();
            AssertReorders(group, refused, members, new[] { members[1], members[0], members[2] });
        }

        [Test]
        public void WaitingReorder_WindowClosed_StillSent()
        {
            using var bar = new BottomBarStage();
            var panel = _stage.Panel;
            var loop = _stage.CreateLoop(bar);
            var group = panel.CreateGroup(3);
            var members = Members(group);
            var sent = new[] { members[2], members[0], members[1] };
            _stage.OpenSettings(group);
            DragMember(members[2], 0);
            DragMember(members[0], 3);
            panel.Windows.TryCloseFocused();

            _stage.Sim.Reorder(group, sent);
            panel.Clock.Observe(1000f);
            panel.ReadRosterOnNewTick();
            loop.LateTick();

            AssertReorders(group, sent, new[] { members[2], members[1], members[0] });
        }

        [Test]
        public void WindowReopenedBeforeATick_NoSecondReorder()
        {
            var group = _stage.Panel.CreateGroup(3);
            var members = Members(group);
            var sent = new[] { members[2], members[0], members[1] };
            _stage.OpenSettings(group);
            DragMember(members[2], 0);
            _stage.Panel.Windows.TryCloseFocused();
            _stage.OpenSettings(group);

            AssertOrder(sent);
            DragMember(members[0], 3);

            AssertReorders(group, sent);
            AssertOrder(members[2], members[1], members[0]);
        }

        /// <summary>The pooled view opens on the pool, though it was closed on a group's settings.</summary>
        [Test]
        public void Reopen_ForAnotherCharacter_ShowsOnlyItsData()
        {
            var group = _stage.Panel.CreateGroup(1);
            _stage.OpenSettings(group);
            var view = _stage.View;
            _stage.Panel.Windows.TryCloseFocused();
            _stage.Sim.EntityManager.DestroyEntity(_first);

            _stage.Open();

            Assert.That(_stage.View, Is.SameAs(view), "the pooled view");
            AssertPoolShown();
            Assert.That(_stage.Tiles.Select(tile => tile.Control.IsChosen), Has.All.False);
            Assert.That(_stage.Shown(view.Pool).Select(row => row.Drawn.Character), Is.EqualTo(new[] { _second, _third }));
        }

        /// <summary>Only the newest opening's controller hears Send and the location: one order.</summary>
        [Test]
        public void Reopen_ButtonClickSendsOnce()
        {
            var group = _stage.Panel.CreateGroup(1);
            _stage.OpenSettings(group);
            _stage.Panel.Windows.TryCloseFocused();

            OpenLocations(group);
            _stage.Click(Locations()[1]);
            _stage.Panel.Refresh();

            var sent = _stage.Panel.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Target), Is.EqualTo((SentCommandKind.SendGroup, group)));
        }

        [Test]
        public void Reopen_GroupsWindow_RenameOnce_OneRenameSent()
        {
            using var input = new EditModeInput();
            var group = _stage.Panel.CreateGroup(1);
            _stage.OpenSettings(group);
            _stage.Panel.Windows.TryCloseFocused();
            _stage.OpenSettings(group);
            var field = _stage.View.Settings.Name.Field;

            input.Focus(field);
            field.text = "Scouts";
            field.DeactivateInputField();

            Assert.That(_stage.Panel.GroupOrders.Renames, Is.EqualTo(new[] { (group, "Scouts") }));
        }

        private void OpenLocations(Entity group)
        {
            _stage.OpenSettings(group);
            _stage.Click(_stage.View.Settings.SendButton);
            _stage.Panel.Refresh();
        }

        /// <summary>The buttons the location list shows.</summary>
        private TextButton[] Locations()
        {
            return _stage.View.Locations.Rows.Where(row => row.gameObject.activeSelf).Select(row => row.Control).ToArray();
        }

        private Entity[] Members(Entity group)
        {
            var entries = _stage.Sim.EntityManager.GetBuffer<GroupMemberEntry>(group, true);
            return Enumerable.Range(0, entries.Length).Select(i => _stage.Panel.Member(group, i)).ToArray();
        }

        private CharacterRowView MemberRow(Entity character)
        {
            return _stage.Row(_stage.View.Settings.Members, character);
        }

        /// <summary>Drags a member within the settings' list, and the frame after it.</summary>
        private void DragMember(Entity character, int place)
        {
            _stage.BeginDrag(MemberRow(character));
            DropAtPlace(_stage.View.Settings.Members, character, place);
        }

        private WindowView OpenIn(UiStage ui, WindowStack windows)
        {
            windows.Open(WindowId.Groups);
            return ui.Canvas.GetComponentInChildren<GroupsWindowView>().GetComponent<WindowView>();
        }

        private void AssertOrder(params Entity[] members)
        {
            Assert.That(_stage.Shown(_stage.View.Settings.Members).Select(row => row.Drawn.Character), Is.EqualTo(members));
        }

        private void AssertReorders(Entity group, params Entity[][] orders)
        {
            Assert.That(_stage.Panel.GroupOrders.Reorders.Select(sent => sent.Group), Has.All.EqualTo(group));
            Assert.That(_stage.Panel.GroupOrders.Reorders.Select(sent => sent.Members), Is.EqualTo(orders));
        }

        private void AssertSent(SentCommandKind kind, Entity group)
        {
            var sent = _stage.Panel.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Target), Is.EqualTo((kind, group)));
        }

        private void AssertPoolShown()
        {
            Assert.That(_stage.View.Pool.gameObject.activeSelf, Is.True);
            Assert.That(_stage.View.Settings.gameObject.activeSelf, Is.False);
            Assert.That(_stage.View.Locations.gameObject.activeSelf, Is.False);
        }

        private void Choose(Entity character)
        {
            _stage.Click(_stage.Row(_stage.View.Create.Candidates, character));
            _stage.Panel.Refresh();
        }

        private void AssertChosen(params Entity[] characters)
        {
            var create = _stage.View.Create;
            Assert.That(_stage.Shown(create.Members).Select(row => row.Drawn.Character), Is.EqualTo(characters));
            Assert.That(_stage.Shown(create.Candidates).Where(row => row.Control.IsChosen).Select(row => row.Drawn.Character), Is.EquivalentTo(characters), "marked in the pool's list");
        }

        private void AssertMoved(params (Entity Character, Entity ToGroup)[] moves)
        {
            Assert.That(_stage.Panel.GroupOrders.Moves, Is.EqualTo(moves));
        }

        /// <summary>Lets a dragged member go at a place of the list.</summary>
        private void DropAtPlace(Entity character, int place)
        {
            DropAtPlace(_stage.View.Create.Members, character, place);
        }

        private void DropAtPlace(CharacterListView list, Entity character, int place)
        {
            Canvas.ForceUpdateCanvases();
            var content = list.Scroll.content;
            float pitch = list.Grid.cellSize.y + list.Grid.spacing.y;
            Vector2 point = content.TransformPoint(new Vector2(content.rect.xMin + 10f, content.rect.yMax - place * pitch));
            _stage.DropOn(_stage.Row(list, character), list, point);
            _stage.Panel.Refresh();
        }
    }
}
