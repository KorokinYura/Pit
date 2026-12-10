using System.Linq;
using NUnit.Framework;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Groups;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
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
            using var windows = ui.CreateStack(new GroupsWindowFactory(panel.Sim.World, panel.Roster, panel.Focus, panel.Orders, panel.GroupOrders, ui.Config, panel.Tooltip));
            windows.Open(other);

            var window = windows.Open(WindowId.Groups);

            Assert.That(window.Kind, Is.EqualTo(WindowKind.Global));
            Assert.That(window.Character, Is.EqualTo(Entity.Null));
            Assert.That(windows.IsOpen(other), Is.False);
            Assert.That(ui.Canvas.GetComponentInChildren<WindowView>().Title.color, Is.EqualTo(ui.Config.TitleColor));
            Assert.That(windows.IsOpen(WindowId.Groups), Is.True);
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
        public void GroupsKey_OpensAndBringsToFront()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            _stage.Panel.Refresh();

            input.Press(Key.G);
            _stage.Panel.Refresh();
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Groups), Is.True);
            var window = _stage.View.transform;
            input.Release();
            _stage.Panel.Refresh();
            window.SetAsFirstSibling();

            input.Press(Key.G);
            _stage.Panel.Refresh();

            Assert.That(window.GetSiblingIndex(), Is.EqualTo(window.parent.childCount - 1));
            Assert.That(_stage.View.transform, Is.SameAs(window), "the same window");
        }

        [Test]
        public void DropPoolCharacterOnGroupTile_SendsMove()
        {
            var group = _stage.Panel.CreateGroup(2);
            _stage.Open();

            Assert.That(_stage.BeginDrag(_stage.PoolRow(_second)), Is.False, "a drag is no click");
            Assert.That(_stage.View.DragLabel.gameObject.activeSelf, Is.True);
            Assert.That(_stage.View.DragName.text, Is.EqualTo("second"));
            _stage.DropOn(_stage.PoolRow(_second), _stage.Tiles[0]);

            AssertMoved((_second, group));
            Assert.That(_stage.View.DragLabel.gameObject.activeSelf, Is.False);
            Assert.That(_stage.Panel.Orders.Sent, Is.Empty, "and nothing else");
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
            Assert.That(_stage.View.DragLabel.gameObject.activeSelf, Is.True, "precondition: dragged");

            _stage.Sim.EntityManager.DestroyEntity(_first);
            _stage.Panel.Refresh();

            Assert.That(_stage.View.DragLabel.gameObject.activeSelf, Is.False);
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
            var loop = new UiLoop(new UiScale(panel.Ui.Config, panel.Ui.Scaler), panel.Controls, panel.Windows, panel.Controller, bar.Controller);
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
            var list = _stage.View.Create.Members;
            Canvas.ForceUpdateCanvases();
            var content = list.Scroll.content;
            float pitch = list.Grid.cellSize.y + list.Grid.spacing.y;
            Vector2 point = content.TransformPoint(new Vector2(content.rect.xMin + 10f, content.rect.yMax - place * pitch));
            _stage.DropOn(_stage.Row(list, character), list, point);
            _stage.Panel.Refresh();
        }
    }
}
