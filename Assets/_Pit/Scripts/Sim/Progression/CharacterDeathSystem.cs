using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.Progression
{
    /// <summary>
    /// Turns dead characters into fallen members: they stop being units and lose effect modifiers, and their final stats
    /// are recalculated at once, so they can be sent or rejoin on the next tick with their real full health. Their toggles stay
    /// as they were, on, and asleep if they slept (ActiveToggle): how one raised by a skill goes on depends on it. Each stays
    /// in its group as fallen (Fallen, with this tick), its body lying where it died (FallenMembers.Fall), whether or not
    /// another member is still alive: a group whose last living member dies stays in its location, every member lying there,
    /// until Rejoin, a resurrection or Recall (Yura, 2026-12-08). Level, experience and inventory are kept.
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup))]
    [UpdateAfter(typeof(EnemyDeathSystem))]
    public partial struct CharacterDeathSystem : ISystem
    {
        private EntityQuery _deadCharacters;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _deadCharacters = SystemAPI.QueryBuilder().WithAll<Character, GroupMember, Dead, StatModifier, LocalTransform, LocationId>().Build();
            state.RequireForUpdate(_deadCharacters);
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<StatRules>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (_deadCharacters.IsEmpty)
            {
                return;
            }

            // Main-thread buffer and stats writes; the stat recalculation job uses both.
            state.CompleteDependency();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var rules = SystemAPI.GetSingleton<StatRules>();
            var groupMembers = SystemAPI.GetComponentLookup<GroupMember>(true);
            var groupEntries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var baseStats = SystemAPI.GetComponentLookup<BaseStats>(true);
            var classStats = SystemAPI.GetComponentLookup<CharacterStats>(true);
            var weapons = SystemAPI.GetComponentLookup<HeldWeapons>(true);
            var sheets = SystemAPI.GetComponentLookup<Character>(true);
            var finalStats = SystemAPI.GetComponentLookup<FinalStats>();
            var modifiers = SystemAPI.GetBufferLookup<StatModifier>();
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var units = new UnitFactory(commands);
            var fallenMembers = new FallenMembers(commands, fallen);

            var characters = _deadCharacters.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < characters.Length; i++)
            {
                var character = characters[i];
                // Where it died, read before its unit components go.
                var position = transforms[character].Position.xy;
                int locationIndex = state.EntityManager.GetSharedComponent<LocationId>(character).Index;
                units.RemoveUnitComponents(character);
                var characterModifiers = modifiers[character];
                new StatModifierEditor(characterModifiers).RemoveEffectModifiers();
                finalStats[character] = new FinalStats { Value = rules.CalculateFinalStats(baseStats[character].Value, classStats[character].Value, weapons[character], sheets[character].Level, characterModifiers) };

                if (groupEntries.HasBuffer(groupMembers[character].Group))
                {
                    fallenMembers.Fall(character, tick, locationIndex, position);
                }
            }

            characters.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
