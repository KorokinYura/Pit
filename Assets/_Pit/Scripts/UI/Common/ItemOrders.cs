using Pit.Commands;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.UI.Common
{
    /// <summary>
    /// The items' orders from every window. A slot that gave or took an item in a move takes no further move until a tick
    /// has handled that one, so a double click sends one; a slot's lock, a character's unloading and a
    /// recipe's learning wait in the same way, each only for itself. An attempt to enhance waits in its own window.
    /// </summary>
    public sealed class ItemOrders
    {
        private enum Order
        {
            Move,
            Lock,
            Unload,
            Learn,
        }

        private readonly EntityManager _entityManager;
        private readonly IItemCommandSender _commands;
        // The slots an order went out for in the newest tick.
        private readonly TickHold<(Order Order, ItemContainerRef Container, int Slot)> _sent;

        public ItemOrders(World world, TickClock clock, IItemCommandSender commands)
        {
            _entityManager = world.EntityManager;
            _commands = commands;
            _sent = new TickHold<(Order Order, ItemContainerRef Container, int Slot)>(clock);
        }

        /// <summary>Whether a slot still holds what the player saw in it (no item: it is still empty), however many.</summary>
        public bool IsStill(in DragPayload seen)
        {
            return TryFind(seen.Container, seen.Slot, out var id, out var instance) && id == seen.ItemId && instance == seen.Instance;
        }

        /// <summary>Moves the whole stack.</summary>
        /// <param name="toSlot">-1 picks one.</param>
        public void Move(in DragPayload item, in ItemContainerRef to, int toSlot)
        {
            if (!IsStill(item) || IsHeld(Order.Move, item.Container, item.Slot) || IsHeld(Order.Move, to, toSlot))
            {
                return;
            }

            Hold(Order.Move, item.Container, item.Slot);
            if (toSlot >= 0)
            {
                Hold(Order.Move, to, toSlot);
            }

            _commands.MoveItem(item.Container, item.Slot, item.ItemId, to, toSlot, 0);
        }

        public void SetLock(in ItemContainerRef container, int slot, ContentId item, bool isLocked)
        {
            if (!IsHeld(Order.Lock, container, slot))
            {
                Hold(Order.Lock, container, slot);
                _commands.SetLock(container, slot, item, isLocked);
            }
        }

        /// <summary>The player learns the recipe an item teaches, which uses one of it up.</summary>
        public void Learn(in DragPayload item)
        {
            if (IsStill(item) && !IsHeld(Order.Learn, item.Container, item.Slot))
            {
                Hold(Order.Learn, item.Container, item.Slot);
                _commands.LearnRecipe(item.Container, item.Slot, item.ItemId);
            }
        }

        public void Unload(Entity character)
        {
            var bag = new ItemContainerRef { Owner = character, Kind = ContainerKind.Inventory };
            if (!IsHeld(Order.Unload, bag, 0))
            {
                Hold(Order.Unload, bag, 0);
                _commands.Unload(character);
            }
        }

        /// <summary>One attempt to enhance an item with a scroll; false, and nothing sent, when either changed since it was seen.</summary>
        public bool TryEnhance(in DragPayload item, in DragPayload scroll)
        {
            if (!IsStill(item) || !IsStill(scroll))
            {
                return false;
            }

            _commands.EnhanceItem(item.Container, item.Slot, item.ItemId, item.Instance, scroll.Container, scroll.Slot, scroll.ItemId);
            return true;
        }

        private bool IsHeld(Order order, in ItemContainerRef container, int slot)
        {
            return _sent.IsHeld((order, container, slot));
        }

        private void Hold(Order order, in ItemContainerRef container, int slot)
        {
            _sent.Hold((order, container, slot));
        }

        private bool TryFind(in ItemContainerRef container, int index, out ContentId id, out Entity instance)
        {
            id = default;
            instance = default;
            if (container.Kind == ContainerKind.Equipment)
            {
                if (!_entityManager.HasBuffer<EquipmentSlot>(container.Owner))
                {
                    return false;
                }

                var worn = _entityManager.GetBuffer<EquipmentSlot>(container.Owner, true);
                if (index >= worn.Length)
                {
                    return false;
                }

                id = worn[index].ItemId;
                instance = worn[index].Instance;
                return true;
            }

            if (!_entityManager.HasBuffer<InventorySlot>(container.Owner))
            {
                return false;
            }

            var slots = _entityManager.GetBuffer<InventorySlot>(container.Owner, true);
            if (index >= slots.Length)
            {
                return false;
            }

            id = slots[index].ItemId;
            instance = slots[index].Instance;
            return true;
        }
    }
}
