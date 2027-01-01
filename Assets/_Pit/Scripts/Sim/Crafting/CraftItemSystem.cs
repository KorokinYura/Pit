using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Crafting
{
    /// <summary>
    /// Crafts and refines with the shared stash only, so it works anytime: a request takes Count * Times of every
    /// ingredient from the stash's plain stacks and adds ResultCount * Times of the result there (fresh items, each
    /// equipment piece in its own slot). An unknown recipe, one that isn't learned (KnownRecipeLookup), Times below 1, a
    /// total that doesn't fit an int, or a stash short of any ingredient, or without room for the whole result once the
    /// ingredients are gone, is rejected with CraftRefusals' words and nothing is taken. Each run request emits an
    /// ItemCraftedEvent, so the UI can tell a craft from other stash changes. Requests are applied in recipe order, then by
    /// Times.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(LearnRecipeSystem))]
    public partial struct CraftItemSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityArchetype _eventArchetype;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<CraftItemRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<SharedStash>();
            state.RequireForUpdate<LearnedRecipes>();
            // An event entity is created with its whole archetype: one structural change instead of three.
            Span<ComponentType> eventTypes = stackalloc ComponentType[2];
            eventTypes[0] = ComponentType.ReadWrite<ItemCraftedEvent>();
            eventTypes[1] = ComponentType.ReadWrite<SimEvent>();
            _eventArchetype = state.EntityManager.CreateArchetype(eventTypes);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI jobs read inventories.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var stash = SystemAPI.GetSingletonEntity<SharedStash>();
            // The rule reads the stash read-only, so a refused craft leaves its change version as it was (requests.md).
            var seen = SystemAPI.GetBufferLookup<InventorySlot>(true);
            var slots = SystemAPI.GetBufferLookup<InventorySlot>();
            var known = new KnownRecipeLookup(SystemAPI.GetSingletonBuffer<LearnedRecipe>(true));
            int capacity = SystemAPI.GetSingleton<SharedStash>().Capacity;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests();
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                int recipeIndex = content.Value.FindRecipe(request.RecipeId);
                if (recipeIndex < 0)
                {
                    rejections.Reject(CraftRefusals.Unknown);
                    continue;
                }

                ref var recipe = ref content.Value.Recipes[recipeIndex];
                if (!known.IsKnown(ref recipe))
                {
                    rejections.Reject(CraftRefusals.NotLearned);
                    continue;
                }

                if (request.Times < 1 || (long)recipe.ResultCount * request.Times > int.MaxValue)
                {
                    rejections.Reject(CraftRefusals.InvalidCount);
                    continue;
                }

                var rule = new CraftRule<InventoryEditor>(new InventoryEditor(seen[stash], content, capacity));
                if (!rule.FirstShort(ref recipe, request.Times).IsNone)
                {
                    rejections.Reject(CraftRefusals.NotEnough);
                    continue;
                }

                if (!rule.Fits(ref recipe, request.Times))
                {
                    rejections.Reject(CraftRefusals.StashFull);
                    continue;
                }

                // Made before the ingredients leave the stash, so their slots count as room also over its capacity.
                var inventory = new InventoryEditor(slots[stash], content, capacity);
                for (int n = 0; n < recipe.Ingredients.Length; n++)
                {
                    inventory.TryRemove(recipe.Ingredients[n].ItemId, recipe.Ingredients[n].Count * request.Times);
                }

                int resultCount = recipe.ResultCount * request.Times;
                inventory.TryAdd(recipe.ResultItemId, resultCount);
                var message = commands.CreateEntity(_eventArchetype);
                commands.SetComponent(message, new ItemCraftedEvent { RecipeId = request.RecipeId, ItemId = recipe.ResultItemId, Count = resultCount, Times = request.Times });
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests()
        {
            var requests = _requests.ToComponentDataArray<CraftItemRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                ordered[i] = new OrderedRequest { Request = requests[i] };
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public CraftItemRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = Request.RecipeId.Value.CompareTo(other.Request.RecipeId.Value);
                return order != 0 ? order : Request.Times.CompareTo(other.Request.Times);
            }
        }
    }
}
