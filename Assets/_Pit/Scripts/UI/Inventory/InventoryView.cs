using System;
using System.Collections.Generic;
using System.Text;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Sim.Items;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Inventory
{
    /// <summary>
    /// The inventory window's content, on its prefab: the character with its equipment round it, the bag, the gold and
    /// the unload button. It makes the bag's slots on demand. It tells <see cref="InventoryController"/> what the player
    /// did; it decides nothing.
    /// </summary>
    public sealed class InventoryView : MonoBehaviour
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
        public TMP_Text Gold = null!;
        public Button UnloadButton = null!;
        public HoverTip UnloadTip = null!;

        private readonly List<ItemSlotView> _bag = new List<ItemSlotView>();
        private readonly StringBuilder _gold = new StringBuilder();
        private UiConfig _config = null!;
        private SlotLooks _looks = null!;
        private Tooltip _tooltip = null!;
        private ItemTooltip _itemTooltip = null!;
        private uint _version;
        private FixedString64Bytes _name;
        private long _drawnGold = -1;

        /// <summary>Every slot made so far; those past the inventory's are hidden.</summary>
        public IReadOnlyList<ItemSlotView> Bag => _bag;

        /// <summary>The bag got a slot, at an index.</summary>
        public Action<int>? BagSlotMade { get; set; }

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip)
        {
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
            Gold.color = config.DigitColor;
            TitleTip.Attach(tooltip);
            UnloadTip.Attach(tooltip, "Unload to the stash; locked slots stay", "");
        }

        /// <summary>Draws what changed since the last draw.</summary>
        public void Draw(ObservableData<ItemsSnapshot> data)
        {
            if (data.Version == _version)
            {
                return;
            }

            _version = data.Version;
            var items = data.Value;
            DrawTitle(items.Name);
            DrawGold(items.Gold);
            for (int i = 0; i < items.Equipment.Count; i++)
            {
                Equipment[i].Show(items.Equipment[i]);
            }

            DrawBag(items.Bag);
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

        private void DrawGold(long gold)
        {
            if (gold != _drawnGold)
            {
                _drawnGold = gold;
                Gold.SetText(default(NumberText).AppendGrouped(_gold.Clear(), gold));
            }
        }

        private void DrawBag(IReadOnlyList<SlotItem> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (i == _bag.Count)
                {
                    MakeSlot();
                }

                _bag[i].gameObject.SetActive(true);
                _bag[i].Show(items[i]);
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
