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
        // The learned recipes as read, every recipe known by them or from the start, and the items that teach one of those.
        private readonly List<ContentId> _read = new List<ContentId>();
        private readonly HashSet<ContentId> _known = new HashSet<ContentId>();
        private readonly HashSet<ContentId> _items = new HashSet<ContentId>();
        private BlobAssetReference<ContentBlob> _readContent;

        public KnownRecipes(World world)
        {
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _learned = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LearnedRecipe>());
        }

        /// <summary>
        /// Grows only when a recipe was learned, a save was loaded or the content was baked again; no answer changes without it.
        /// </summary>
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

            ReadKnown(ref content.Blob.Value, new KnownRecipeLookup(learned));
            Version++;
        }

        /// <summary>Whether an item teaches a recipe the player knows; false for any other item.</summary>
        public bool TeachesKnown(ContentId item)
        {
            return _items.Contains(item);
        }

        /// <summary>Whether the player knew a recipe at the last read, as the simulation answers it.</summary>
        public bool IsKnown(ref RecipeBlob recipe)
        {
            return _known.Contains(recipe.Id);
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

        private void ReadKnown(ref ContentBlob content, in KnownRecipeLookup known)
        {
            _known.Clear();
            for (int i = 0; i < content.Recipes.Length; i++)
            {
                ref var recipe = ref content.Recipes[i];
                if (known.IsKnown(ref recipe))
                {
                    _known.Add(recipe.Id);
                }
            }

            _items.Clear();
            for (int i = 0; i < content.Items.Length; i++)
            {
                ref var item = ref content.Items[i];
                if (_known.Contains(item.TaughtRecipeId))
                {
                    _items.Add(item.Id);
                }
            }
        }
    }
}
