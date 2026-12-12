using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Content;
using Pit.Sim.Items;

namespace Pit.Tests.Balance
{
    /// <summary>
    /// Places a balance scenario's gear on a character: each item, in order, goes into the first empty layout slot it fits
    /// (EquipmentLayout, EquipmentFit) under the hand rules: a two-handed weapon needs the off hand empty and then keeps it
    /// empty, and a one-handed weapon never goes into the off hand, since no balance scenario's character knows Dual wield.
    /// The hands are asked of the game's own rule, EquipmentFit.AreHandsValid, which ItemCommandSystem checks too; keep
    /// the two in sync. The game swaps a displaced hand item out instead, but a balance setup that would need that is a
    /// mistake, so it throws.
    /// </summary>
    public sealed class BalanceLoadout
    {
        private readonly ContentDefinitions _content;
        private readonly EquipmentLayout _layout = default;
        private readonly EquipmentFit _fit = default;

        public BalanceLoadout(ContentDefinitions content)
        {
            _content = content;
        }

        /// <summary>The layout slot index of each item; throws ArgumentException naming an item that can't be placed.</summary>
        public IReadOnlyList<int> Place(IReadOnlyList<string> gearKeys)
        {
            var occupied = new EquipmentType[_layout.Count];
            var slots = new List<int>(gearKeys.Count);
            foreach (var key in gearKeys)
            {
                var type = EquipmentTypeOf(key);
                int slot = FindSlot(type, occupied);
                if (slot < 0)
                {
                    throw new ArgumentException($"No free slot fits '{key}' next to the gear placed before it.", nameof(gearKeys));
                }

                occupied[slot] = type;
                slots.Add(slot);
            }

            return slots;
        }

        private int FindSlot(EquipmentType type, EquipmentType[] occupied)
        {
            var mainHand = occupied[_layout.SlotOf(EquipmentSlotKind.MainHand)];
            var offHand = occupied[_layout.SlotOf(EquipmentSlotKind.OffHand)];
            for (int i = 0; i < occupied.Length; i++)
            {
                var kind = _layout.KindAt(i);
                if (occupied[i] != EquipmentType.None || !_fit.Fits(type, kind))
                {
                    continue;
                }

                if (kind == EquipmentSlotKind.MainHand && !_fit.AreHandsValid(type, offHand, false))
                {
                    continue;
                }

                if (kind == EquipmentSlotKind.OffHand && !_fit.AreHandsValid(mainHand, type, false))
                {
                    continue;
                }

                return i;
            }

            return -1;
        }

        private EquipmentType EquipmentTypeOf(string key)
        {
            var item = _content.Items.FirstOrDefault(definition => definition.Key == key);
            if (item == null || item.Kind != ItemKind.Equipment)
            {
                throw new ArgumentException($"'{key}' is not an equipment item of the content.", nameof(key));
            }

            return item.Equipment;
        }
    }
}
