#nullable enable
using System;
using System.Collections.Generic;
using Pit.Sim.Items;
using Pit.Sim.Stats;

namespace Pit.Sim.Content
{
    /// <summary>
    /// The bake checks of the two stats a shield blocks with, for every list of modifiers the content has. Both are numbers of
    /// points: chances add up in points, and a BlockDefense grows with the percents of Defense (StatRules).
    /// </summary>
    internal sealed class BlockContentChecks
    {
        /// <summary>
        /// A shield needs a flat BlockChance and a flat BlockDefense above 0 and has no Defense, its enhancement neither: its defense
        /// counts only on a hit it blocks. Any other item may raise the chance alone.
        /// </summary>
        public void RejectBadItem(ItemDefinition definition)
        {
            if (definition.Equipment != EquipmentType.Shield)
            {
                RejectBadModifiers(definition.Modifiers, $"Item '{definition.Key}'");
                RejectBadModifiers(definition.EnhancementModifiers, $"Item '{definition.Key}'");
                return;
            }

            RejectPercents(definition.Modifiers, $"Shield '{definition.Key}'");
            RejectPercents(definition.EnhancementModifiers, $"Shield '{definition.Key}'");
            int chance = FlatOf(definition.Modifiers, StatType.BlockChance);
            int defense = FlatOf(definition.Modifiers, StatType.BlockDefense);
            if (chance < 1 || defense < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Shield '{definition.Key}' needs a flat BlockChance ({chance}) and a flat BlockDefense ({defense}) among its Modifiers, each above 0.");
            }

            if (Has(definition.Modifiers, StatType.Defense) || Has(definition.EnhancementModifiers, StatType.Defense))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Shield '{definition.Key}' has Defense among its Modifiers or EnhancementModifiers; a shield's defense counts only on a hit it blocks, so it is its BlockDefense.");
            }
        }

        /// <summary>Modifiers of anything but a shield: no BlockDefense, since only a held shield blocks, and no percent of BlockChance.</summary>
        /// <param name="owner">What has them and its key, for the message.</param>
        public void RejectBadModifiers(List<StatModifier> modifiers, string owner)
        {
            RejectPercents(modifiers, owner);
            if (Has(modifiers, StatType.BlockDefense))
            {
                throw new ArgumentOutOfRangeException(nameof(modifiers), $"{owner} changes BlockDefense; only a shield has it, so that nobody blocks without one.");
            }
        }

        private void RejectPercents(List<StatModifier> modifiers, string owner)
        {
            int index = modifiers.FindIndex(modifier => modifier.Percent != 0 && (modifier.Stat == StatType.BlockChance || modifier.Stat == StatType.BlockDefense));
            if (index >= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(modifiers), $"{owner} changes {modifiers[index].Stat} by {modifiers[index].Percent}%; it is changed by a flat number alone.");
            }
        }

        private bool Has(List<StatModifier> modifiers, StatType stat)
        {
            return modifiers.Exists(modifier => modifier.Stat == stat);
        }

        private int FlatOf(List<StatModifier> modifiers, StatType stat)
        {
            int flat = 0;
            foreach (var modifier in modifiers)
            {
                flat += modifier.Stat == stat ? modifier.Flat : 0;
            }

            return flat;
        }
    }
}
