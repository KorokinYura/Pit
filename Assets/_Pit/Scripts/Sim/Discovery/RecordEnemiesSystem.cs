using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Entities;

namespace Pit.Sim.Discovery
{
    /// <summary>
    /// Keeps MetEnemy: the first hit between an enemy and a character, either way round and damage over time too, lists the
    /// enemy's type, and every kill credited to the player (KillCredit) counts one. A Dummy is never met. Runs while the
    /// tick's dead enemies can still be read.
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup))]
    [UpdateAfter(typeof(KillRewardSystem))]
    [UpdateBefore(typeof(EnemyDeathSystem))]
    public partial struct RecordEnemiesSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate(SystemAPI.QueryBuilder().WithAny<HitEvent, UnitDiedEvent>().Build());
            state.RequireForUpdate<Discoveries>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            var enemies = SystemAPI.GetComponentLookup<EnemyUnit>(true);
            var dummies = SystemAPI.GetComponentLookup<Dummy>(true);
            var characters = SystemAPI.GetComponentLookup<Character>(true);
            var credit = new KillCredit(enemies, SystemAPI.GetComponentLookup<GroupMember>(true), SystemAPI.GetBufferLookup<GroupMemberEntry>(true));
            var met = new MetEnemyEditor(SystemAPI.GetSingletonEntity<Discoveries>(), SystemAPI.GetBufferLookup<MetEnemy>(true), SystemAPI.GetBufferLookup<MetEnemy>());

            foreach (var hitEvent in SystemAPI.Query<RefRO<HitEvent>>())
            {
                var hit = hitEvent.ValueRO;
                var enemy = enemies.HasComponent(hit.Target) ? hit.Target : hit.Source;
                var other = enemy == hit.Target ? hit.Source : hit.Target;
                if (enemies.HasComponent(enemy) && characters.HasComponent(other) && !dummies.HasComponent(enemy))
                {
                    met.Meet(enemies[enemy].DefinitionId);
                }
            }

            foreach (var death in SystemAPI.Query<RefRO<UnitDiedEvent>>())
            {
                if (credit.IsCredited(death.ValueRO) && !dummies.HasComponent(death.ValueRO.Victim))
                {
                    met.CountKill(enemies[death.ValueRO.Victim].DefinitionId);
                }
            }
        }
    }
}
