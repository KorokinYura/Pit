using System;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Applies the player's control requests: changes to a known control mode always (resetting the manual order and a
    /// waiting hand use), skill-bar slots used by hand and move and attack orders only for a manually controlled character
    /// of the observed group that is in a location; anything else is rejected. An accepted move order cancels the
    /// character's swing (its cooldown stays spent); an attack order or a mode change does not. A slot use is kept in
    /// the ManualOrder beside the move or attack order until CharacterDecisionSystem uses it: in the same tick, or when
    /// the character's swing is over. Mode changes are applied first, then slot uses, then orders, so all can arrive in
    /// the same tick. Each kind is handled in character PersistentId order, then by its content, so entity indices never
    /// decide anything: of several mode changes or orders of a kind for one character in one tick the last in that order
    /// stays, of several slot uses the first (ApplySlotUses).
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(ObserveGroupSystem))]
    public partial struct ManualCommandSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityQuery _modeRequests;
        private EntityQuery _useRequests;
        private EntityQuery _moveRequests;
        private EntityQuery _attackRequests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder()
                .WithAny<SetControlModeRequest, UseSkillBarSlotRequest, ManualMoveRequest, ManualAttackRequest>()
                .Build();
            _modeRequests = SystemAPI.QueryBuilder().WithAll<SetControlModeRequest>().Build();
            _useRequests = SystemAPI.QueryBuilder().WithAll<UseSkillBarSlotRequest>().Build();
            _moveRequests = SystemAPI.QueryBuilder().WithAll<ManualMoveRequest>().Build();
            _attackRequests = SystemAPI.QueryBuilder().WithAll<ManualAttackRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ObservedGroup>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<SimClock>();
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

            ApplySlotUses(ref state, observedGroup, persistentIds, ref rejections);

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

                SetOrder(ref state, request.Character, ManualOrderKind.Move, request.Position, Entity.Null);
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

                SetOrder(ref state, request.Character, ManualOrderKind.Attack, default, request.Target);
            }

            modes.Dispose();
            moves.Dispose();
            attacks.Dispose();
            keys.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// Skill-bar slots used by hand, by character PersistentId, then slot. An accepted use replaces one waiting from an
        /// earlier tick and keeps the move or attack order; whether it has a target is asked when it is used
        /// (CharacterDecisionSystem). One that isn't ready is refused: nothing waits for a cooldown. A repeat of the same
        /// request in one tick (a double click) counts once, silently; a second use by the same character in one tick is
        /// refused.
        /// </summary>
        private void ApplySlotUses(ref SystemState state, Entity observedGroup, ComponentLookup<PersistentId> persistentIds, ref CommandRejections rejections)
        {
            if (_useRequests.IsEmpty)
            {
                return;
            }

            // Main-thread buffer reads.
            state.CompleteDependency();
            var skillBars = SystemAPI.GetBufferLookup<SkillBarSlot>(true);
            var inventories = SystemAPI.GetBufferLookup<InventorySlot>(true);
            var cooldowns = SystemAPI.GetBufferLookup<SkillCooldown>(true);
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var requests = _useRequests.ToComponentDataArray<UseSkillBarSlotRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedUse>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                ulong characterId = persistentIds.HasComponent(requests[i].Character) ? persistentIds[requests[i].Character].Value : 0;
                ordered[i] = new OrderedUse { CharacterId = characterId, Request = requests[i] };
            }

            ordered.Sort();
            var user = Entity.Null;
            for (int i = 0; i < ordered.Length; i++)
            {
                var request = ordered[i].Request;
                if (i > 0 && ordered[i].CompareTo(ordered[i - 1]) == 0)
                {
                    continue;
                }

                if (SystemAPI.HasComponent<Fallen>(request.Character) && SystemAPI.IsComponentEnabled<Fallen>(request.Character))
                {
                    rejections.Reject("Character is dead.");
                    continue;
                }

                if (!CanTakeOrders(ref state, request.Character, observedGroup, ref rejections)
                    || !IsSlotUsable(request, skillBars[request.Character], new InventoryEditor(inventories[request.Character], content), ref rejections))
                {
                    continue;
                }

                if (!IsReady(request, new SkillCooldownEditor(cooldowns[request.Character]), tick, content))
                {
                    rejections.Reject("Not ready yet.");
                    continue;
                }

                if (request.Character == user)
                {
                    rejections.Reject("Already using a slot.");
                    continue;
                }

                user = request.Character;
                var order = SystemAPI.GetComponent<ManualOrder>(user);
                order.UseSkillId = request.SkillId;
                order.UseItemId = request.ItemId;
                SystemAPI.SetComponent(user, order);
            }

            requests.Dispose();
            ordered.Dispose();
        }

        /// <summary>Whether the slot still holds what the player saw there, and it is a skill or an item the inventory holds.</summary>
        private bool IsSlotUsable(in UseSkillBarSlotRequest request, DynamicBuffer<SkillBarSlot> bar, InventoryEditor inventory, ref CommandRejections rejections)
        {
            if (request.Slot < 0 || request.Slot >= bar.Length || bar[request.Slot].SkillId != request.SkillId || bar[request.Slot].ItemId != request.ItemId)
            {
                rejections.Reject("The skill bar changed.");
                return false;
            }

            if (request.SkillId.IsNone && request.ItemId.IsNone)
            {
                rejections.Reject("The skill bar slot is empty.");
                return false;
            }

            if (!request.ItemId.IsNone && inventory.CountOf(request.ItemId) <= 0)
            {
                rejections.Reject("None left.");
                return false;
            }

            return true;
        }

        /// <summary>Whether the skill, or the item's use skill, is ready; one removed from content is refused when it is used.</summary>
        private bool IsReady(in UseSkillBarSlotRequest request, SkillCooldownEditor cooldowns, uint tick, BlobAssetReference<ContentBlob> content)
        {
            return cooldowns.IsReady(content.Value.UsedSkill(request.SkillId, request.ItemId), tick);
        }

        /// <summary>Replaces the character's move or attack order; a waiting hand use goes on waiting.</summary>
        private void SetOrder(ref SystemState state, Entity character, ManualOrderKind kind, float2 position, Entity target)
        {
            var order = SystemAPI.GetComponent<ManualOrder>(character);
            order.Kind = kind;
            order.Position = position;
            order.Target = target;
            SystemAPI.SetComponent(character, order);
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

        /// <summary>A slot use in handling order: by its character's PersistentId, slot, then content. Equal ones are the same use asked for twice.</summary>
        private struct OrderedUse : IComparable<OrderedUse>
        {
            public ulong CharacterId;
            public UseSkillBarSlotRequest Request;

            public int CompareTo(OrderedUse other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                if (order == 0)
                {
                    order = Request.Slot.CompareTo(other.Request.Slot);
                }

                if (order == 0)
                {
                    order = Request.SkillId.Value.CompareTo(other.Request.SkillId.Value);
                }

                return order != 0 ? order : Request.ItemId.Value.CompareTo(other.Request.ItemId.Value);
            }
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
