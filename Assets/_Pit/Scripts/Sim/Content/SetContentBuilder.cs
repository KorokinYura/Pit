#nullable enable
using System;
using System.Collections.Generic;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Sim.Content
{
    /// <summary>
    /// Bakes the armor sets: their pieces and the bonus steps.
    /// </summary>
    internal sealed class SetContentBuilder
    {
        private readonly ContentKeys _keys;
        private readonly BlockContentChecks _blocks;

        public SetContentBuilder(ContentKeys keys, BlockContentChecks blocks)
        {
            _keys = keys;
            _blocks = blocks;
        }

        /// <summary>
        /// The sets of each set item, by item id, in the order of their body armors' types. A set lists two or more known items,
        /// each once, and each a helmet, an armor, gloves or boots (set bonuses exist only on armor pieces, Yura 2026-12-21),
        /// one a slot at most; which sets may share an item: <see cref="RejectBadSharing"/>. An unknown item is a
        /// KeyNotFoundException, the rest ArgumentOutOfRangeException, each naming the set and the item.
        /// </summary>
        public Dictionary<ContentId, List<SetDefinition>> CollectSetPieces(List<SetDefinition> sets, List<ItemDefinition> items, KnownIds ids)
        {
            var fit = default(EquipmentFit);
            var setsOfItem = new Dictionary<ContentId, List<SetDefinition>>();
            foreach (var set in sets)
            {
                if (set.Items.Count < 2)
                {
                    throw new ArgumentOutOfRangeException(nameof(sets), $"Set '{set.Key}' lists {set.Items.Count} items; a set needs two or more.");
                }

                var listed = new HashSet<ContentId>();
                // Each armor piece type has one slot.
                var slots = new HashSet<EquipmentType>();
                foreach (var key in set.Items)
                {
                    var itemId = _keys.ResolveRequired(key, ids.Items, "item", set.Key);
                    var item = items.Find(candidate => candidate.Key == key);
                    if (item.Kind != ItemKind.Equipment || !fit.HasArmorType(item.Equipment))
                    {
                        throw new ArgumentOutOfRangeException(nameof(sets), $"Set '{set.Key}' lists '{key}' ({item.Kind}, {item.Equipment}); a set is made of helmets, armors, gloves and boots only.");
                    }

                    if (!listed.Add(itemId))
                    {
                        throw new ArgumentOutOfRangeException(nameof(sets), $"Set '{set.Key}' lists '{key}' twice.");
                    }

                    if (!slots.Add(item.Equipment))
                    {
                        throw new ArgumentOutOfRangeException(nameof(sets), $"Set '{set.Key}' lists '{key}', its second piece for the {item.Equipment} slot; a set has at most one a slot, so that all of it can be worn at once.");
                    }

                    if (!setsOfItem.TryGetValue(itemId, out var holders))
                    {
                        holders = new List<SetDefinition>();
                        setsOfItem.Add(itemId, holders);
                    }

                    foreach (var other in holders)
                    {
                        RejectBadSharing(set, other, key, items);
                    }

                    holders.Add(set);
                }
            }

            foreach (var holders in setsOfItem.Values)
            {
                holders.Sort((first, second) => ((int)ArmorOf(first, items)).CompareTo((int)ArmorOf(second, items)));
            }

            return setsOfItem;
        }

        /// <summary>
        /// The sets by id, their items in content order (already checked by <see cref="CollectSetPieces"/>). A set needs steps,
        /// each of 1 to as many pieces as the set has, in ascending order (no two steps for one count), and each with a modifier.
        /// The modifiers are tagged with the set only, so they are rebuilt with the other permanent ones.
        /// </summary>
        public void BuildSets(ref BlobBuilder builder, ref ContentBlob root, List<SetDefinition> definitions, List<ItemDefinition> items)
        {
            var sorted = _keys.SortById(definitions, set => set.Key);
            var array = builder.Allocate(ref root.Sets, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.Key = _keys.ToFixedKey(definition.Key);
                entry.Armor = ArmorOf(definition, items);
                var itemIds = builder.Allocate(ref entry.ItemIds, definition.Items.Count);
                for (int n = 0; n < definition.Items.Count; n++)
                {
                    itemIds[n] = new ContentId(definition.Items[n]);
                }

                if (definition.Steps.Count == 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Set '{definition.Key}' has no steps; it needs at least one.");
                }

                var steps = builder.Allocate(ref entry.Steps, definition.Steps.Count);
                int previous = 0;
                for (int s = 0; s < definition.Steps.Count; s++)
                {
                    var step = definition.Steps[s];
                    if (step.Pieces <= previous || step.Pieces > definition.Items.Count)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Set '{definition.Key}' has a step of {step.Pieces} pieces after one of {previous}; steps need 1 to {definition.Items.Count} pieces, as many as it has, in ascending order.");
                    }

                    if (step.Modifiers.Count == 0)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Set '{definition.Key}' has a step of {step.Pieces} pieces without modifiers.");
                    }

                    _blocks.RejectBadModifiers(step.Modifiers, $"Set '{definition.Key}'");
                    previous = step.Pieces;
                    steps[s].Pieces = step.Pieces;
                    var modifiers = builder.Allocate(ref steps[s].Modifiers, step.Modifiers.Count);
                    for (int m = 0; m < step.Modifiers.Count; m++)
                    {
                        var modifier = step.Modifiers[m];
                        modifier.SourceSetId = entry.Id;
                        modifier.SourceItemId = default;
                        modifier.SourceSkillId = default;
                        modifier.SourceEffectId = default;
                        modifiers[m] = modifier;
                    }
                }
            }
        }

        /// <summary>
        /// Sets that share an item each have a body armor, of different types, which breaks their ties (SetPieces). Only one of them
        /// gives its bonuses, so they have the same first step, which makes it no matter which, and a later step needs all its
        /// set's pieces, which no two of them can have worn.
        /// </summary>
        private void RejectBadSharing(SetDefinition set, SetDefinition other, string item, List<ItemDefinition> items)
        {
            var armor = ArmorOf(set, items);
            var otherArmor = ArmorOf(other, items);
            if (armor == ArmorType.None || otherArmor == ArmorType.None || armor == otherArmor)
            {
                throw new ArgumentOutOfRangeException(nameof(set), $"Set '{set.Key}' (body armor: {armor}) lists '{item}', which is in set '{other.Key}' (body armor: {otherArmor}) too; sets that share an item need a body armor each, of different types.");
            }

            // A set without steps is refused when it is built.
            if (set.Steps.Count > 0 && other.Steps.Count > 0 && !IsSameStep(set.Steps[0], other.Steps[0]))
            {
                throw new ArgumentOutOfRangeException(nameof(set), $"Set '{set.Key}' lists '{item}', which is in set '{other.Key}' too, but their first steps differ; sets that share an item have the same one, pieces and modifiers.");
            }

            RejectPartialSteps(set, other, item);
            RejectPartialSteps(other, set, item);
        }

        private void RejectPartialSteps(SetDefinition set, SetDefinition other, string item)
        {
            for (int i = 1; i < set.Steps.Count; i++)
            {
                if (set.Steps[i].Pieces < set.Items.Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(set), $"Set '{set.Key}' has a step of {set.Steps[i].Pieces} pieces after its first and shares '{item}' with set '{other.Key}'; such a step needs all {set.Items.Count} of its pieces.");
                }
            }
        }

        private bool IsSameStep(SetStepDefinition step, SetStepDefinition other)
        {
            bool isSame = step.Pieces == other.Pieces && step.Modifiers.Count == other.Modifiers.Count;
            for (int i = 0; isSame && i < step.Modifiers.Count; i++)
            {
                var (modifier, otherModifier) = (step.Modifiers[i], other.Modifiers[i]);
                isSame = modifier.Stat == otherModifier.Stat && modifier.Flat == otherModifier.Flat && modifier.Percent == otherModifier.Percent;
            }

            return isSame;
        }

        /// <summary>The type of the set's body armor; None for a set without one.</summary>
        private ArmorType ArmorOf(SetDefinition set, List<ItemDefinition> items)
        {
            var body = items.Find(item => item.Equipment == EquipmentType.Armor && set.Items.Contains(item.Key));
            return body != null ? body.Armor : ArmorType.None;
        }
    }
}
