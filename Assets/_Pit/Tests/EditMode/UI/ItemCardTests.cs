using NUnit.Framework;
using Pit.Tests.Support;
using Pit.UI.Common;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI
{
    public sealed class ItemCardTests
    {
        private readonly Entity _instance = new Entity { Index = 5, Version = 1 };
        private ItemStage _stage = null!;
        private TestCardSlot _slot = null!;

        private ItemCard Card => _stage.Parts.Card;

        [SetUp]
        public void SetUp()
        {
            _stage = new ItemStage();
            _slot = new TestCardSlot(_stage.CreateSlot(100f, 100f)) { Item = new ShownItem(_stage.Sword, _instance, 2, place: ItemPlace.Inventory) };
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void Card_ShowsItemText_OnScreen_OneAtATime()
        {
            Card.Open(_slot);
            Assert.That(Card.IsOpen && Card.gameObject.activeSelf, Is.True);
            Assert.That(Card.transform.parent.childCount - 1, Is.EqualTo(Card.transform.GetSiblingIndex()), "over the windows");
            Assert.That(Card.Box.Name.text, Is.EqualTo("Fine sword +2"));
            Assert.That(Card.Box.Description.text, Does.Contain("Attack +8").And.Not.Contain("Click"));
            Assert.That(Bounds(Card).xMin, Is.GreaterThanOrEqualTo(Bounds(_slot.Rect).xMax), "right of its slot");
            Assert.That(Card.Lock.gameObject.activeSelf, Is.True);
            Assert.That(Card.Lock.Control.image.sprite.name, Is.EqualTo("lock_open"));
            Assert.That(Card.Lock.Control.image.raycastTarget, Is.True);
            Assert.That(Bounds(Card.Lock).xMin, Is.GreaterThanOrEqualTo(Bounds(Card.Box.Name).xMax - Card.LockRoom), "beside the name");
            AssertOnScreen();

            // At the screen's bottom right corner.
            var other = new TestCardSlot(_stage.CreateSlot(960f, 560f)) { Item = new ShownItem(_stage.Ring), CanLock = false };
            Card.Open(other);
            Assert.That(Card.Box.Name.text, Is.EqualTo("Plain ring"));
            Assert.That(Card.Lock.gameObject.activeSelf, Is.False);
            Assert.That(Bounds(Card).xMax, Is.LessThanOrEqualTo(Bounds(other.Rect).xMin), "left of its slot");
            AssertOnScreen();

            Card.Open(new TestCardSlot(_slot.Rect));
            Assert.That(Card.IsOpen, Is.False, "nothing to show");
        }

        /// <summary>While the card shows, its slot's own tooltip doesn't; another's does.</summary>
        [Test]
        public void Card_KeepsItsSlotsTooltipAway()
        {
            var tooltips = _stage.Parts.ItemTooltip;
            tooltips.Show(_slot.Rect, _slot.Rect, _slot.Item);
            Card.Open(_slot);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.False);
            tooltips.Show(_slot.Rect, _slot.Rect, _slot.Item);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.False);
            var other = _stage.CreateSlot(300f, 300f);
            tooltips.Show(other, other, _slot.Item);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.True);

            tooltips.Show(_slot.Rect, _slot.Rect, _slot.Item);
            Card.TryClose();
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.True, "back under the resting pointer");
            Assert.That(_stage.Parts.Tooltip.Hovered, Is.SameAs(_slot.Rect));

            Card.Open(_slot);
            _stage.Parts.Tooltip.Hide();
            Card.TryClose();
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.False, "the pointer left");

            tooltips.Show(_slot.Rect, _slot.Rect, _slot.Item);
            Card.Open(_slot);
            _slot.Rect.gameObject.SetActive(false);
            Card.Sync();
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.False, "its slot is gone");
        }

        [Test]
        public void Card_PadlockTakesItsRoomOnce()
        {
            Card.Open(_slot);
            float locked = Card.Box.NameWidth.preferredWidth;
            _slot.CanLock = false;
            Card.Open(_slot);

            Assert.That(locked - Card.Box.NameWidth.preferredWidth, Is.EqualTo(Card.LockRoom).Within(1f));
        }

        [TestCase(800f, 600f, 1f)]
        [TestCase(1000f, 600f, 2f)]
        public void Card_ClosesWhenTheScreenChanges(float width, float height, float scale)
        {
            Card.Open(_slot);
            Card.Sync();
            Assert.That(Card.IsOpen, Is.True, "precondition");

            var canvas = (RectTransform)_stage.Ui.Canvas.transform;
            canvas.sizeDelta = new Vector2(width, height);
            canvas.localScale = Vector3.one * scale;
            Card.Sync();

            Assert.That(Card.IsOpen, Is.False);
        }

        [Test]
        public void Card_ClosesOnOutsideClickEscWindowClose_OutsideClickStillWorks()
        {
            Card.Open(_slot);
            Card.OnPressed(Card.Lock.gameObject);
            Card.OnPressed(Card.Box.Name.gameObject);
            Assert.That(Card.IsOpen, Is.True, "a press on the card");

            Card.OnPressed(_slot.Rect.gameObject);
            Assert.That(Card.IsOpen, Is.True, "a press on its slot: the click toggles it");
            Card.Toggle(_slot);
            Assert.That(Card.IsOpen, Is.False);
            Assert.That(Card.gameObject.activeSelf, Is.False);
            Card.Toggle(_slot);
            Assert.That(Card.IsOpen, Is.True);
            Card.OnPressed(Card.transform.parent.gameObject);
            Assert.That(Card.IsOpen, Is.False, "a press elsewhere");
            Card.Open(_slot);
            Card.OnPressed(null);
            Assert.That(Card.IsOpen, Is.False, "a press on the world");

            Card.Open(_slot);
            Assert.That(Card.TryClose(), Is.True, "Esc");
            Assert.That(Card.TryClose(), Is.False);

            Card.Open(_slot);
            _slot.Rect.gameObject.SetActive(false);
            Card.Sync();
            Assert.That(Card.IsOpen, Is.False, "its window hides it");
            _slot.Rect.gameObject.SetActive(true);
            Card.Open(_slot);
            Object.DestroyImmediate(_slot.Rect.gameObject);
            Card.Sync();
            Assert.That(Card.IsOpen, Is.False, "its window closed");
            Assert.That(_slot.Toggles, Is.Zero);
        }

        [Test]
        public void Card_SlotChangedWhileOpen_ClosesSendsNothing()
        {
            Card.Open(_slot);
            ClickLock();
            Assert.That(_slot.Toggles, Is.EqualTo(1));
            _slot.Item = new ShownItem(_stage.Sword, _instance, 3, isLocked: true);
            Card.Sync();
            Assert.That(Card.IsOpen, Is.True, "the same item");
            Assert.That(Card.Box.Name.text, Is.EqualTo("Fine sword +3"));
            Assert.That(Card.Lock.Control.image.sprite.name, Is.EqualTo("lock_closed"));

            // Clicked in the frame it changed.
            _slot.Item = new ShownItem(_stage.Sword);
            ClickLock();
            Assert.That(_slot.Toggles, Is.EqualTo(1));
            Assert.That(Card.IsOpen, Is.False);

            Card.Open(_slot);
            _slot.Item = default;
            Card.Sync();
            Assert.That(Card.IsOpen, Is.False, "emptied");
        }

        private void ClickLock()
        {
            ExecuteEvents.Execute(Card.Lock.Control.gameObject, new PointerEventData(null), ExecuteEvents.pointerClickHandler);
        }

        private void AssertOnScreen()
        {
            var screen = Bounds(_stage.Ui.Canvas);
            var card = Bounds(Card);
            Assert.That(card.xMin >= screen.xMin && card.xMax <= screen.xMax && card.yMin >= screen.yMin && card.yMax <= screen.yMax, Is.True, $"{card} in {screen}");
        }

        private Rect Bounds(Component part)
        {
            var corners = new Vector3[4];
            ((RectTransform)part.transform).GetWorldCorners(corners);
            return new Rect(corners[0], corners[2] - corners[0]);
        }
    }
}
