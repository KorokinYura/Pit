using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Crafting
{
    /// <summary>
    /// The player learns a recipe from its item, in the stash or in a living character's bag anywhere, a locked slot too: one
    /// of the slot is used up, the recipe joins LearnedRecipe for good and a RecipeLearnedEvent says so. It needs no room.
    /// Refused with nothing taken, the first that fails: a container that doesn't exist, a dead character's, a slot that no
    /// longer holds the item, an item that teaches nothing, a recipe the player knows, also since an earlier request of the
    /// tick. Requests are applied in an order derived from their content. Runs before the crafts, so a recipe is learned and
    /// crafted in one tick.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(DismantleItemSystem))]
    public partial struct LearnRecipeSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityArchetype _eventArchetype;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<LearnRecipeRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<LearnedRecipes>();
            // An event entity is created with its whole archetype: one structural change instead of three.
            Span<ComponentType> eventTypes = stackalloc ComponentType[2];
            eventTypes[0] = ComponentType.ReadWrite<RecipeLearnedEvent>();
            eventTypes[1] = ComponentType.ReadWrite<SimEvent>();
            _eventArchetype = state.EntityManager.CreateArchetype(eventTypes);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI jobs read inventories.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var learnedEntity = SystemAPI.GetSingletonEntity<LearnedRecipes>();
            var equipment = SystemAPI.GetBufferLookup<EquipmentSlot>(true);
            var stashes = SystemAPI.GetComponentLookup<SharedStash>(true);
            var members = SystemAPI.GetComponentLookup<GroupMember>(true);
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            // The checks read read-only, so a refused request leaves the change versions as they were (requests.md).
            var seen = new ItemContainers(SystemAPI.GetBufferLookup<InventorySlot>(true), equipment, stashes, members, groups);
            var containers = new ItemContainers(SystemAPI.GetBufferLookup<InventorySlot>(), equipment, stashes, members, groups);
            var known = SystemAPI.GetBufferLookup<LearnedRecipe>(true);
            var learned = SystemAPI.GetBufferLookup<LearnedRecipe>();
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                if (!seen.Exists(request.Container))
                {
                    rejections.Reject("Item container does not exist.");
                    continue;
                }

                if (seen.IsFallen(request.Container.Owner, fallen))
                {
                    rejections.Reject(ItemRefusals.DeadCharacter);
                    continue;
                }

                var stack = seen.Get(request.Container, request.Slot);
                if (stack.IsEmpty || stack.ItemId != request.ItemId)
                {
                    rejections.Reject("The slot no longer holds that item.");
                    continue;
                }

                int itemIndex = content.Value.FindItem(stack.ItemId);
                int recipeIndex = itemIndex < 0 ? -1 : content.Value.FindRecipe(content.Value.Items[itemIndex].TaughtRecipeId);
                if (recipeIndex < 0)
                {
                    rejections.Reject(CraftRefusals.TeachesNothing);
                    continue;
                }

                ref var recipe = ref content.Value.Recipes[recipeIndex];
                if (new KnownRecipeLookup(known[learnedEntity]).IsKnown(ref recipe))
                {
                    rejections.Reject(CraftRefusals.AlreadyKnown);
                    continue;
                }

                stack.Count--;
                containers.Set(request.Container, request.Slot, stack.Count > 0 ? stack : default);
                learned[learnedEntity].Add(new LearnedRecipe { RecipeId = recipe.Id });
                var message = commands.CreateEntity(_eventArchetype);
                commands.SetComponent(message, new RecipeLearnedEvent { RecipeId = recipe.Id });
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<LearnRecipeRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var owner = requests[i].Container.Owner;
                ordered[i] = new OrderedRequest { OwnerId = persistentIds.HasComponent(owner) ? persistentIds[owner].Value : 0, Request = requests[i] };
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            /// <summary>0 for the stash, which has no PersistentId, so its items are used up first.</summary>
            public ulong OwnerId;
            public LearnRecipeRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = OwnerId.CompareTo(other.OwnerId);
                if (order == 0)
                {
                    order = ((int)Request.Container.Kind).CompareTo((int)other.Request.Container.Kind);
                }

                if (order == 0)
                {
                    order = Request.Slot.CompareTo(other.Request.Slot);
                }

                return order != 0 ? order : Request.ItemId.Value.CompareTo(other.Request.ItemId.Value);
            }
        }
    }
}
