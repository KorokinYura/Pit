using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Inventory
{
    /// <summary>
    /// The inventory window's content, on its prefab: the character with its equipment round it, the bag and the unload
    /// button. It makes the bag's slots on demand. It tells <see cref="InventoryController"/> what the player
    /// did; it decides nothing.
    /// </summary>
    public sealed class InventoryView : MonoBehaviour, IViewReset
    {
        private const string Kind = "Inventory";

        public WindowView Frame = null!;
        [Tooltip("On the title band: the title in full when it is cut.")]
        public FullNameTip TitleTip = null!;
        [Tooltip("On a canvas of its own, so its idle frames rebuild nothing else.")]
        public CharacterPortrait Portrait = null!;
        [Tooltip("By the equipment layout's index.")]
        public ItemSlotView[] Equipment = Array.Empty<ItemSlotView>();
        [Tooltip("What an empty equipment slot shows, by the layout's index.")]
        public Sprite[] Silhouettes = Array.Empty<Sprite>();
        [Tooltip("The bag; it scrolls by whole rows.")]
        public PixelScroll Scroll = null!;
        [Tooltip("The bag around its slots.")]
        public DropArea BagArea = null!;
        [Tooltip("An inactive slot; the bag makes its slots from it.")]
        public ItemSlotView BagTemplate = null!;
        public Button UnloadButton = null!;
        public HoverTip UnloadTip = null!;

        private readonly List<ItemSlotView> _bag = new List<ItemSlotView>();
        private UiConfig _config = null!;
        private SlotLooks _looks = null!;
        private Tooltip _tooltip = null!;
        private ItemTooltip _itemTooltip = null!;
        private uint _version;
        private FixedString64Bytes _name;

        /// <summary>Every slot made so far; those past the inventory's are hidden.</summary>
        public IReadOnlyList<ItemSlotView> Bag => _bag;

        /// <summary>What the portrait draws.</summary>
        public PortraitLook Look { get; private set; } = null!;

        /// <summary>The bag got a slot, at an index.</summary>
        public Action<int>? BagSlotMade { get; set; }

        public Action? UnloadClicked { get; set; }

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, PortraitLook look)
        {
            Look = look;
            _config = config;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            var layout = default(EquipmentLayout);
            for (int i = 0; i < Equipment.Length; i++)
            {
                Equipment[i].Attach(config, looks, tooltip, itemTooltip, layout.KindAt(i), Silhouettes[i]);
            }

            BagTemplate.gameObject.SetActive(false);
            TitleTip.Attach(tooltip);
            UnloadTip.Attach(tooltip, "Unload to the stash; locked slots stay", "");
            UnloadButton.onClick.AddListener(() => UnloadClicked?.Invoke());
        }

        /// <summary>Nothing of the last opening: no slot drawn or lit, the bag at its top, the portrait empty.</summary>
        public void Forget()
        {
            _version = 0;
            _name = default;
            BagSlotMade = null;
            UnloadClicked = null;
            foreach (var slot in Equipment)
            {
                slot.Forget();
            }

            foreach (var slot in _bag)
            {
                slot.Forget();
                slot.gameObject.SetActive(false);
            }

            Scroll.Rewind();
            Look.Forget();
        }

        /// <summary>Draws what changed since the last draw.</summary>
        public void Draw(ObservableData<ItemsSnapshot> data)
        {
            // Both versions only grow, so their sum changes when either did.
            uint version = data.Version + _looks.Version;
            if (version == _version)
            {
                return;
            }

            _version = version;
            var items = data.Value;
            DrawTitle(items.Name);
            var layout = default(EquipmentLayout);
            int mainHand = layout.SlotOf(EquipmentSlotKind.MainHand);
            int offHand = layout.SlotOf(EquipmentSlotKind.OffHand);
            for (int i = 0; i < items.Equipment.Count; i++)
            {
                // A weapon that takes both hands shows, darker, in the off hand too.
                bool showsHeld = i == offHand && items.IsOffHandBlocked;
                Equipment[i].Show(items.Equipment[i], showsHeld ? items.Equipment[mainHand] : default, items.Sets);
            }

            DrawBag(items.Bag, items.Sets);
        }

        private void DrawTitle(in FixedString64Bytes name)
        {
            if (name != _name)
            {
                _name = name;
                Frame.SetTitle($"{Kind}: {name}");
                TitleTip.Refresh();
            }
        }

        private void DrawBag(IReadOnlyList<SlotItem> items, in WornSets sets)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (i == _bag.Count)
                {
                    MakeSlot();
                }

                _bag[i].gameObject.SetActive(true);
                _bag[i].Show(items[i], default, sets);
            }

            for (int i = items.Count; i < _bag.Count; i++)
            {
                _bag[i].gameObject.SetActive(false);
            }
        }

        private void MakeSlot()
        {
            var slot = Instantiate(BagTemplate, BagTemplate.transform.parent, false);
            slot.Attach(_config, _looks, _tooltip, _itemTooltip);
            _bag.Add(slot);
            BagSlotMade?.Invoke(_bag.Count - 1);
        }
    }
}
