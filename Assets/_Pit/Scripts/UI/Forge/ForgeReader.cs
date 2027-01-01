using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.UI.Common;
using Unity.Collections;
using Unity.Entities;

namespace Pit.UI.Forge
{
    /// <summary>
    /// Reads the forge window's part of the world, read-only, while the window is open (made with each opening by
    /// <see cref="ForgeWindowFactory"/>, its queries built once there). The recipes the player knows are copied from the
    /// content blob only when the blob or they changed, in the catalog's order; the runs the stash allows are made again (and the read changes) only
    /// when the stash's counts were (<see cref="StashCounts.Version"/>), so a steady frame costs a few version reads and
    /// allocates nothing. A made item is read once per tick, from the newest tick's <see cref="ItemCraftedEvent"/>s. For the
    /// Dismantle tab it keeps the simulation's own <see cref="DismantleRule"/>, made again when the content or the economy's
    /// rules changed, and the dismantle deal's kept answer, read every frame (decision 42).
    /// </summary>
    public sealed class ForgeReader
    {
        private readonly StashCounts _stash;
        private readonly KnownRecipes _recipes;
        private readonly ContentAssetIndex _assets;
        private readonly TickClock _clock;
        private readonly EntityQuery _content;
        private readonly EntityQuery _crafted;
        private readonly EntityQuery _economy;
        private readonly EntityQuery _answers;
        private readonly CraftRule<StashCounts> _rule;
        // Each snapshot recipe's index in the blob read.
        private readonly List<int> _blobIndices = new List<int>();
        private BlobAssetReference<ContentBlob> _readContent;
        private uint _readRecipes;
        private uint _readCounts;
        private bool _hasRuns;
        // The newest tick whose made items were read.
        private uint _readTick;
        private bool _hasTick;
        // What the dismantle rule was made from.
        private DismantleRule _dismantle;
        private BlobAssetReference<ContentBlob> _dismantleContent;
        private EconomyRules _dismantleEconomy;
        private bool _hasDismantle;

        /// <param name="content">Of ContentDatabase.</param>
        /// <param name="crafted">Of <see cref="ItemCraftedEvent"/>.</param>
        /// <param name="economy">Of <see cref="EconomyRules"/>.</param>
        /// <param name="answers">Of <see cref="ShopDealAnswers"/>.</param>
        public ForgeReader(StashCounts stash, KnownRecipes recipes, ContentAssetIndex assets, TickClock clock, EntityQuery content, EntityQuery crafted, EntityQuery economy, EntityQuery answers)
        {
            _stash = stash;
            _recipes = recipes;
            _assets = assets;
            _clock = clock;
            _content = content;
            _crafted = crafted;
            _economy = economy;
            _answers = answers;
            _rule = new CraftRule<StashCounts>(stash);
            // What was made before the opening is not the window's.
            _readTick = clock.Tick;
            _hasTick = true;
        }

        /// <summary>Its version changes only with what is in it.</summary>
        public ObservableData<ForgeSnapshot> Snapshot { get; } = new ObservableData<ForgeSnapshot>(new ForgeSnapshot());

        /// <summary>Grows whenever the dismantle rule was made again, so what it answered may have changed.</summary>
        public uint DismantleVersion { get; private set; }

        /// <summary>The crystal item; none before the economy is read.</summary>
        public ContentId CrystalItem => _hasDismantle ? _dismantleEconomy.CrystalItemId : default;

        /// <summary>The dismantle deal's kept answer as of the last <see cref="ReadDismantle"/>.</summary>
        public ShopDealAnswer DismantleAnswer { get; private set; }

        /// <summary>The crystals one item of this kind gives, as the simulation's rule says; 0 before the rule is read.</summary>
        public int CrystalsOf(ContentId item)
        {
            return _hasDismantle ? _dismantle.CrystalsOf(item) : 0;
        }

        /// <summary>Whether a stash item could be dismantled now, as the simulation checks its slot.</summary>
        public DismantleCheck Check(in SlotItem item)
        {
            if (!_hasDismantle)
            {
                return DismantleCheck.NotDismantlable;
            }

            return _dismantle.Check(new ItemStack { ItemId = item.Id, Count = item.Count, Instance = item.Instance, IsLocked = item.IsLocked });
        }

        /// <summary>
        /// Every frame, whichever tab is shown: the dismantle deal's answer, and the rule made again when the content or any
        /// field of the economy's rules changed (the rule keeps the whole value). Without either, the rule stays as it was.
        /// </summary>
        public void ReadDismantle()
        {
            if (_answers.TryGetSingleton<ShopDealAnswers>(out var answers))
            {
                DismantleAnswer = answers.Dismantle;
            }

            if (!_content.TryGetSingleton<ContentDatabase>(out var content) || !content.Blob.IsCreated || !_economy.TryGetSingleton<EconomyRules>(out var economy))
            {
                return;
            }

            if (_hasDismantle && content.Blob == _dismantleContent && economy.Equals(_dismantleEconomy))
            {
                return;
            }

            _dismantle = new DismantleRule(content.Blob, economy);
            _dismantleContent = content.Blob;
            _dismantleEconomy = economy;
            _hasDismantle = true;
            DismantleVersion++;
        }

        /// <summary>How many of an item the stash's plain stacks hold, as a craft takes them.</summary>
        public int Have(ContentId item)
        {
            return _stash.Of(item);
        }

        /// <summary>
        /// The first ingredient of a snapshot's recipe (its index there) the stash is short of for the runs, as the craft
        /// system asks; none when it has all.
        /// </summary>
        public ContentId FirstShort(int recipe, int times)
        {
            return _rule.FirstShort(ref _readContent.Value.Recipes[_blobIndices[recipe]], times);
        }

        /// <summary>Whether the result of so many runs of a snapshot's recipe fits the stash; ask only when no ingredient is short for them.</summary>
        public bool Fits(int recipe, int times)
        {
            return _rule.Fits(ref _readContent.Value.Recipes[_blobIndices[recipe]], times);
        }

        /// <summary>The most runs of a snapshot's recipe the stash allows now, of at most this many; 0 for none.</summary>
        public int MostRuns(int recipe, int most)
        {
            return _rule.RunsOf(ref _readContent.Value.Recipes[_blobIndices[recipe]], most);
        }

        /// <summary>The recipes when the content changed or one was learned, the runs when the stash's counts did; without the content, nothing.</summary>
        public void Read()
        {
            if (!_content.TryGetSingleton<ContentDatabase>(out var content))
            {
                return;
            }

            bool isChanged = false;
            if (content.Blob != _readContent || _recipes.Version != _readRecipes)
            {
                _readContent = content.Blob;
                _readRecipes = _recipes.Version;
                ReadRecipes(ref content.Blob.Value);
                _hasRuns = false;
                isChanged = true;
            }

            uint counts = _stash.Version;
            if (!_hasRuns || counts != _readCounts)
            {
                // Any new count may change what the window shows (an ingredient's "have"), so the read changes with it.
                // Counting may make the counts again (a write in the world's current version), so the version is read after.
                CountRuns();
                isChanged = true;
                _readCounts = _stash.Version;
                _hasRuns = true;
            }

            if (isChanged)
            {
                Snapshot.Set(Snapshot.Value);
            }
        }

        /// <summary>
        /// A made item of a tick this reader has not read yet, the last of that tick's events in the query's order (the
        /// window holds one craft at a time, so its own is the only one); false on any other frame or when none was made.
        /// </summary>
        public bool TryFindCrafted(out ItemCraftedEvent crafted)
        {
            crafted = default;
            if (_hasTick && _clock.Tick == _readTick)
            {
                return false;
            }

            _hasTick = true;
            _readTick = _clock.Tick;
            if (_crafted.IsEmptyIgnoreFilter)
            {
                return false;
            }

            using var events = _crafted.ToComponentDataArray<ItemCraftedEvent>(Allocator.Temp);
            crafted = events[events.Length - 1];
            return true;
        }

        /// <summary>The catalog's recipes the blob has and the player knows, in the catalog's order.</summary>
        private void ReadRecipes(ref ContentBlob content)
        {
            var recipes = Snapshot.Value.RecipeList;
            recipes.Clear();
            _blobIndices.Clear();
            var ingredients = new List<RecipeIngredient>();
            foreach (var id in _assets.RecipeIds)
            {
                int index = content.FindRecipe(id);
                if (index < 0)
                {
                    continue;
                }

                ref var recipe = ref content.Recipes[index];
                if (!_recipes.IsKnown(ref recipe))
                {
                    continue;
                }

                ingredients.Clear();
                for (int n = 0; n < recipe.Ingredients.Length; n++)
                {
                    ingredients.Add(new RecipeIngredient(recipe.Ingredients[n].ItemId, recipe.Ingredients[n].Count));
                }

                recipes.Add(new RecipeFacts(id, recipe.ResultItemId, recipe.ResultCount, ingredients));
                _blobIndices.Add(index);
            }
        }

        /// <summary>Each recipe's runs, as the craft rule counts them over the stash: its ingredients and the room.</summary>
        private void CountRuns()
        {
            var snapshot = Snapshot.Value;
            var runs = snapshot.RunList;
            while (runs.Count < snapshot.RecipeList.Count)
            {
                runs.Add(-1);
            }

            if (runs.Count > snapshot.RecipeList.Count)
            {
                runs.RemoveRange(snapshot.RecipeList.Count, runs.Count - snapshot.RecipeList.Count);
            }

            ref var recipes = ref _readContent.Value.Recipes;
            for (int r = 0; r < snapshot.RecipeList.Count; r++)
            {
                runs[r] = _rule.RunsOf(ref recipes[_blobIndices[r]]);
            }
        }
    }
}
