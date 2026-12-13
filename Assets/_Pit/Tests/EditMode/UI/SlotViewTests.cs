using System.Collections.Generic;
using NUnit.Framework;
using Pit.UI.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI
{
    /// <summary>What a slot tells its owner of the pointer's clicks.</summary>
    public sealed class SlotViewTests
    {
        private const string SlotPath = "Assets/_Pit/Presentation/UI/ItemSlot.prefab";

        private SlotView _slot = null!;

        [SetUp]
        public void SetUp()
        {
            _slot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(SlotPath)).GetComponent<SlotView>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_slot.gameObject);
        }

        /// <summary>
        /// Decision 18: a right click with Shift held is its own gesture where one is set, never also a right click; where
        /// none is (the inventory, the stash) it stays an ordinary right click.
        /// </summary>
        [Test]
        public void ShiftRightClick_OwnGesture_NotAlsoAClick_PlainRightClickWithoutIt()
        {
            var clicks = new List<PointerEventData.InputButton>();
            int shiftRight = 0;
            int shiftLeft = 0;
            bool isShiftHeld = true;
            _slot.Clicked = clicks.Add;
            _slot.IsShiftHeld = () => isShiftHeld;

            Click(PointerEventData.InputButton.Right);
            Assert.That(clicks, Is.EqualTo(new[] { PointerEventData.InputButton.Right }), "no Shift+right gesture: an ordinary right click");

            clicks.Clear();
            _slot.ShiftRightClicked = () => shiftRight++;
            Click(PointerEventData.InputButton.Right);
            Assert.That((shiftRight, clicks.Count), Is.EqualTo((1, 0)), "its own gesture, not also a click");

            Click(PointerEventData.InputButton.Left);
            Assert.That(clicks, Is.EqualTo(new[] { PointerEventData.InputButton.Left }), "no Shift+left gesture: a left click with Shift held is a click");
            _slot.ShiftClicked = () => shiftLeft++;
            Click(PointerEventData.InputButton.Left);
            Assert.That((shiftLeft, shiftRight, clicks.Count), Is.EqualTo((1, 1, 1)), "the left button's gesture apart");

            isShiftHeld = false;
            Click(PointerEventData.InputButton.Right);
            Assert.That(clicks, Is.EqualTo(new[] { PointerEventData.InputButton.Left, PointerEventData.InputButton.Right }), "without Shift a plain right click");
            Assert.That(shiftRight, Is.EqualTo(1));
        }

        private void Click(PointerEventData.InputButton button)
        {
            ExecuteEvents.Execute(_slot.gameObject, new PointerEventData(null) { button = button }, ExecuteEvents.pointerClickHandler);
        }
    }
}
