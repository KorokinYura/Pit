using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Collections;

namespace Pit.Sim.Roster
{
    /// <summary>What a new hire of a class wears, the one place of how its starting gear goes into the slots.</summary>
    public readonly struct StartingGear
    {
        /// <summary>Every slot of the layout with its kind and nothing in it.</summary>
        public void Empty(NativeArray<EquipmentSlot> equipment)
        {
            var layout = default(EquipmentLayout);
            for (int slot = 0; slot < equipment.Length; slot++)
            {
                equipment[slot] = new EquipmentSlot { Kind = layout.KindAt(slot) };
            }
        }

        /// <summary>The same with the class's gear in: fresh copies, no instance (the builder checked that each item fits its slot).</summary>
        /// <param name="equipment">As long as the layout; what it held is gone.</param>
        public void Wear(ref ClassBlob characterClass, NativeArray<EquipmentSlot> equipment)
        {
            Empty(equipment);
            var layout = default(EquipmentLayout);
            for (int g = 0; g < characterClass.StartingGear.Length; g++)
            {
                var gear = characterClass.StartingGear[g];
                equipment[gear.Slot] = new EquipmentSlot { Kind = layout.KindAt(gear.Slot), ItemId = gear.ItemId };
            }
        }
    }
}
