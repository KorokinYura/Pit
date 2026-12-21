using Pit.Sim.Content;
using Pit.Sim.Stats;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Test content plus the shipped cloth set's stand-in (Plan 06 M2): the robe gloves and boots beside the test content's
    /// hood and armor, and cloth_set of the four, 2 pieces Defense +1, 4 pieces MagicDefense +1 and MaxHp +10.
    /// </summary>
    public sealed class ClothSetContent
    {
        public const string Set = "cloth_set";

        public ContentDefinitions Create()
        {
            return Add(new TestContent().Create());
        }

        /// <summary>Adds the gloves, the boots and the set to content that has the test content's cloth hood and armor.</summary>
        public ContentDefinitions Add(ContentDefinitions content)
        {
            foreach (var (key, type) in new[] { ("cloth_gloves", EquipmentType.Gloves), ("cloth_boots", EquipmentType.Boots) })
            {
                content.Items.Add(new ItemDefinition
                {
                    Key = key, Kind = ItemKind.Equipment, MaxStack = 1, Equipment = type, Armor = ArmorType.Robe, Price = 200,
                    Modifiers = { new StatModifier { Stat = StatType.Defense, Flat = 1 } },
                });
            }

            content.Sets.Add(new SetDefinition
            {
                Key = Set,
                Items = { "cloth_hood", "cloth_armor", "cloth_gloves", "cloth_boots" },
                Steps =
                {
                    new SetStepDefinition { Pieces = 2, Modifiers = { new StatModifier { Stat = StatType.Defense, Flat = 1 } } },
                    new SetStepDefinition { Pieces = 4, Modifiers = { new StatModifier { Stat = StatType.MagicDefense, Flat = 1 }, new StatModifier { Stat = StatType.MaxHp, Flat = 10 } } },
                },
            });
            return content;
        }
    }
}
