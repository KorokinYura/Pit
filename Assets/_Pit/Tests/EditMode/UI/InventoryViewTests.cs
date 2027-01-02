using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Inventory;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    /// <summary>The shipped inventory window.</summary>
    public sealed class InventoryViewTests
    {
        private const int Columns = 5;
        private const int VisibleRows = 5;
        private const string LongName = "A hero with a name far too long for any title it is in";

        private readonly Vector2 _smallestCanvas = new Vector2(960f, 540f);
        private InventoryStage _stage = null!;
        private float _now;

        private SimTestWorld Sim => _stage.Sim;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage();
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void TwelveEquipmentSlots_EmptyShowsKindSilhouette_TooltipNamesKind()
        {
            var silhouettes = new[] { "main_hand", "off_hand", "helmet", "armor", "gloves", "boots", "ring", "ring", "earring", "earring", "necklace", "cloak" };
            var names = new[] { "Main hand", "Off hand", "Helmet", "Armor", "Gloves", "Boots", "Ring", "Ring", "Earring", "Earring", "Necklace", "Cloak" };
            var view = _stage.Open();
            var tooltip = _stage.Parts.Tooltip;

            Assert.That(view.Equipment.Select(slot => slot.Slot.Icon.sprite.name), Is.EqualTo(silhouettes.Select(name => $"slot_equip_{name}")));
            for (int i = 0; i < names.Length; i++)
            {
                _stage.Hover(view.Equipment[i]);
                Assert.That(tooltip.gameObject.activeSelf, Is.True, names[i]);
                Assert.That(tooltip.Name.text, Is.EqualTo(names[i]));
                Assert.That(tooltip.Description.gameObject.activeSelf, Is.False, names[i]);
            }

            // What it holds shows instead, under the pointer too.
            _stage.Hover(view.Equipment[2]);
            Sim.Put(_stage.Worn, 2, "iron_helmet", 1, instance: _stage.CreateInstance(3));
            _stage.Refresh();
            Assert.That(view.Equipment[2].Slot.Icon.sprite, Is.SameAs(_stage.Panel.Assets.ItemIcon(new ContentId("iron_helmet"))));
            Assert.That(view.Equipment[2].Slot.Level.text, Is.EqualTo("+3"));
            Assert.That(default(DrawnText).Of(tooltip.Name), Is.EqualTo("+3 Iron helmet"));
            Assert.That(default(DrawnText).Of(tooltip.Description), Does.Contain("Physical defense ").And.Not.Contain("Right click"), "its stats only");
            Sim.CreateItemContainers().Set(_stage.Worn, 2, default);
            _stage.Refresh();
            Assert.That(tooltip.Name.text, Is.EqualTo("Helmet"));
            Assert.That(view.Equipment[2].Slot.Level.enabled, Is.False);
        }

        /// <summary>
        /// While the main hand holds a two-handed weapon, the empty off hand draws it darker: no item of the slot, so it
        /// doesn't drag and a right click does nothing; its hover shows the weapon's tooltip.
        /// </summary>
        [Test]
        public void TwoHandedHeld_OffHandShowsItDarker_NoDragNoRightClick_WeaponTooltip()
        {
            const int mainHand = 0;
            const int offHandIndex = 1;
            var axe = new ContentId("great_axe");
            Sim.Equip(_stage.Hero, "great_axe", mainHand);
            var view = _stage.Open();
            var offHand = view.Equipment[offHandIndex];
            var tooltip = _stage.Parts.Tooltip;

            Assert.That(offHand.Item.IsNone, Is.True, "no item of the slot");
            Assert.That(offHand.Slot.Icon.sprite, Is.SameAs(_stage.Panel.Assets.ItemIcon(axe)));
            Assert.That(offHand.Slot.Dim.enabled, Is.True, "darker");
            Assert.That(view.Equipment[mainHand].Slot.Dim.enabled, Is.False);

            _stage.RightClick(offHand);
            _stage.BeginDrag(offHand);
            Assert.That(_stage.Sent.Moves, Is.Empty);
            Assert.That(_stage.Parts.IsDragIconShown, Is.False);

            _stage.Hover(offHand);
            Assert.That(tooltip.gameObject.activeSelf, Is.True);
            Assert.That(tooltip.Name.text, Is.EqualTo("Great axe"));
            Assert.That(default(DrawnText).Of(tooltip.Description), Does.Contain("Physical attack ").And.Not.Contain("Right click"));

            // Taken off: the off hand is an empty one again, under the pointer too.
            Sim.CreateItemContainers().Set(_stage.Worn, mainHand, default);
            _stage.Refresh();
            Assert.That(offHand.Slot.Icon.sprite.name, Is.EqualTo("slot_equip_off_hand"));
            Assert.That(offHand.Slot.Dim.enabled, Is.False);
            Assert.That(tooltip.Name.text, Is.EqualTo("Off hand"));
        }

        [Test]
        public void Bag_FollowsSlotCount_PassiveBonusAddsRow_Scrolls()
        {
            var view = _stage.Open();
            LayOut();
            Assert.That(Shown(view), Has.Length.EqualTo(20));
            Assert.That(view.Scroll.verticalScrollbarVisibility, Is.EqualTo(ScrollRect.ScrollbarVisibility.AutoHide), "shown only when they don't fit");

            // Pack mule's ten.
            AddSlots(10);
            _stage.Refresh();
            LayOut();
            Assert.That(Shown(view), Has.Length.EqualTo(30));
            AssertWholeRows(view);
            Assert.That(IsInView(view, 29), Is.False);

            // One notch as the input module sends it: one row.
            Turn(view, -6f);
            AssertWholeRows(view);
            Assert.That(IsInView(view, 29), Is.True);
            view.Scroll.verticalScrollbar.value = 0.6f;
            AssertWholeRows(view);

            Sim.Put(_stage.Bag, 29, "rage_potion", 2);
            _stage.Refresh();
            Assert.That(view.Bag[29].Slot.Count.text, Is.EqualTo("2"));
        }

        [Test]
        public void LockedSlot_ShowsLock()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1, isLocked: true);
            Sim.Put(_stage.Bag, 1, "iron_sword", 1);
            var view = _stage.Open();

            Assert.That(view.Bag[0].Slot.Lock.enabled, Is.True);
            Assert.That(view.Bag[0].Slot.Lock.sprite.name, Is.EqualTo("slot_lock"));
            Assert.That(view.Bag[1].Slot.Lock.enabled, Is.False);
            _stage.Click(view.Bag[0]);
            Assert.That(_stage.Parts.Card.Box.Description.text, Does.Contain("Locked"), "on the card");
        }

        /// <summary>
        /// Who may hold a shield beside its two-handed weapon sees the shield there, and without it an empty slot like any
        /// other: the outline and the slot's own tooltip, no darker copy.
        /// </summary>
        [Test]
        public void ShieldBesideTwoHanded_ShieldOrAnEmptySlot_NoDarkerCopy()
        {
            _stage.Dispose();
            var content = new TestContent().Create();
            content.Skills.Find(skill => skill.Key == "dual_wield").ShieldBeside = WeaponType.TwoHandedAxe;
            _stage = new InventoryStage(content: content);
            Sim.EntityManager.GetBuffer<KnownSkill>(_stage.Hero).Add(new KnownSkill { SkillId = new ContentId("dual_wield"), Level = 1 });
            Sim.Equip(_stage.Hero, "great_axe", 0);
            Sim.Equip(_stage.Hero, "wooden_shield", 1);

            var offHand = _stage.Open().Equipment[1];
            Assert.That(offHand.Item.Id, Is.EqualTo(new ContentId("wooden_shield")));
            Assert.That(offHand.Slot.Icon.sprite, Is.SameAs(_stage.Panel.Assets.ItemIcon(new ContentId("wooden_shield"))));
            Assert.That(offHand.Slot.Dim.enabled, Is.False);

            _stage.RightClick(offHand);
            _stage.Handle(_stage.Sent.Moves[0]);

            Assert.That(offHand.Item.IsNone, Is.True);
            Assert.That(offHand.Slot.Icon.sprite.name, Is.EqualTo("slot_equip_off_hand"));
            Assert.That(offHand.Slot.Dim.enabled, Is.False);
            _stage.Hover(offHand);
            Assert.That(_stage.Parts.Tooltip.Name.text, Is.EqualTo("Off hand"));
        }

        /// <summary>
        /// A worn item shows its padlock as a bag item does (Yura, 2026-12-12); a locked two-handed weapon's darker copy in
        /// the off hand shows none, so the one lock isn't drawn twice.
        /// </summary>
        [Test]
        public void LockedWornItem_ShowsLock_DarkerCopyInOffHandDoesNot()
        {
            Sim.Put(_stage.Worn, 0, "great_axe", 1, isLocked: true);
            Sim.Put(_stage.Worn, 2, "iron_helmet", 1);
            var view = _stage.Open();

            Assert.That(view.Equipment[0].Slot.Lock.enabled, Is.True, "the axe in the main hand");
            Assert.That(view.Equipment[0].Item.IsLocked, Is.True);
            Assert.That(view.Equipment[1].Slot.Dim.enabled, Is.True, "the darker copy is drawn");
            Assert.That(view.Equipment[1].Slot.Lock.enabled, Is.False, "the darker copy has no padlock");
            Assert.That(view.Equipment[2].Slot.Lock.enabled, Is.False, "an unlocked helmet");
            _stage.Click(view.Equipment[0]);
            Assert.That(_stage.Parts.Card.Box.Description.text, Does.Contain("Locked"), "on the card");
        }

        /// <summary>An enhanced item never stacks: its +N stands at the bottom left, where the padlock isn't.</summary>
        [Test]
        public void EnhancedItem_PlusNAtBottomLeft_CountPlaceEmpty()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1, instance: _stage.CreateInstance(7));
            var view = _stage.Open();
            LayOut();
            var slot = view.Bag[0].Slot;

            Assert.That(slot.Level.enabled, Is.True);
            Assert.That(slot.Level.text, Is.EqualTo("+7"));
            Assert.That(slot.Count.enabled, Is.False);
            Assert.That(slot.Level.color, Is.EqualTo(_stage.Panel.Ui.Config.DigitColor));
            var place = Bounds(slot.Level);
            var box = Bounds(slot);
            Assert.That(place.xMin - box.xMin, Is.EqualTo(3f).Within(0.01f));
            Assert.That(box.yMax - place.yMax, Is.EqualTo(22f).Within(0.01f));
            Assert.That(place.height, Is.EqualTo(12f).Within(0.01f));
            Assert.That(slot.Level.transform.GetSiblingIndex(), Is.GreaterThan(slot.Lock.transform.GetSiblingIndex()), "over the padlock's layer");
        }

        [Test]
        public void LockedEnhancedItem_PadlockTopRight_PlusNBottomLeft_NoOverlap()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1, isLocked: true, instance: _stage.CreateInstance(10));
            var view = _stage.Open();
            LayOut();
            var slot = view.Bag[0].Slot;
            Assert.That(slot.Lock.enabled && slot.Level.enabled, Is.True, "both");
            Assert.That(slot.Level.text, Is.EqualTo("+10"));

            // The padlock's drawn pixels and the digits as drawn, their ring too, from the slot's top left.
            var padlock = DrawnPixels(slot.Lock.sprite);
            Assert.That(padlock.xMin, Is.GreaterThanOrEqualTo(18f), "at the right");
            Assert.That(padlock.yMax, Is.LessThanOrEqualTo(18f), "at the top");
            slot.Level.ForceMeshUpdate();
            var mesh = slot.Level.textInfo.meshInfo[0];
            var low = Vector3.positiveInfinity;
            var high = Vector3.negativeInfinity;
            for (int i = 0; i < mesh.vertexCount; i++)
            {
                low = Vector3.Min(low, mesh.vertices[i]);
                high = Vector3.Max(high, mesh.vertices[i]);
            }

            var box = Bounds(slot);
            var corner = slot.Level.rectTransform.TransformPoint(low);
            var far = slot.Level.rectTransform.TransformPoint(high);
            var digits = Rect.MinMaxRect(corner.x - box.xMin, box.yMax - far.y, far.x - box.xMin, box.yMax - corner.y);
            Assert.That(digits.Overlaps(padlock), Is.False, $"{digits} and {padlock}");
            // The quads hold each glyph's clear padding too, so they are a little larger than the pixels drawn.
            Assert.That(digits.xMin, Is.GreaterThanOrEqualTo(0f), "inside the slot");
            Assert.That(digits.yMax, Is.LessThanOrEqualTo(34f), "above the frame's bottom");
        }

        [Test]
        public void Stack_CountAtTopLeft_LevelPlaceEmpty()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            Sim.Put(_stage.Bag, 1, "rage_potion", 20);
            var view = _stage.Open();
            LayOut();

            var stack = view.Bag[1].Slot;
            Assert.That(stack.Count.enabled, Is.True);
            Assert.That(stack.Count.text, Is.EqualTo("20"));
            Assert.That(stack.Level.enabled, Is.False);
            var box = Bounds(stack);
            Assert.That(box.yMax - Bounds(stack.Count).yMax, Is.LessThan(4f), "at the top");
            Assert.That(Bounds(stack.Count).xMin - box.xMin, Is.LessThan(6f), "at the left");
            var single = view.Bag[0].Slot;
            Assert.That(single.Count.enabled || single.Level.enabled, Is.False, "one of something shows neither");
            Assert.That(single.Hotkey.enabled, Is.False);
        }

        [Test]
        public void Title_KindAndName_LongNameEllipsized()
        {
            var view = _stage.Open();
            Assert.That(view.Frame.Title.text, Is.EqualTo("Inventory: Bran"));
            LayOut();
            _stage.Panel.Hover(view.Frame.TitleBand);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.False, "it fits");
            _stage.Panel.Leave(view.Frame.TitleBand);

            var title = view.Frame.Title;
            Assert.That(title.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(title.textWrappingMode, Is.EqualTo(TextWrappingModes.NoWrap));
            Assert.That(title.richText, Is.False);
            Assert.That(Bounds(title).xMax, Is.LessThan(Bounds(view.Frame.CloseButton).xMin));
            string cut = new string('W', 100);
            view.Frame.SetTitle(cut);
            _stage.Panel.Hover(view.Frame.TitleBand);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.True, "cut: in full");
            Assert.That(_stage.Parts.Tooltip.Name.text, Is.EqualTo(cut));
        }

        [Test]
        public void UnchangedSnapshot_WritesNothing()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            var view = _stage.Open();
            view.Bag[0].Slot.Icon.sprite = null;
            view.Bag[1].Slot.Back.color = Color.magenta;
            view.Equipment[0].Slot.Icon.sprite = null;
            view.Frame.SetTitle("?");

            _stage.Refresh();
            // One slot's change writes that slot.
            Sim.Put(_stage.Bag, 2, "rage_potion", 2);
            _stage.Refresh();

            Assert.That(view.Bag[2].Slot.Icon.sprite != null, Is.True);
            Assert.That(view.Bag[0].Slot.Icon.sprite == null, Is.True);
            Assert.That(view.Bag[1].Slot.Back.color, Is.EqualTo(Color.magenta));
            Assert.That(view.Equipment[0].Slot.Icon.sprite == null, Is.True);
            Assert.That(view.Frame.Title.text, Is.EqualTo("?"));
        }

        /// <summary>The gold stands on the group panel's header instead.</summary>
        [Test]
        public void Inventory_HasNoGoldLine_UnloadStays()
        {
            Sim.Gold = 1234567;
            var view = _stage.Open();

            Assert.That(view.GetComponentsInChildren<TMP_Text>(true).Select(text => text.text), Has.None.Contains("1,234,567"));
            Assert.That(view.GetComponentsInChildren<TMP_Text>(true).Select(text => text.name), Has.None.EqualTo("Gold"));
            Assert.That(view.GetComponentsInChildren<Image>(true).Select(image => image.sprite != null ? image.sprite.name : ""), Has.None.EqualTo("icon_gold"));
            Assert.That(view.UnloadButton.gameObject.activeInHierarchy && view.UnloadButton.interactable, Is.True);
        }

        [Test]
        public void UnloadButton_SaysWhatItDoes()
        {
            var view = _stage.Open();

            _stage.Panel.Hover(view.UnloadTip);

            Assert.That(_stage.Parts.Tooltip.Name.text, Is.EqualTo("Unload to the stash; locked slots stay"));
        }

        /// <summary>The idle frames rebuild nothing but the portrait.</summary>
        [Test]
        public void Portrait_DrawnOnACanvasOfItsOwn()
        {
            Sim.Equip(_stage.Hero, "iron_sword", 0);
            var view = _stage.Open();

            var body = view.Portrait.Layers[0];
            Assert.That(view.Portrait.Layers.ToArray().Count(layer => layer.enabled), Is.GreaterThan(1), "the body and its gear");
            Assert.That(body.canvas.transform.IsChildOf(view.transform), Is.True);
            Assert.That(body.canvas.overrideSorting, Is.False);
            Assert.That(body.canvas.GetComponent<GraphicRaycaster>() == null, Is.True);
            Assert.That(view.Frame.Title.canvas.transform.IsChildOf(view.transform), Is.False);
        }

        [Test]
        public void FitsAtSmallestCanvas()
        {
            AddSlots(40);
            Sim.EntityManager.SetComponentData(_stage.Hero, new CharacterName { Value = LongName });
            ((RectTransform)_stage.Panel.Ui.Canvas.transform).sizeDelta = _smallestCanvas;
            var view = _stage.Open();
            LayOut();

            var window = Bounds(view);
            Assert.That(Holds(Bounds(_stage.Panel.Ui.Canvas), window), Is.True, "on the screen");
            foreach (var part in view.Equipment.Select(slot => (Component)slot).Concat(new Component[] { view.Portrait, view.Scroll, view.Scroll.verticalScrollbar, view.UnloadButton, view.Frame.Title }))
            {
                Assert.That(Holds(window, Bounds(part)), Is.True, part.name);
            }

            for (int i = 0; i < Columns * VisibleRows; i++)
            {
                Assert.That(IsInView(view, i), Is.True, $"slot {i}");
            }

            Assert.That(Bounds(view.Scroll.viewport).Overlaps(Bounds(view.Scroll.verticalScrollbar)), Is.False);
            var slots = view.Equipment.Concat(view.Bag.Take(Columns * VisibleRows)).ToArray();
            foreach (var slot in slots)
            {
                Assert.That(slots.Count(other => Bounds(other).Overlaps(Bounds(slot))), Is.EqualTo(1), "no two slots overlap");
                Assert.That(Bounds(slot).Overlaps(Bounds(view.Portrait)), Is.False);
                Assert.That(slot.Rect.rect.size, Is.EqualTo(new Vector2(36f, 36f)));
            }
        }

        [Test]
        public void InventoryWindow_NoAllocationSteadyState()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1, instance: _stage.CreateInstance(2));
            Sim.Equip(_stage.Hero, "iron_helmet", 2);
            var view = _stage.Open();
            var window = _stage.Panel.Windows.Open(WindowId.Inventory, _stage.Hero);
            RefreshFrames(window, 60);
            var frame = view.Portrait.Layers[0].sprite;
            bool isAnimated = false;
            for (int i = 0; i < 60; i++)
            {
                RefreshFrames(window, 1);
                isAnimated |= view.Portrait.Layers[0].sprite != frame;
            }

            Assert.That(isAnimated, Is.True, "precondition: the portrait is");
            Assert.That(() => RefreshFrames(window, 60), Is.Not.AllocatingGCMemory());

            _stage.BeginDrag(view.Bag[0]);
            RefreshFrames(window, 1);
            Assert.That(_stage.Parts.Drag.IsOn, Is.True);
            Assert.That(() => RefreshFrames(window, 60), Is.Not.AllocatingGCMemory());
        }

        /// <summary>The card doesn't stay where its slot was.</summary>
        [Test]
        public void BagScrolledUnderCard_ClosesIt()
        {
            AddSlots(10);
            Sim.Put(_stage.Bag, 7, "iron_sword", 1);
            var view = _stage.Open();
            LayOut();
            _stage.Click(view.Bag[7]);
            _stage.Refresh();
            Assert.That(_stage.Parts.Card.IsOpen, Is.True, "precondition");

            view.Scroll.verticalScrollbar.value = 0f;
            _stage.Refresh();

            Assert.That(_stage.Parts.Card.IsOpen, Is.False);
        }

        [Test]
        public void Scroll_ThumbStaysWithTheRows()
        {
            AddSlots(10);
            var view = _stage.Open();
            LayOut();
            var scrollbar = view.Scroll.verticalScrollbar;

            scrollbar.value = 0.8f;
            Assert.That(scrollbar.value, Is.EqualTo(1f).Within(0.001f), "still the first row");
            scrollbar.value = 0.2f;
            Assert.That(scrollbar.value, Is.EqualTo(0f).Within(0.001f));
            AssertWholeRows(view);
        }

        /// <summary>A touchpad's turns add up.</summary>
        [Test]
        public void Scroll_SmallTurnsAddUpToARow()
        {
            AddSlots(10);
            var view = _stage.Open();
            LayOut();

            Turn(view, -1f);
            Assert.That(IsInView(view, 0), Is.True, "too little yet");
            Turn(view, 1f);
            Turn(view, -1f);
            Turn(view, -1f);
            Turn(view, -1f);
            Assert.That(IsInView(view, 0), Is.True, "turning back starts anew");
            Turn(view, -1f);

            Assert.That(IsInView(view, 0), Is.False);
            AssertWholeRows(view);
        }

        private void Turn(InventoryView view, float turn)
        {
            ExecuteEvents.Execute(view.Scroll.gameObject, new PointerEventData(null) { scrollDelta = new Vector2(0f, turn) }, ExecuteEvents.scrollHandler);
        }

        private void RefreshFrames(IWindow window, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                _now += 0.05f;
                window.Refresh(_now);
                _stage.Parts.Drag.Sync();
            }
        }

        private void AddSlots(int count)
        {
            var bag = Sim.EntityManager.GetBuffer<InventorySlot>(_stage.Hero);
            for (int i = 0; i < count; i++)
            {
                bag.Add(default);
            }
        }

        private ItemSlotView[] Shown(InventoryView view)
        {
            return view.Bag.Where(slot => slot.gameObject.activeSelf).ToArray();
        }

        private void LayOut()
        {
            Canvas.ForceUpdateCanvases();
            foreach (var scroll in _stage.Panel.Ui.Canvas.GetComponentsInChildren<ScrollRect>())
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            }

            Canvas.ForceUpdateCanvases();
        }

        private bool IsInView(InventoryView view, int slot)
        {
            return Holds(Bounds(view.Scroll.viewport), Bounds(view.Bag[slot]));
        }

        private void AssertWholeRows(InventoryView view)
        {
            float top = Bounds(view.Scroll.viewport).yMax;
            Assert.That(view.Bag.Any(slot => Mathf.Abs(Bounds(slot).yMax - top) < 0.01f), Is.True, "a row starts at the top");
        }

        /// <summary>A sprite's pixels that aren't clear, from its top left.</summary>
        private Rect DrawnPixels(Sprite sprite)
        {
            var texture = new Texture2D(2, 2);
            try
            {
                Assert.That(texture.LoadImage(System.IO.File.ReadAllBytes(UnityEditor.AssetDatabase.GetAssetPath(sprite))), Is.True);
                int xMin = int.MaxValue, yMin = int.MaxValue, xMax = int.MinValue, yMax = int.MinValue;
                for (int y = 0; y < texture.height; y++)
                {
                    for (int x = 0; x < texture.width; x++)
                    {
                        if (texture.GetPixel(x, y).a > 0f)
                        {
                            int top = texture.height - 1 - y;
                            xMin = Mathf.Min(xMin, x);
                            xMax = Mathf.Max(xMax, x + 1);
                            yMin = Mathf.Min(yMin, top);
                            yMax = Mathf.Max(yMax, top + 1);
                        }
                    }
                }

                return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        private bool Holds(Rect box, Rect part)
        {
            const float Slack = 0.01f;
            return part.xMin >= box.xMin - Slack && part.xMax <= box.xMax + Slack && part.yMin >= box.yMin - Slack && part.yMax <= box.yMax + Slack;
        }

        private Rect Bounds(Component component)
        {
            var corners = new Vector3[4];
            ((RectTransform)component.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
