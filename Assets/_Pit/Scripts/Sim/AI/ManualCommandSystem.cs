using System;
using Pit.Sim.Combat;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Applies the player's control requests: changes to a known control mode always (resetting the manual order), move and attack
    /// orders only for a manually controlled character of the observed group that is in a location; anything else is
    /// rejected. An accepted move order cancels the character's swing (its cooldown stays spent); an attack order or a
    /// mode change does not. Mode changes are applied before orders, so both can arrive in the same tick. Each kind is handled in
    /// character PersistentId order, then by its content, so when one character gets several requests of a kind in one
    /// tick, the last of them in that order is what stays; entity indices never decide it.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(ObserveGroupSystem))]
    public partial struct ManualCommandSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityQuery _modeRequests;
        private EntityQuery _moveRequests;
        private EntityQuery _attackRequests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder()
                .WithAny<SetControlModeRequest, ManualMoveRequest, ManualAttackRequest>()
                .Build();
            _modeRequests = SystemAPI.QueryBuilder().WithAll<SetControlModeRequest>().Build();
            _moveRequests = SystemAPI.QueryBuilder().WithAll<ManualMoveRequest>().Build();
            _attackRequests = SystemAPI.QueryBuilder().WithAll<ManualAttackRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ObservedGroup>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var observedGroup = SystemAPI.GetSingleton<ObservedGroup>().Group;

            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager);
            var modes = _modeRequests.ToComponentDataArray<SetControlModeRequest>(Allocator.Temp);
            var keys = new NativeList<OrderKey>(modes.Length, Allocator.Temp);
            for (int i = 0; i < modes.Length; i++)
            {
                keys.Add(new OrderKey(modes[i].Character, (ulong)modes[i].Mode, default, i, persistentIds));
            }

            keys.Sort();
            for (int k = 0; k < keys.Length; k++)
            {
                var request = modes[keys[k].Index];
                if (!SystemAPI.HasComponent<Control>(request.Character))
                {
                    rejections.Reject("Character does not exist.");
                    continue;
                }

                // Every value of the ControlMode enum: a new mode must be added here, or it is rejected.
                if (request.Mode != ControlMode.Auto && request.Mode != ControlMode.Manual)
                {
                    rejections.Reject("Unknown control mode.");
                    continue;
                }

                SystemAPI.SetComponent(request.Character, new Control { Mode = request.Mode });
                if (SystemAPI.HasComponent<ManualOrder>(request.Character))
                {
                    SystemAPI.SetComponent(request.Character, new ManualOrder());
                }
            }

            var moves = _moveRequests.ToComponentDataArray<ManualMoveRequest>(Allocator.Temp);
            keys.Clear();
            for (int i = 0; i < moves.Length; i++)
            {
                keys.Add(new OrderKey(moves[i].Character, 0, moves[i].Position, i, persistentIds));
            }

            keys.Sort();
            for (int k = 0; k < keys.Length; k++)
            {
                var request = moves[keys[k].Index];
                if (!CanTakeOrders(ref state, request.Character, observedGroup, ref rejections))
                {
                    continue;
                }

                SystemAPI.SetComponent(request.Character, new ManualOrder { Kind = ManualOrderKind.Move, Position = request.Position });
                SystemAPI.SetComponentEnabled<Swing>(request.Character, false);
            }

            var attacks = _attackRequests.ToComponentDataArray<ManualAttackRequest>(Allocator.Temp);
            keys.Clear();
            for (int i = 0; i < attacks.Length; i++)
            {
                ulong targetId = persistentIds.HasComponent(attacks[i].Target) ? persistentIds[attacks[i].Target].Value : 0;
                keys.Add(new OrderKey(attacks[i].Character, targetId, default, i, persistentIds));
            }

            keys.Sort();
            for (int k = 0; k < keys.Length; k++)
            {
                var request = attacks[keys[k].Index];
                if (!CanTakeOrders(ref state, request.Character, observedGroup, ref rejections))
                {
                    continue;
                }

                if (!IsLivingEnemyOf(ref state, living, request.Character, request.Target))
                {
                    rejections.Reject("Target is not a living enemy in the character's location.");
                    continue;
                }

                SystemAPI.SetComponent(request.Character, new ManualOrder { Kind = ManualOrderKind.Attack, Target = request.Target });
            }

            modes.Dispose();
            moves.Dispose();
            attacks.Dispose();
            keys.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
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

        private bool IsLivingEnemyOf(ref SystemState state, in LivingUnits living, Entity character, Entity target)
        {
            return living.IsAliveInLocationOf(target, character)
                && SystemAPI.GetComponent<Team>(target).Value != SystemAPI.GetComponent<Team>(character).Value;
        }

        /// <summary>
        /// Sort key of a control request: the character's PersistentId, then the request's content (mode, target id,
        /// position). Equal keys mean identical requests.
        /// </summary>
        private struct OrderKey : IComparable<OrderKey>
        {
            public ulong CharacterId;
            public ulong Detail;
            public float2 Position;
            public int Index;

            public OrderKey(Entity character, ulong detail, float2 position, int index, ComponentLookup<PersistentId> persistentIds)
            {
                CharacterId = persistentIds.HasComponent(character) ? persistentIds[character].Value : 0;
                Detail = detail;
                Position = position;
                Index = index;
            }

            public int CompareTo(OrderKey other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                if (order == 0)
                {
                    order = Detail.CompareTo(other.Detail);
                }

                if (order == 0)
                {
                    order = Position.x.CompareTo(other.Position.x);
                }

                return order != 0 ? order : Position.y.CompareTo(other.Position.y);
            }
        }
    }
}
