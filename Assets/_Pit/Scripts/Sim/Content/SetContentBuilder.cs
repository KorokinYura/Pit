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
        /// The set of each set item, by item id. A set lists two or more known items, each once, and each a helmet, an armor,
        /// gloves or boots (set bonuses exist only on armor pieces, Yura 2026-12-21); an item belongs to at most one set. An
        /// unknown item is a KeyNotFoundException, the rest ArgumentOutOfRangeException, each naming the set and the item.
        /// </summary>
        public Dictionary<ContentId, ContentId> CollectSetPieces(List<SetDefinition> sets, List<ItemDefinition> items, KnownIds ids)
        {
            var fit = default(EquipmentFit);
            var setOfItem = new Dictionary<ContentId, ContentId>();
            var keyOfSet = new Dictionary<ContentId, string>();
            foreach (var set in sets)
            {
                var setId = new ContentId(set.Key);
                keyOfSet[setId] = set.Key;
                if (set.Items.Count < 2)
                {
                    throw new ArgumentOutOfRangeException(nameof(sets), $"Set '{set.Key}' lists {set.Items.Count} items; a set needs two or more.");
                }

                var listed = new HashSet<ContentId>();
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

                    if (setOfItem.TryGetValue(itemId, out var otherSet))
                    {
                        throw new ArgumentOutOfRangeException(nameof(sets), $"Set '{set.Key}' lists '{key}', which is in set '{keyOfSet[otherSet]}' too; an item belongs to at most one set.");
                    }

                    setOfItem.Add(itemId, setId);
                }
            }

            return setOfItem;
        }

        /// <summary>
        /// The sets by id, their items in content order (already checked by <see cref="CollectSetPieces"/>). A set needs steps,
        /// each of 1 to its item count pieces, in ascending order (no two steps for one count), and each with a modifier;
        /// a step can't need more pieces than can be worn at once, one an equipment slot (two helmets count once). The
        /// modifiers are tagged with the set only, so they are rebuilt with the other permanent ones.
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
                var itemIds = builder.Allocate(ref entry.ItemIds, definition.Items.Count);
                // Each set item is an armor piece, and each armor piece type has one slot.
                var slots = new HashSet<EquipmentType>();
                for (int n = 0; n < definition.Items.Count; n++)
                {
                    itemIds[n] = new ContentId(definition.Items[n]);
                    slots.Add(items.Find(item => item.Key == definition.Items[n]).Equipment);
                }

                entry.MostWorn = slots.Count;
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
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Set '{definition.Key}' has a step of {step.Pieces} pieces after one of {previous}; steps need 1 to {definition.Items.Count} pieces, in ascending order.");
                    }

                    if (step.Pieces > entry.MostWorn)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Set '{definition.Key}' has a step of {step.Pieces} pieces; its items fill {entry.MostWorn} equipment slots, so at most {entry.MostWorn} can be worn at once.");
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
    }
}
