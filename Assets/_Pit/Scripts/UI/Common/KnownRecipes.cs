using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Unity.Entities;

namespace Pit.UI.Common
{
    /// <summary>
    /// The recipes the player knows, for the whole interface: which recipe items teach nothing new, and which recipes the
    /// forge lists. Read once a frame, before anything draws an item, from the learned recipes read-only. While the baked
    /// content or the learned recipes are missing it keeps what it has.
    /// </summary>
    public sealed class KnownRecipes
    {
        // Owned by the world and disposed with it.
        private readonly EntityQuery _content;
        private readonly EntityQuery _learned;
        // The learned recipes as read, and the items that teach a known one.
        private readonly List<ContentId> _read = new List<ContentId>();
        private readonly HashSet<ContentId> _items = new HashSet<ContentId>();
        private BlobAssetReference<ContentBlob> _readContent;

        public KnownRecipes(World world)
        {
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _learned = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LearnedRecipe>());
        }

        /// <summary>Grows only when a recipe was learned, a save was loaded or the content was baked again.</summary>
        public uint Version { get; private set; }

        public void Read()
        {
            if (!_content.TryGetSingleton<ContentDatabase>(out var content) || !content.Blob.IsCreated || !_learned.TryGetSingletonBuffer<LearnedRecipe>(out var learned, true))
            {
                return;
            }

            if (content.Blob == _readContent && IsAsRead(learned))
            {
                return;
            }

            _readContent = content.Blob;
            _read.Clear();
            foreach (var recipe in learned)
            {
                _read.Add(recipe.RecipeId);
            }

            ReadItems(ref content.Blob.Value, new KnownRecipeLookup(learned));
            Version++;
        }

        /// <summary>Whether an item teaches a recipe the player knows; false for any other item.</summary>
        public bool IsKnown(ContentId item)
        {
            return _items.Contains(item);
        }

        /// <summary>Whether the player knows a recipe now, as the simulation answers it.</summary>
        public bool IsKnown(ref RecipeBlob recipe)
        {
            return _learned.TryGetSingletonBuffer<LearnedRecipe>(out var learned, true) ? new KnownRecipeLookup(learned).IsKnown(ref recipe) : recipe.IsKnownFromStart;
        }

        private bool IsAsRead(DynamicBuffer<LearnedRecipe> learned)
        {
            if (learned.Length != _read.Count)
            {
                return false;
            }

            for (int i = 0; i < learned.Length; i++)
            {
                if (learned[i].RecipeId != _read[i])
                {
                    return false;
                }
            }

            return true;
        }

        private void ReadItems(ref ContentBlob content, in KnownRecipeLookup known)
        {
            _items.Clear();
            for (int i = 0; i < content.Items.Length; i++)
            {
                ref var item = ref content.Items[i];
                int recipe = item.TaughtRecipeId.IsNone ? -1 : content.FindRecipe(item.TaughtRecipeId);
                if (recipe >= 0 && known.IsKnown(ref content.Recipes[recipe]))
                {
                    _items.Add(item.Id);
                }
            }
        }
    }
}
