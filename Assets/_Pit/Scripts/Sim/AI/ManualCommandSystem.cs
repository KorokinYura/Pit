using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Applies the player's control requests: control mode changes always (resetting the manual order), move and attack
    /// orders only for a manually controlled character of the observed group that is in a location; anything else is
    /// rejected. Mode changes are applied before orders, so both can arrive in the same tick.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(ObserveGroupSystem))]
    public partial struct ManualCommandSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder()
                .WithAny<SetControlModeRequest, ManualMoveRequest, ManualAttackRequest>()
                .Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ObservedGroup>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var observedGroup = SystemAPI.GetSingleton<ObservedGroup>().Group;

            foreach (var (request, requestEntity) in SystemAPI.Query<RefRO<SetControlModeRequest>>().WithEntityAccess())
            {
                commands.DestroyEntity(requestEntity);
                var character = request.ValueRO.Character;
                if (!SystemAPI.HasComponent<Control>(character))
                {
                    rejections.Reject("Character does not exist.");
                    continue;
                }

                SystemAPI.SetComponent(character, new Control { Mode = request.ValueRO.Mode });
                if (SystemAPI.HasComponent<ManualOrder>(character))
                {
                    SystemAPI.SetComponent(character, new ManualOrder());
                }
            }

            foreach (var (request, requestEntity) in SystemAPI.Query<RefRO<ManualMoveRequest>>().WithEntityAccess())
            {
                commands.DestroyEntity(requestEntity);
                var character = request.ValueRO.Character;
                if (!CanTakeOrders(ref state, character, observedGroup, ref rejections))
                {
                    continue;
                }

                SystemAPI.SetComponent(character, new ManualOrder { Kind = ManualOrderKind.Move, Position = request.ValueRO.Position });
            }

            foreach (var (request, requestEntity) in SystemAPI.Query<RefRO<ManualAttackRequest>>().WithEntityAccess())
            {
                commands.DestroyEntity(requestEntity);
                var character = request.ValueRO.Character;
                if (!CanTakeOrders(ref state, character, observedGroup, ref rejections))
                {
                    continue;
                }

                var target = request.ValueRO.Target;
                if (!IsLivingEnemyOf(ref state, character, target))
                {
                    rejections.Reject("Target is not a living enemy in the character's location.");
                    continue;
                }

                SystemAPI.SetComponent(character, new ManualOrder { Kind = ManualOrderKind.Attack, Target = target });
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private bool CanTakeOrders(ref SystemState state, Entity character, Entity observedGroup, ref CommandRejections rejections)
        {
            // ManualOrder exists only while the character is a unit in a location.
            if (!SystemAPI.HasComponent<ManualOrder>(character))
            {
                rejections.Reject("Character is not in a location.");
                return false;
            }

            if (SystemAPI.GetComponent<Control>(character).Mode != ControlMode.Manual)
            {
                rejections.Reject("Character is not under manual control.");
                return false;
            }

            if (observedGroup == Entity.Null || SystemAPI.GetComponent<GroupMember>(character).Group != observedGroup)
            {
                rejections.Reject("Character's group is not observed.");
                return false;
            }

            return true;
        }

        private bool IsLivingEnemyOf(ref SystemState state, Entity character, Entity target)
        {
            if (!SystemAPI.HasComponent<Team>(target) || SystemAPI.IsComponentEnabled<Dead>(target)
                || SystemAPI.GetComponent<Team>(target).Value == SystemAPI.GetComponent<Team>(character).Value)
            {
                return false;
            }

            var entities = state.EntityManager;
            return entities.GetSharedComponent<LocationId>(target).Index == entities.GetSharedComponent<LocationId>(character).Index;
        }
    }
}
