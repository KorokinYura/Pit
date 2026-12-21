using Pit.Sim.Content;
using Pit.Sim.Stats;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Armor set bonuses (Yura, 2026-12-20/21; Plan 06 M2): a set's worn count is the number of its distinct items worn,
    /// an enhanced piece counting as its template (its slot keeps the template's id); every step whose piece count is at
    /// most the worn count is reached and adds its modifiers. The one place of that rule: ApplyPermanentStatsSystem adds
    /// the reached steps through it, and the item card's set block (worn pieces, reached steps) asks it too (WornSets).
    /// <c>default(SetPieces)</c> is enough to call it.
    /// </summary>
    public struct SetPieces
    {
        /// <summary>
        /// Adds the modifiers of every reached step of each set a worn item belongs to, once per set (tagged with the set by
        /// the bake). An item or a set missing from content adds nothing.
        /// </summary>
        public void AddReachedSteps(DynamicBuffer<StatModifier> modifiers, DynamicBuffer<EquipmentSlot> equipment, ref ContentBlob content)
        {
            var sets = FindWornSets(equipment, ref content);
            for (int i = 0; i < sets.Length; i++)
            {
                ref var set = ref content.Sets[sets[i]];
                int worn = CountWorn(ref set, equipment);
                for (int s = 0; s < set.Steps.Length; s++)
                {
                    ref var step = ref set.Steps[s];
                    for (int m = 0; IsReached(ref step, worn) && m < step.Modifiers.Length; m++)
                    {
                        modifiers.Add(step.Modifiers[m]);
                    }
                }
            }
        }

        /// <summary>
        /// The sets the worn items belong to, each once, by their index in <see cref="ContentBlob.Sets"/>, in the order of the
        /// first slot that wears one. The bake puts set items only on the four armor slots, so at most four (the list holds 15).
        /// An item or a set missing from content is left out.
        /// </summary>
        public FixedList64Bytes<int> FindWornSets(DynamicBuffer<EquipmentSlot> equipment, ref ContentBlob content)
        {
            var sets = new FixedList64Bytes<int>();
            for (int slot = 0; slot < equipment.Length; slot++)
            {
                int item = equipment[slot].IsEmpty ? -1 : content.FindItem(equipment[slot].ItemId);
                var setId = item >= 0 ? content.Items[item].SetId : default;
                int set = setId.IsNone ? -1 : content.FindSet(setId);
                if (set >= 0 && !sets.Contains(set) && sets.Length < sets.Capacity)
                {
                    sets.Add(set);
                }
            }

            return sets;
        }

        /// <summary>How many of the set's items are worn; the bake lists each item once, so each counts once.</summary>
        public int CountWorn(ref SetBlob set, DynamicBuffer<EquipmentSlot> equipment)
        {
            int worn = 0;
            for (int i = 0; i < set.ItemIds.Length; i++)
            {
                worn += IsWorn(set.ItemIds[i], equipment) ? 1 : 0;
            }

            return worn;
        }

        /// <summary>Whether a slot holds the item, enhanced or not.</summary>
        public bool IsWorn(ContentId itemId, DynamicBuffer<EquipmentSlot> equipment)
        {
            for (int slot = 0; slot < equipment.Length; slot++)
            {
                if (!equipment[slot].IsEmpty && equipment[slot].ItemId == itemId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether the step counts at this many worn pieces of its set.</summary>
        public bool IsReached(ref SetStepBlob step, int worn)
        {
            return step.Pieces <= worn;
        }
    }
}
