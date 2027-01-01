using System.Collections.Generic;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Unity.Entities;

namespace Pit.Save.Load
{
    /// <summary>Restores which recipes the player has learned.</summary>
    internal sealed class RecipeRestorer
    {
        private readonly LoadContext _context;
        private readonly BlobAssetReference<ContentBlob> _content;

        public RecipeRestorer(LoadContext context)
        {
            _context = context;
            _content = context.Content;
        }

        public void RestoreLearned(SaveGame save)
        {
            // Without a character it is still a new game, which has learned nothing.
            if (save.Characters.Count == 0)
            {
                return;
            }

            var learned = _context.Commands.SetBuffer<LearnedRecipe>(_context.GetSingletonEntity<LearnedRecipes>());
            foreach (var recipe in save.LearnedRecipes == null ? OldRecipes() : KnownOf(save.LearnedRecipes))
            {
                // The list never holds one known from the start, which content may have made of a learned one since the save.
                if (!_content.Value.Recipes[_content.Value.FindRecipe(recipe)].IsKnownFromStart)
                {
                    learned.Add(new LearnedRecipe { RecipeId = recipe });
                }
            }
        }

        /// <summary>For a save from before recipes were learned.</summary>
        private HashSet<ContentId> OldRecipes()
        {
            var old = new HashSet<ContentId>();
            for (int i = 0; i < _content.Value.Recipes.Length; i++)
            {
                if (_content.Value.Recipes[i].IsKnownToOldSaves)
                {
                    old.Add(_content.Value.Recipes[i].Id);
                }
            }

            return old;
        }

        private HashSet<ContentId> KnownOf(List<int> saved)
        {
            var known = new HashSet<ContentId>();
            foreach (int id in saved)
            {
                var recipe = new ContentId(id);
                if (_content.Value.FindRecipe(recipe) < 0)
                {
                    _context.Warn($"The save has an unknown recipe {id} learned; it is skipped.");
                    continue;
                }

                known.Add(recipe);
            }

            return known;
        }
    }
}
