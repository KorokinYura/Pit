using System.Linq;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI
{
    public sealed class UiDragTests
    {
        private readonly DragPayload _payload = new DragPayload(new Entity { Index = 1, Version = 1 }, new ContentId("battle_cry"));
        private UiStage _stage = null!;
        private UiParts _parts = null!;
        private TestDragSource _source = null!;
        private TestDropTarget _target = null!;
        private TestDropTarget _refusing = null!;
        private GameObject _origin = null!;

        private UiDrag Drag => _parts.Drag;

        [SetUp]
        public void SetUp()
        {
            _stage = new UiStage();
            _parts = new UiParts(_stage, new ContentAssetIndex(new ShippedContent().LoadCatalog()), new Controls());
            _source = new TestDragSource();
            _target = new TestDropTarget(DragKind.Skill);
            _refusing = new TestDropTarget(DragKind.Item);
            Drag.Add(_target);
            Drag.Add(_refusing);
            _origin = new GameObject("Origin", typeof(RectTransform));
            _origin.transform.SetParent(_stage.Canvas.transform, false);
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void Release_OverTarget_DropsPayload_SourceEndedTaken()
        {
            Begin();

            Drag.DropOn(_target);
            Drag.Release(new GameObject("Target") { transform = { parent = _stage.Canvas.transform } });

            Assert.That(_target.Taken.Select(payload => payload.SkillId), Is.EqualTo(new[] { _payload.SkillId }));
            Assert.That(_source.Ends, Is.EqualTo(new[] { DragEnd.Taken }));
            Assert.That(Drag.IsOn, Is.False);
            Assert.That(Drag.Payload.Kind, Is.EqualTo(default(DragPayload).Kind));
            Assert.That(_parts.IsDragIconShown, Is.False);
        }

        [Test]
        public void Release_OverNothing_SourceEndedElsewhere()
        {
            Begin();
            Drag.Release(null);
            Assert.That(_source.Ends, Is.EqualTo(new[] { DragEnd.Elsewhere }));

            _source.Area = _origin;
            Begin();
            Drag.Release(_stage.Canvas.gameObject);
            Assert.That(_source.Ends, Is.EqualTo(new[] { DragEnd.Elsewhere, DragEnd.Elsewhere }), "over something that isn't the source's");
            Assert.That(_target.Drops, Is.Zero);
        }

        [Test]
        public void Release_OverOwnSource_EndedOverSource()
        {
            _source.Area = _origin;
            Begin();

            Drag.Release(_origin);

            Assert.That(_source.Ends, Is.EqualTo(new[] { DragEnd.OverSource }));
        }

        [Test]
        public void Esc_DuringDrag_CancelsDrag_WindowStays()
        {
            using var input = new EditModeInput();
            using var bar = new BottomBarStage();
            using var groups = new GroupsWindowStage();
            var loop = groups.CreateLoop(bar);
            groups.Panel.Controls.Start();
            var recruit = groups.HirePool("recruit");
            var group = groups.Panel.CreateGroup(1);
            groups.Open();
            var row = groups.PoolRow(recruit);
            groups.BeginDrag(row);

            input.Press(Key.Escape);
            loop.LateTick();

            Assert.That(groups.Panel.Parts.Drag.IsOn, Is.False);
            Assert.That(groups.Panel.Windows.IsOpen(WindowId.Groups), Is.True);
            groups.DropOn(row, groups.Tile(group));
            Assert.That(groups.Panel.GroupOrders.Moves, Is.Empty, "the release after it does nothing");
            input.Release();
            input.Press(Key.Escape);
            loop.LateTick();
            Assert.That(groups.Panel.Windows.IsOpen(WindowId.Groups), Is.False, "without a drag it closes the window");
        }

        [Test]
        public void Esc_DuringBarDrag_SlotKept_IconHidden()
        {
            using var bar = new BottomBarStage();
            bar.SetSlot(bar.Hero, 2, skillKey: "battle_cry");
            bar.Refresh();
            bar.Unlock();
            bar.BeginDrag(bar.View.Slots[2]);

            Assert.That(bar.Parts.Drag.TryCancel(), Is.True, "what Esc calls first");
            Assert.That(bar.Parts.IsDragIconShown, Is.False);
            bar.EndDrag(bar.View.Slots[2], null);

            Assert.That(bar.Bar.Sent, Is.Empty);
            Assert.That(bar.Parts.Drag.TryCancel(), Is.False);
        }

        /// <summary>The lock closes or the selection changes; an object dragged from that is hidden or gone counts too.</summary>
        [Test]
        public void SourceInvalid_CancelsDrag()
        {
            Begin();
            _source.IsStillValid = false;
            Drag.Sync();
            Assert.That(_source.Ends, Is.EqualTo(new[] { DragEnd.Cancelled }));
            Assert.That(_target.IsLit, Is.False);

            _source.IsStillValid = true;
            Begin();
            _origin.SetActive(false);
            Drag.Sync();
            Assert.That(_source.Ends, Has.Count.EqualTo(2));

            _origin.SetActive(true);
            Begin();
            Object.DestroyImmediate(_origin);
            Drag.DropOn(_target);
            Assert.That(_source.Ends, Is.EqualTo(Enumerable.Repeat(DragEnd.Cancelled, 3)));
            Assert.That(_target.Drops, Is.Zero, "before the frame's end too");
        }

        [Test]
        public void SourceWindowClosedDuringDrag_DragEnds_SendsNothing()
        {
            using var groups = new GroupsWindowStage();
            var recruit = groups.HirePool("recruit");
            var group = groups.Panel.CreateGroup(1);
            groups.Open();
            groups.BeginDrag(groups.PoolRow(recruit));

            groups.Panel.Windows.TryCloseFocused();
            groups.Panel.Refresh();

            var drag = groups.Panel.Parts.Drag;
            Assert.That(drag.IsOn, Is.False);
            Assert.That(groups.Panel.Parts.IsDragIconShown, Is.False);
            drag.Release(null);
            Assert.That(groups.Panel.GroupOrders.Moves, Is.Empty);
            groups.Open();
            groups.Drag(groups.PoolRow(recruit), groups.Tile(group));
            Assert.That(groups.Panel.GroupOrders.Moves, Has.Count.EqualTo(1), "the window opened again drags");
        }

        [Test]
        public void OneDragAtATime_IconNotRaycastTarget_TooltipsHidden()
        {
            var tooltip = _parts.Tooltip;
            var hovered = (RectTransform)_origin.transform;
            tooltip.Show(hovered, hovered, "Name", "Description");
            Assert.That(tooltip.gameObject.activeSelf, Is.True, "precondition");

            Begin();
            Assert.That(tooltip.gameObject.activeSelf, Is.False);
            tooltip.Show(hovered, hovered, "Name", "Description");
            Assert.That(tooltip.gameObject.activeSelf, Is.False);
            Assert.That(_parts.DragIcon.GetComponentsInChildren<Graphic>(true), Has.All.Matches<Graphic>(graphic => !graphic.raycastTarget));
            new GameObject("Window", typeof(RectTransform)).transform.SetParent(_stage.Canvas.transform, false);
            Drag.MoveTo(new Vector2(30f, 40f));
            var icon = _parts.DragIcon.transform;
            Assert.That(icon.GetSiblingIndex(), Is.EqualTo(icon.parent.childCount - 1), "over what came since");
            Assert.That((Vector2)icon.position, Is.EqualTo(new Vector2(30f, 40f)));

            var other = new TestDragSource();
            Drag.Start(other, _origin, _payload, "name");
            Assert.That(_source.Ends, Is.EqualTo(new[] { DragEnd.Cancelled }));
            Assert.That(_parts.DragIcon.Name.text, Is.EqualTo("name"));
            Assert.That(_parts.DragIcon.Label.activeSelf, Is.True);
            Drag.Release(null);
            Assert.That(other.Ends, Is.EqualTo(new[] { DragEnd.Elsewhere }));
            tooltip.Show(hovered, hovered, "Name", "Description");
            Assert.That(tooltip.gameObject.activeSelf, Is.True, "and back after the drag");
        }

        [Test]
        public void Tooltip_BackUnderTheRestingPointer_AfterTheDrag()
        {
            var tooltip = _parts.Tooltip;
            var hovered = (RectTransform)_origin.transform;
            Begin();
            tooltip.Show(hovered, hovered, "Name", "Description");
            Drag.Release(null);
            Assert.That(tooltip.gameObject.activeSelf, Is.True, "over what the drag ended on");
            Assert.That(tooltip.Name.text, Is.EqualTo("Name"));

            Begin();
            tooltip.Hide();
            Drag.Release(null);
            Assert.That(tooltip.gameObject.activeSelf, Is.False, "the pointer left it");
        }

        [Test]
        public void OnlyAcceptingTargetsLit()
        {
            Begin();
            Assert.That(_target.IsLit, Is.True);
            Assert.That(_refusing.IsLit, Is.False);

            var late = new TestDropTarget(DragKind.Skill);
            Drag.Add(late);
            Drag.Sync();
            Assert.That(late.IsLit, Is.True, "a target that came during the drag");

            Drag.Release(null);
            Assert.That(_target.IsLit, Is.False);
            Assert.That(late.IsLit, Is.False);
        }

        [Test]
        public void DropOnRefusingTarget_SendsNothing()
        {
            Begin();

            Drag.DropOn(_refusing);
            Drag.Release(_origin);

            Assert.That(_refusing.Drops, Is.EqualTo(1), "it hears of the drop");
            Assert.That(_refusing.Taken, Is.Empty);
            Assert.That(_source.Ends, Is.EqualTo(new[] { DragEnd.Elsewhere }));
            Drag.DropOn(_target);
            Assert.That(_target.Drops, Is.Zero, "the drag is over");
        }

        private void Begin()
        {
            Drag.Start(_source, _origin, _payload, (Sprite?)null);
        }
    }
}
