using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Lets characters go for good when DismissRule allows it: what one carries and wears goes to the stash (CarriedItems),
    /// it leaves its group, and a group left empty is destroyed, as by a move; a watched one leaves the player at the hub.
    /// Nothing is paid back: the wallet and its count of hires stay. Requests are handled by the character's PersistentId,
    /// each with the characters and the stash the ones before it left, so of the last two one stays and of two whose items
    /// don't fit together the older goes. Runs after every command that decides where a character is, so a hire, a move, a
    /// send, a recall or a rejoin of the tick comes first, and before every other command, which then finds no character.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(ReviveSystem))]
    [UpdateBefore(typeof(ObserveGroupSystem))]
    public partial struct DismissCharacterSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityQuery _characters;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<DismissCharacterRequest>().Build();
            _characters = SystemAPI.QueryBuilder().WithAll<Character>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<SharedStash>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<OpenedLocation>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI jobs read inventories.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            bool isHubOpen = new OpenedLocationLookup(SystemAPI.GetSingletonBuffer<OpenedLocation>(true)).IsHubOpen(ref content.Value);
            var observed = SystemAPI.TryGetSingleton<ObservedGroup>(out var observedGroup) ? observedGroup.Group : Entity.Null;
            var stashEntity = SystemAPI.GetSingletonEntity<SharedStash>();
            int capacity = SystemAPI.GetComponent<SharedStash>(stashEntity).Capacity;
            // The read-write ones are indexed only for a request that passed, so a refused one moves no change version.
            var seenInventories = SystemAPI.GetBufferLookup<InventorySlot>(true);
            var inventories = SystemAPI.GetBufferLookup<InventorySlot>();
            var equipment = SystemAPI.GetBufferLookup<EquipmentSlot>(true);
            var members = SystemAPI.GetComponentLookup<GroupMember>(true);
            var characters = SystemAPI.GetComponentLookup<Character>(true);
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var reentering = SystemAPI.GetComponentLookup<ReenterLocation>(true);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var leaving = new LeavingMembers(commands, SystemAPI.GetBufferLookup<GroupMemberEntry>(), observed);
            var rule = new DismissRule();

            int characterCount = _characters.CalculateEntityCount();
            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            var dismissed = new NativeHashSet<Entity>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var character = requests[i].Character;
                var facts = default(DismissFacts);
                var items = default(CarriedItems);
                var group = Entity.Null;
                if (characters.HasComponent(character) && !dismissed.Contains(character))
                {
                    group = members[character].Group;
                    facts = new DismissFacts
                    {
                        IsCharacter = true,
                        IsAway = group != Entity.Null && groups[group].Location != Entity.Null,
                        IsReentering = reentering.HasComponent(group),
                        IsDead = fallen.IsComponentEnabled(character),
                    };
                    items = new CarriedItems(seenInventories[character], equipment[character], content);
                }

                var answer = rule.Check(facts, isHubOpen, characterCount, items, new InventoryEditor(seenInventories[stashEntity], content, capacity));
                if (answer != DismissCheck.Allowed)
                {
                    rejections.Reject(rule.ReasonOf(answer));
                    continue;
                }

                items.PlaceIn(new InventoryEditor(inventories[stashEntity], content, capacity));
                if (group != Entity.Null)
                {
                    leaving.Leave(group, character);
                }

                commands.DestroyEntity(character);
                dismissed.Add(character);
                characterCount--;
            }

            requests.Dispose();
            dismissed.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>By the character's PersistentId, those naming no character first.</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<DismissCharacterRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var character = requests[i].Character;
                ordered[i] = new OrderedRequest
                {
                    CharacterId = persistentIds.HasComponent(character) ? persistentIds[character].Value : 0,
                    Character = character,
                };
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public ulong CharacterId;
            public Entity Character;

            public int CompareTo(OrderedRequest other)
            {
                return CharacterId.CompareTo(other.CharacterId);
            }
        }
    }
}
