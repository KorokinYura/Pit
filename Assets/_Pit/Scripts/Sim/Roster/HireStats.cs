using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Stats;
using Unity.Collections;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// The stats a new hire of a class will have, before anyone is hired: level 1, in its starting gear, as
    /// CharacterFactory makes it, by the rules that count a character's (PermanentStats, StatRules).
    /// </summary>
    public readonly struct HireStats
    {
        public readonly StatBlock Final;
        /// <summary>The six base stats after the gear.</summary>
        public readonly BaseStatBlock BaseStats;

        public HireStats(ref ClassBlob characterClass, ref ContentBlob content, in LevelingRules leveling, in StatRules rules)
        {
            var equipment = new NativeArray<EquipmentSlot>(default(EquipmentLayout).Count, Allocator.Temp);
            default(StartingGear).Wear(ref characterClass, equipment);

            // Fresh gear has no enhancement, and a passive a class starts with has no modifiers (the content builder refuses one).
            var modifiers = new NativeList<StatModifier>(Allocator.Temp);
            var weapons = default(PermanentStats).Collect(equipment, default, default, ref content, modifiers, out _);
            var baseStats = leveling.CalculateBaseStats(characterClass.BaseStats, characterClass.GrowthPerLevel, 1);
            Final = rules.CalculateFinalStats(baseStats, characterClass.CharacterStats, weapons, 1, modifiers.AsArray());
            BaseStats = rules.CalculateCharacterStats(characterClass.CharacterStats, modifiers.AsArray());
        }
    }
}
