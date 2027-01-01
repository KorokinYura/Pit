using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Pit.Sim.Items;
using Unity.Collections;
using Unity.Entities;

namespace Pit.UI.BottomBar
{
    /// <summary>
    /// What the line above the bottom bar says anew in a frame: the newest reason an order was refused, or what the player
    /// learned. A learned recipe's event lives one tick, so of a frame that ran several ticks only the last one's is seen.
    /// </summary>
    public sealed class BarNews
    {
        private readonly TickClock _clock;
        private readonly Rejections _rejections;
        private readonly ContentAssetIndex _assets;
        // Owned by the world and disposed with it.
        private readonly EntityQuery _learned;

        public BarNews(World world, TickClock clock, Rejections rejections, ContentAssetIndex assets)
        {
            _clock = clock;
            _rejections = rejections;
            _assets = assets;
            _learned = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<RecipeLearnedEvent>());
        }

        /// <summary>
        /// Once a frame, after the rejections were read; null for nothing new. Beside a learned recipe every
        /// <see cref="ItemRefusals.ItemGone"/> of that tick is passed over, whichever order it refused (most often a second one
        /// for the last copy), so the line says what was learned; any other refusal wins.
        /// </summary>
        public string? Newest()
        {
            bool hasLearned = _clock.IsNewTick && !_learned.IsEmptyIgnoreFilter;
            if (_rejections.IsNew)
            {
                var reasons = _rejections.Reasons;
                for (int i = reasons.Count - 1; i >= 0; i--)
                {
                    if (!hasLearned || reasons[i] != ItemRefusals.ItemGone)
                    {
                        return reasons[i];
                    }
                }
            }

            return hasLearned ? LearnedLine() : null;
        }

        private string LearnedLine()
        {
            using var events = _learned.ToComponentDataArray<RecipeLearnedEvent>(Allocator.Temp);
            var id = events[events.Length - 1].RecipeId;
            var result = _assets.TryGetRecipe(id, out var recipe) ? recipe.Result : null;
            return result != null ? $"Learned: {_assets.ItemName(new ContentId(result.name))}" : "Recipe learned.";
        }
    }
}
