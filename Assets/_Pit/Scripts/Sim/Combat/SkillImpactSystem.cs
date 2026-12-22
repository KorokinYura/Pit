using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Lands every due swing (enabled Swing with ImpactTick at or before this tick) of a living unit, by PersistentId:
    /// collects the skill's targets again with the same rules SkillExecutionSystem checked at the start (alive in the
    /// user's location, on the side the skill wants, in range; a Group skill reaches the members alive in the location)
    /// and requests damage, heals, mana restores and effects for each, then disables the Swing. A target that died, left or
    /// walked out of range meanwhile takes nothing; the cooldown stays spent. Damage, crits and heals use the user's stats
    /// now, at the impact, a mana restore its target's maximum; a crit is rolled per damaged target with the user's crit
    /// stats for the attack (the basic attack pair for its basic attack, else the pair of the skill's Kind). The level's
    /// values are the swing's (Swing.Level, fixed at its start), so a raise mid-swing changes nothing until the next swing. A
    /// swing of a dead or removed unit never lands: Dead units are skipped and Swing leaves with the unit.
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup))]
    [UpdateAfter(typeof(SkillExecutionSystem))]
    [UpdateBefore(typeof(EffectTickSystem))]
    public partial struct SkillImpactSystem : ISystem
    {
        private EntityQuery _swingers;
        private ComponentLookup<PersistentId> _persistentIds;
        private ComponentLookup<FinalStats> _finalStats;
        private ComponentLookup<Swing> _swings;
        private SkillHits _hits;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _swingers = SystemAPI.QueryBuilder()
                .WithAll<PersistentId, Team, LocalTransform, BodyRadius, FinalStats, LocationId>()
                .WithAllRW<Swing>()
                .WithDisabled<Dead>()
                .Build();
            state.RequireForUpdate(_swingers);
            state.RequireForUpdate<CombatRules>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<SimRandom>();

            _persistentIds = state.GetComponentLookup<PersistentId>(true);
            _finalStats = state.GetComponentLookup<FinalStats>(true);
            _swings = state.GetComponentLookup<Swing>();
            _hits = new SkillHits(ref state);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread reads of stats and bodies; the previous tick's stat recalculation job must be done.
            state.CompleteDependency();
            _persistentIds.Update(ref state);
            _finalStats.Update(ref state);
            _swings.Update(ref state);
            _hits.Update(ref state);

            var rules = SystemAPI.GetSingleton<CombatRules>();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            ref var random = ref SystemAPI.GetSingletonRW<SimRandom>().ValueRW;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var targets = new NativeList<Entity>(8, Allocator.Temp);

            // Only the due swings are sorted: most swinging units are still before their impact.
            var swingers = _swingers.ToEntityArray(Allocator.Temp);
            var due = new NativeList<Entity>(swingers.Length, Allocator.Temp);
            for (int i = 0; i < swingers.Length; i++)
            {
                if (_swings[swingers[i]].ImpactTick <= tick)
                {
                    due.Add(swingers[i]);
                }
            }

            due.Sort(new PersistentIdComparer(_persistentIds));
            for (int i = 0; i < due.Length; i++)
            {
                var user = due[i];
                Land(user, _swings[user], content, rules, ref random, ref targets, ref commands);
                _swings.SetComponentEnabled(user, false);
            }

            swingers.Dispose();
            due.Dispose();
            targets.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private void Land(Entity user, in Swing swing, BlobAssetReference<ContentBlob> content, in CombatRules rules, ref SimRandom random, ref NativeList<Entity> targets, ref EntityCommandBuffer commands)
        {
            int skillIndex = content.Value.FindSkill(swing.SkillId);
            if (skillIndex < 0)
            {
                return;
            }

            ref var skill = ref content.Value.Skills[skillIndex];
            if (_hits.CollectTargets(user, swing.Target, ref skill, ref targets) != SkillUseResult.Used)
            {
                return;
            }

            var userStats = _finalStats[user].Value;
            var crit = rules.CritOf(userStats, _hits.IsBasicAttack(user, skill.Id, content), skill.Kind);
            ref var level = ref skill.AtLevel(swing.Level);
            for (int i = 0; i < targets.Length; i++)
            {
                _hits.Request(user, targets[i], ref skill, ref level, swing.Level, userStats, crit, rules, ref random, ref commands);
            }
        }
    }
}
