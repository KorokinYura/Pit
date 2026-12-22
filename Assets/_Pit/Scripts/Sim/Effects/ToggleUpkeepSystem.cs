using System;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// Keeps the switched-on toggles of living units working, each unit's in the order they were switched on. For each one,
    /// every tick, in this order:
    /// Awake or asleep: it is awake when its weapon requirements are met; if it slept, also only when the mana is back at
    /// RegenRules.ToggleWakePercent of the maximum; and if it has no effect yet (just switched on, arrived or waking), only
    /// when the mana covers its drain on top of the next one of every earlier toggle that works, which pays first: a unit
    /// without mana gets no effect from a switch, and two toggles don't both start on one drain's mana. One that works is asked
    /// for mana only at the drain: it works out the second it paid for.
    /// The drain: on EffectTickSystem's once-a-second tick an awake one takes its level's ManaDrain, in the very tick it was
    /// switched on or woke if that is one; without the whole drain it takes nothing and is asleep.
    /// The effect: awake, it requests its effect when the unit lacks it or holds it at a lower level (the skill was raised),
    /// and the effect lands in this tick; asleep, it loses the effect here with its modifiers. So an arrival and Rejoin need
    /// no code of their own.
    /// It runs after the tick's skill uses took their mana, so a use is never refused for a drain of its own tick, and before
    /// the regeneration. A mana potion's mana comes later in the tick (RestoreManaSystem), so it wakes a toggle on the next
    /// one. It writes only what changes: a toggle that works on writes only its drain.
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup))]
    [UpdateAfter(typeof(SkillImpactSystem))]
    [UpdateBefore(typeof(EffectTickSystem))]
    public partial struct ToggleUpkeepSystem : ISystem
    {
        private EntityArchetype _requestArchetype;
        private SkillUsability _usability;
        private SkillLevels _levels;
        private HeldEffects _effects;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            // An effect request is created with its archetype: one structural change instead of two.
            Span<ComponentType> request = stackalloc ComponentType[] { ComponentType.ReadWrite<ApplyEffectRequest>() };
            _requestArchetype = state.EntityManager.CreateArchetype(request);
            _usability = new SkillUsability(ref state);
            _levels = new SkillLevels(ref state);
            _effects = new HeldEffects(ref state);
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<RegenRules>();
            state.RequireForUpdate<EffectRules>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread writes of mana, effects and modifiers, which the stat recalculation job uses.
            state.CompleteDependency();
            _usability.Update(ref state);
            _levels.Update(ref state);
            _effects.Update(ref state);
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            int ticksPerSecond = SystemAPI.GetSingleton<SimConfig>().TicksPerSecond;
            bool isSecondTick = SystemAPI.GetSingleton<EffectRules>().IsSecondTick(tick, ticksPerSecond);
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var rules = SystemAPI.GetSingleton<RegenRules>();
            // Read through the read-only lookup; the read-write one is indexed only for a toggle that falls asleep or wakes.
            var seenToggles = SystemAPI.GetBufferLookup<ActiveToggle>(true);
            var toggles = SystemAPI.GetBufferLookup<ActiveToggle>();
            var commands = new EntityCommandBuffer(Allocator.Temp);

            // Mana read-only here and set below: a RefRW would mark every chunk as changed.
            foreach (var (mana, finalStats, character) in SystemAPI.Query<RefRO<Mana>, RefRO<FinalStats>>()
                         .WithAll<ActiveToggle>()
                         .WithDisabled<Dead>()
                         .WithEntityAccess())
            {
                var switchedOn = seenToggles[character];
                if (switchedOn.IsEmpty)
                {
                    continue;
                }

                // A copy: the RefRO reads the component in place, so the write below would change it too.
                var oldMana = mana.ValueRO;
                var newMana = oldMana;
                int maxMana = finalStats.ValueRO.Value.MaxMana;
                // The next drains of the earlier toggles that work; 0 in a drain's tick, when they have just paid.
                long owed = 0;
                for (int i = 0; i < switchedOn.Length; i++)
                {
                    var toggle = switchedOn[i];
                    int skillIndex = content.Value.FindSkill(toggle.SkillId);
                    if (skillIndex < 0)
                    {
                        continue;
                    }

                    ref var skill = ref content.Value.Skills[skillIndex];
                    int level = _levels.LevelOf(character, ref skill);
                    int heldLevel = _effects.LevelOf(character, skill.EffectId);
                    int drain = skill.AtLevel(level).ManaDrain;
                    bool isAwake = _usability.AreRequirementsMet(character, ref skill, content)
                        && (!toggle.IsAsleep || rules.CanWakeToggle(newMana, maxMana))
                        && (heldLevel > 0 || rules.CanPayDrain(newMana, owed + drain));
                    if (isAwake && isSecondTick)
                    {
                        isAwake = rules.TryDrain(ref newMana, drain, maxMana);
                    }

                    owed += isAwake && !isSecondTick ? drain : 0;
                    if (isAwake == toggle.IsAsleep)
                    {
                        var written = toggles[character];
                        written[i] = new ActiveToggle { SkillId = toggle.SkillId, IsAsleep = !isAwake };
                    }

                    if (!isAwake)
                    {
                        _effects.Remove(character, skill.EffectId);
                    }
                    else if (heldLevel < level)
                    {
                        var request = commands.CreateEntity(_requestArchetype);
                        commands.SetComponent(request, new ApplyEffectRequest
                        {
                            Target = character,
                            Source = character,
                            EffectId = skill.EffectId,
                            ChancePermille = skill.EffectChancePermille,
                            Level = level,
                            PowerPercent = skill.AtLevel(level).EffectPowerPercent,
                        });
                    }
                }

                if (newMana.Current != oldMana.Current || newMana.Fraction != oldMana.Fraction)
                {
                    SystemAPI.SetComponent(character, newMana);
                }
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
