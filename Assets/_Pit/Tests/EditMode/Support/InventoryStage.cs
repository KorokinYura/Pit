using System;
using System.Linq;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.UI;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Pit.UI.Forge;
using Pit.UI.Inventory;
using Pit.UI.Shop;
using Pit.UI.Stash;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>The shipped inventory window of a warrior in the hub, over the group panel's test world, with the bottom bar under it.</summary>
    public sealed class InventoryStage : IDisposable
    {
        private float _now;

        /// <param name="hasEnhancement">Some enhancement window can be opened.</param>
        /// <param name="catalog">The content the UI shows; null for the shipped catalog.</param>
        /// <param name="content">The simulation's content; null for the test content.</param>
        public InventoryStage(bool hasEnhancement = false, ContentCatalog? catalog = null, ContentDefinitions? content = null)
        {
            Panel = new GroupPanelStage(hasWindows: true, hasEnhancement: hasEnhancement, catalog: catalog, content: content);
            try
            {
                Hero = Sim.Hire("Bran", "warrior");
                BarView = Object.Instantiate(Panel.Ui.Config.BottomBarPrefab, Panel.Ui.Canvas.transform, false);
                var parts = Panel.Parts;
                BarView.Attach(Panel.Ui.Config, parts.Looks, parts.Tooltip, parts.ItemTooltip, parts.SkillTooltip, parts.Drag);
                var reader = new CharacterReads(Sim.World).CreateBar(Panel.Selection, parts.Looks, Panel.Assets, Panel.Roster);
                Bar = new BottomBarController(BarView, reader, Panel.BarOrders, Panel.Aiming, BarOrders, Panel.Assets, parts.Looks, Panel.Windows, new BarNews(Sim.World, Panel.Clock, Rejections, Panel.Assets), Panel.Controls, Panel.Keys, Panel.Ui.Config, parts.Drag, Panel.Clock);
                Loop = Panel.CreateLoop(Bar, Panel.Aiming);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public GroupPanelStage Panel { get; }

        public SimTestWorld Sim => Panel.Sim;

        public Entity Hero { get; }

        public RecordingItemSender Sent => Panel.Items;

        public RecordingCharacterSender BarOrders => Panel.CharacterOrders;

        public Rejections Rejections => Panel.Rejections;

        public BottomBarView BarView { get; } = null!;

        public BottomBarController Bar { get; } = null!;

        /// <summary>The UI's frames, with its keys.</summary>
        public UiLoop Loop { get; } = null!;

        public UiParts Parts => Panel.Parts;

        public ItemContainerRef Bag => Sim.InventoryOf(Hero);

        public ItemContainerRef Worn => Sim.EquipmentOf(Hero);

        /// <summary>The stash's own container.</summary>
        public ItemContainerRef Stash => Sim.InventoryOf(Sim.Stash);

        /// <summary>The stash window, opened if it isn't, and the frame that fills it.</summary>
        public StashView OpenStash()
        {
            Panel.Refresh();
            Panel.Windows.Open(WindowId.Stash);
            Refresh();
            return Panel.Ui.Canvas.GetComponentsInChildren<StashView>().Single();
        }

        /// <summary>The shop window, opened if it isn't, and the frame that fills it.</summary>
        public ShopView OpenShop()
        {
            Panel.Refresh();
            Panel.Windows.Open(WindowId.Shop);
            Refresh();
            return Panel.Ui.Canvas.GetComponentsInChildren<ShopView>().Single();
        }

        /// <summary>The forge window, opened if it isn't, and the frame that fills it.</summary>
        public ForgeView OpenForge()
        {
            Panel.Refresh();
            Panel.Windows.Open(WindowId.Forge);
            Refresh();
            return Panel.Ui.Canvas.GetComponentsInChildren<ForgeView>().Single();
        }

        /// <summary>The grid's slot that shows a stash slot now.</summary>
        public ItemSlotView StashSlot(StashView view, int stashSlot)
        {
            for (int i = 0; i < view.Slots.Count; i++)
            {
                if (view.SlotOf(i) == stashSlot)
                {
                    return view.Slots[i];
                }
            }

            throw new InvalidOperationException($"No slot of the grid shows stash slot {stashSlot}.");
        }

        /// <summary>The window of the hero, opened if it isn't, and the frame that fills it.</summary>
        public InventoryView Open()
        {
            return Open(Hero);
        }

        public InventoryView Open(Entity character)
        {
            Panel.Refresh();
            int before = Views().Length;
            Panel.Windows.Open(WindowId.Inventory, character);
            Refresh();
            var views = Views();
            return views.Length > before ? views[views.Length - 1] : views.Single();
        }

        /// <summary>One frame, the bar's too.</summary>
        public void Refresh()
        {
            _now += 1f;
            Panel.Refresh();
            Rejections.Sync();
            Bar.Refresh(_now);
        }

        /// <summary>A tick and its frame.</summary>
        public void Tick()
        {
            Sim.Tick();
            Refresh();
        }

        /// <summary>An upgraded item's instance.</summary>
        public Entity CreateInstance(int level)
        {
            var instance = Sim.EntityManager.CreateEntity();
            Sim.EntityManager.AddComponentData(instance, new Enhancement { Level = level });
            return instance;
        }

        public SentItemMove Move(ItemContainerRef from, int slot, string itemKey, ItemContainerRef to, int toSlot)
        {
            return new SentItemMove(from, slot, new ContentId(itemKey), to, toSlot);
        }

        /// <summary>What was sent, as the simulation's tick handles it.</summary>
        public void Handle(SentItemMove move)
        {
            Sim.Queue(new MoveItemRequest { From = move.From, FromSlot = move.FromSlot, ItemId = move.ItemId, To = move.To, ToSlot = move.ToSlot });
            Sim.Tick();
            Refresh();
        }

        public void Click(ItemSlotView slot)
        {
            Click(slot.Slot);
        }

        public void Click(Component target)
        {
            Panel.Click(target);
        }

        public void RightClick(ItemSlotView slot, int clickCount = 1)
        {
            Panel.RightClick(slot.Slot, clickCount);
        }

        public void RightClick(Component target)
        {
            Panel.RightClick(target);
        }

        /// <summary>The pointer presses the slot: whatever else a press closes hears of it first.</summary>
        public void Press(ItemSlotView slot)
        {
            Parts.Card.OnPressed(slot.Slot.Control.targetGraphic.gameObject);
        }

        public void Hover(ItemSlotView slot)
        {
            Panel.Hover(slot.Slot);
        }

        public void BeginDrag(ItemSlotView slot)
        {
            BeginDrag(slot.Slot);
        }

        public void BeginDrag(SlotView slot)
        {
            ExecuteEvents.Execute(slot.gameObject, Pointer(), ExecuteEvents.beginDragHandler);
        }

        /// <summary>Lets a slot's drag go over something, as the input module does: the drop, then the drag's end.</summary>
        public void DropOn(ItemSlotView dragged, Component target)
        {
            DropOn(dragged.Slot, target);
        }

        public void DropOn(SlotView dragged, Component target)
        {
            ExecuteEvents.Execute(target.gameObject, Pointer(), ExecuteEvents.dropHandler);
            var pointer = Pointer();
            pointer.pointerCurrentRaycast = new RaycastResult { gameObject = target.gameObject };
            ExecuteEvents.Execute(dragged.gameObject, pointer, ExecuteEvents.endDragHandler);
        }

        public void Drag(ItemSlotView slot, Component target)
        {
            BeginDrag(slot);
            DropOn(slot, target);
        }

        public void Dispose()
        {
            Panel.Dispose();
        }

        private InventoryView[] Views()
        {
            return Panel.Ui.Canvas.GetComponentsInChildren<InventoryView>();
        }

        private PointerEventData Pointer()
        {
            return new PointerEventData(null);
        }
    }
}
