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
    /// equipment piece in its own slot). An unknown recipe, Times below 1, a total that doesn't fit an int, or a stash
    /// short of any ingredient is rejected and nothing is taken. Each run request emits an ItemCraftedEvent, so the UI can
    /// tell a craft from other stash changes. Requests are applied in recipe order, then by Times.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(DismantleItemSystem))]
    public partial struct CraftItemSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<CraftItemRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<SharedStash>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI jobs read inventories.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var stashSlots = SystemAPI.GetBuffer<InventorySlot>(SystemAPI.GetSingletonEntity<SharedStash>());
            var stash = new InventoryEditor(stashSlots, content, true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests();
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                int recipeIndex = content.Value.FindRecipe(request.RecipeId);
                if (recipeIndex < 0)
                {
                    rejections.Reject("Unknown recipe.");
                    continue;
                }

                ref var recipe = ref content.Value.Recipes[recipeIndex];
                if (request.Times < 1 || (long)recipe.ResultCount * request.Times > int.MaxValue)
                {
                    rejections.Reject("Invalid craft count.");
                    continue;
                }

                if (!HasIngredients(ref recipe, request.Times, stash))
                {
                    rejections.Reject("Not enough ingredients in the stash.");
                    continue;
                }

                for (int n = 0; n < recipe.Ingredients.Length; n++)
                {
                    stash.TryRemove(recipe.Ingredients[n].ItemId, recipe.Ingredients[n].Count * request.Times);
                }

                int crafted = stash.TryAdd(recipe.ResultItemId, recipe.ResultCount * request.Times);
                var message = commands.CreateEntity();
                commands.AddComponent(message, new ItemCraftedEvent { RecipeId = request.RecipeId, ItemId = recipe.ResultItemId, Count = crafted, Times = request.Times });
                commands.AddComponent<SimEvent>(message);
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private bool HasIngredients(ref RecipeBlob recipe, int times, InventoryEditor stash)
        {
            for (int n = 0; n < recipe.Ingredients.Length; n++)
            {
                if ((long)recipe.Ingredients[n].Count * times > stash.CountOf(recipe.Ingredients[n].ItemId))
                {
                    return false;
                }
            }

            return true;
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
