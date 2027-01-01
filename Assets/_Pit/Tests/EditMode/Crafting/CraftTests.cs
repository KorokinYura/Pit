using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Crafting;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Crafting
{
    public sealed class CraftTests
    {
        [Test]
        public void Craft_ConsumesIngredientsFromStash()
        {
            using var sim = StashWith(("long_sword_blade", 1), ("iron_ore", 4), ("coal", 2), ("crystal", 11));

            sim.Craft("long_sword");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(CountInStash(sim, "long_sword"), Is.EqualTo(1));
            Assert.That(CountInStash(sim, "iron_ore"), Is.EqualTo(1));
            Assert.That(CountInStash(sim, "crystal"), Is.EqualTo(1));
            Assert.That(CountInStash(sim, "long_sword_blade"), Is.EqualTo(0));
            Assert.That(CountInStash(sim, "coal"), Is.EqualTo(0));
            var crafted = sim.GetSingleton<ItemCraftedEvent>();
            Assert.That(crafted.RecipeId, Is.EqualTo(new ContentId("long_sword")));
            Assert.That(crafted.ItemId, Is.EqualTo(new ContentId("long_sword")));
            Assert.That(crafted.Count, Is.EqualTo(1));
            Assert.That(crafted.Times, Is.EqualTo(1));
        }

        [Test]
        public void Craft_EventCountsResultsAndLivesOneTick()
        {
            var content = new TestContent().Create();
            content.Recipes.Find(recipe => recipe.Key == "treated_leather").ResultCount = 2;
            using var sim = new SimTestWorld(content);
            sim.Tick();
            sim.Give(sim.Stash, "leather", 12);

            sim.Craft("treated_leather", 2);
            var crafted = sim.GetSingleton<ItemCraftedEvent>();
            Assert.That(crafted.Count, Is.EqualTo(4), "ResultCount × Times");
            Assert.That(crafted.Times, Is.EqualTo(2));

            sim.Tick();
            Assert.That(sim.CountEntitiesWith<ItemCraftedEvent>(), Is.EqualTo(0));
        }

        [Test]
        public void Craft_MissingIngredient_RejectedNothingUsed()
        {
            using var sim = StashWith(("long_sword_blade", 1), ("iron_ore", 4), ("crystal", 11));

            sim.Craft("long_sword");

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough ingredients in the stash."));
            Assert.That(sim.CountEntitiesWith<ItemCraftedEvent>(), Is.EqualTo(0), "a rejected craft emits no event");
            Assert.That(CountInStash(sim, "long_sword_blade"), Is.EqualTo(1));
            Assert.That(CountInStash(sim, "iron_ore"), Is.EqualTo(4));
            Assert.That(CountInStash(sim, "crystal"), Is.EqualTo(11));
            Assert.That(CountInStash(sim, "long_sword"), Is.EqualTo(0));
        }

        [Test]
        public void Refine_SeveralTimes()
        {
            using var sim = StashWith(("leather", 12));

            sim.Craft("treated_leather", 2);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(CountInStash(sim, "treated_leather"), Is.EqualTo(2));
            Assert.That(CountInStash(sim, "leather"), Is.EqualTo(2));
        }

        [Test]
        public void Refine_TimesOverIngredients_Rejected()
        {
            using var sim = StashWith(("leather", 12));

            sim.Craft("treated_leather", 3);

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough ingredients in the stash."));
            Assert.That(CountInStash(sim, "leather"), Is.EqualTo(12));
            Assert.That(CountInStash(sim, "treated_leather"), Is.EqualTo(0));
        }

        [Test]
        public void Craft_ResultIsFresh()
        {
            using var sim = StashWith(("long_sword_blade", 1), ("iron_ore", 3), ("coal", 2), ("crystal", 10), ("weapon_scroll", 1));

            sim.Craft("long_sword");
            int slot = SlotOf(sim, "long_sword");
            Assert.That(Stash(sim)[slot].Instance, Is.EqualTo(Entity.Null));
            sim.Enhance(StashRef(sim), slot, StashRef(sim), SlotOf(sim, "weapon_scroll"));

            Assert.That(sim.GetSingleton<ItemEnhancedEvent>().Outcome, Is.EqualTo(EnhanceOutcome.Succeeded));
        }

        [Test]
        public void Craft_EquipmentResults_EachInOwnSlot()
        {
            using var sim = StashWith(("long_sword_blade", 2), ("iron_ore", 6), ("coal", 4), ("crystal", 20));

            sim.Craft("long_sword", 2);

            Assert.That(CountInStash(sim, "long_sword"), Is.EqualTo(2));
            Assert.That(Stash(sim).Length, Is.EqualTo(2));
            Assert.That(Stash(sim)[0].Count, Is.EqualTo(1));
            Assert.That(Stash(sim)[1].Count, Is.EqualTo(1));
        }

        [Test]
        public void Craft_FullStash_IngredientsFreeTheSlot()
        {
            using var sim = CappedStash(2, ("leather", 5), ("leather_cap", 1));

            sim.Craft("treated_leather");

            Assert.That(Rejections(sim), Is.Zero);
            Assert.That(CountInStash(sim, "treated_leather"), Is.EqualTo(1));
            Assert.That(Stash(sim).Length, Is.EqualTo(2));
        }

        [Test]
        public void Craft_FullStash_NoSlotFreed_Refused()
        {
            using var sim = CappedStash(2, ("leather", 6), ("leather_cap", 1));
            var before = new Belongings(sim);

            sim.Craft("treated_leather");

            before.AssertRefused("The stash is full.");
            Assert.That(sim.CountEntitiesWith<ItemCraftedEvent>(), Is.Zero);
        }

        /// <summary>A window's read of the stash doesn't start over for a craft that took nothing.</summary>
        [TestCase(1, "The stash is full.")]
        [TestCase(2, "Not enough ingredients in the stash.")]
        public void Craft_Refused_StashChangeVersionUnchanged(int times, string reason)
        {
            using var sim = CappedStash(2, ("leather", 6), ("leather_cap", 1));
            RequestCraft(sim, "treated_leather", times);
            uint version = sim.ChangeVersionOf<InventorySlot>(sim.Stash);

            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { reason }));
            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(version));
        }

        /// <summary>Two swords, room for one: none is made.</summary>
        [Test]
        public void Craft_PartOfResultFits_RefusedWhole()
        {
            using var sim = CappedStash(5, ("long_sword_blade", 3), ("iron_ore", 10), ("coal", 10), ("crystal", 30));
            var before = new Belongings(sim);

            sim.Craft("long_sword", 2);

            before.AssertRefused("The stash is full.");
        }

        [Test]
        public void Craft_StashOverCapacity_SlotFreed_Works()
        {
            using var sim = CappedStash(1, ("leather", 5), ("leather_cap", 1), ("rusty_sword", 1));

            sim.Craft("treated_leather");

            Assert.That(Rejections(sim), Is.Zero);
            Assert.That(CountInStash(sim, "treated_leather"), Is.EqualTo(1));
            Assert.That(Stash(sim).Length, Is.EqualTo(3));
        }

        [Test]
        public void Craft_TwoInOneTick_SecondFindsStashFull()
        {
            using var sim = CappedStash(5, ("long_sword_blade", 3), ("iron_ore", 10), ("coal", 10), ("crystal", 30));
            RequestCraft(sim, "long_sword", 1);

            sim.Craft("long_sword");

            Assert.That(RejectionReason(sim), Is.EqualTo("The stash is full."));
            Assert.That(CountInStash(sim, "long_sword"), Is.EqualTo(1));
            Assert.That(CountInStash(sim, "long_sword_blade"), Is.EqualTo(2));
            Assert.That(CountInStash(sim, "crystal"), Is.EqualTo(20));
        }

        [Test]
        public void Craft_RequestsShareTheStash()
        {
            using var sim = StashWith(("leather", 12));

            RequestCraft(sim, "treated_leather", 2);
            RequestCraft(sim, "treated_leather", 2);
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough ingredients in the stash."));
            Assert.That(sim.CountEntitiesWith<ItemCraftedEvent>(), Is.EqualTo(1), "one event per run request");
            Assert.That(CountInStash(sim, "treated_leather"), Is.EqualTo(2));
            Assert.That(CountInStash(sim, "leather"), Is.EqualTo(2));
        }

        [Test]
        public void Craft_WhileGroupInLocation_Allowed()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            sim.Give(sim.Stash, "leather", 5);

            sim.Craft("treated_leather");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(CountInStash(sim, "treated_leather"), Is.EqualTo(1));
        }

        [Test]
        public void Craft_IngredientsInCharacterInventory_NotUsed()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Give(hero, "leather", 5);

            sim.Craft("treated_leather");

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough ingredients in the stash."));
            Assert.That(sim.CreateItemContainers().Get(sim.InventoryOf(hero), 0).Count, Is.EqualTo(5));
        }

        [Test]
        public void Craft_UnknownRecipeOrBadTimes_Rejected()
        {
            using var sim = StashWith(("leather", 12));

            sim.Craft("no_such_recipe");
            Assert.That(RejectionReason(sim), Is.EqualTo("Unknown recipe."));
            sim.Craft("treated_leather", 0);
            Assert.That(RejectionReason(sim), Is.EqualTo("Invalid craft count."));
            sim.Craft("treated_leather", -1);
            Assert.That(RejectionReason(sim), Is.EqualTo("Invalid craft count."));

            Assert.That(CountInStash(sim, "leather"), Is.EqualTo(12));
        }

        [Test]
        public void Craft_ResultOverflow_Rejected()
        {
            var content = new TestContent().Create();
            content.Recipes.Find(recipe => recipe.Key == "treated_leather").ResultCount = 2;
            using var sim = new SimTestWorld(content);
            sim.Tick();
            sim.Give(sim.Stash, "leather", 12);

            sim.Craft("treated_leather", int.MaxValue);

            Assert.That(RejectionReason(sim), Is.EqualTo("Invalid craft count."));
            Assert.That(CountInStash(sim, "leather"), Is.EqualTo(12));
        }

        [Test]
        public void Craft_IngredientOverflow_RejectedNothingUsed()
        {
            using var sim = StashWith(("long_sword_blade", 1), ("iron_ore", 3), ("coal", 2), ("crystal", 10));

            sim.Craft("long_sword", int.MaxValue / 2);

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough ingredients in the stash."));
            Assert.That(CountInStash(sim, "crystal"), Is.EqualTo(10));
            Assert.That(CountInStash(sim, "long_sword"), Is.EqualTo(0));
        }

        [Test]
        public void Build_Recipe()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var recipe = ref blob.Value.Recipes[blob.Value.FindRecipe(new ContentId("long_sword"))];

            Assert.That(recipe.ResultItemId, Is.EqualTo(new ContentId("long_sword")));
            Assert.That(recipe.ResultCount, Is.EqualTo(1));
            Assert.That(recipe.Ingredients.Length, Is.EqualTo(4));
            Assert.That(recipe.Ingredients[1].ItemId, Is.EqualTo(new ContentId("iron_ore")));
            Assert.That(recipe.Ingredients[1].Count, Is.EqualTo(3));
        }

        [Test]
        public void Build_RecipeUnknownItem_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Recipes.Add(Recipe("bad_recipe", "long_sword", ("no_such_item", 1)));
            var unknownResult = new TestContent().Create();
            unknownResult.Recipes.Add(Recipe("bad_recipe", "no_such_item", ("coal", 1)));

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("bad_recipe"));
            Assert.That(() => new ContentBlobBuilder().Build(unknownResult), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("bad_recipe"));
        }

        [Test]
        public void Build_RecipeWithEquipmentIngredient_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Recipes.Add(Recipe("bad_recipe", "long_sword", ("iron_sword", 1), ("crystal", 2)));
            var scroll = new TestContent().Create();
            scroll.Recipes.Add(Recipe("bad_recipe", "long_sword", ("weapon_scroll", 1)));

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("bad_recipe"));
            Assert.That(() => new ContentBlobBuilder().Build(scroll), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("bad_recipe"));
        }

        [Test]
        public void Build_RecipeBadIngredients_Throws()
        {
            var cases = new[]
            {
                Recipe("bad_recipe", "long_sword"),
                Recipe("bad_recipe", "long_sword", ("coal", 1), ("coal", 1)),
                Recipe("bad_recipe", "long_sword", ("coal", 0)),
                Recipe("bad_recipe", "long_sword", 0, ("coal", 1)),
            };
            foreach (var recipe in cases)
            {
                var definitions = new TestContent().Create();
                definitions.Recipes.Add(recipe);

                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("bad_recipe"));
            }
        }

        /// <summary>A world after its first tick with these stacks in the stash, in order.</summary>
        private SimTestWorld StashWith(params (string Item, int Count)[] stacks)
        {
            var sim = new SimTestWorld(ticks: 1);
            try
            {
                foreach (var (item, count) in stacks)
                {
                    sim.Give(sim.Stash, item, count);
                }
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        /// <summary>A world after its first tick with a stash of this capacity whose slots hold the stacks, in order (they may be over it).</summary>
        private SimTestWorld CappedStash(int capacity, params (string Item, int Count)[] stacks)
        {
            var sim = new SimTestWorld(ticks: 1, stashCapacity: capacity);
            try
            {
                for (int slot = 0; slot < stacks.Length; slot++)
                {
                    sim.Put(StashRef(sim), slot, stacks[slot].Item, stacks[slot].Count);
                }
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private RecipeDefinition Recipe(string key, string result, params (string Item, int Count)[] ingredients)
        {
            return Recipe(key, result, 1, ingredients);
        }

        private RecipeDefinition Recipe(string key, string result, int resultCount, params (string Item, int Count)[] ingredients)
        {
            var recipe = new RecipeDefinition { Key = key, Result = result, ResultCount = resultCount, IsKnownFromStart = true };
            foreach (var (item, count) in ingredients)
            {
                recipe.Ingredients.Add(new RecipeIngredientDefinition { Item = item, Count = count });
            }

            return recipe;
        }

        private void RequestCraft(SimTestWorld sim, string recipeKey, int times)
        {
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new CraftItemRequest { RecipeId = new ContentId(recipeKey), Times = times });
        }

        private ItemContainerRef StashRef(SimTestWorld sim)
        {
            return sim.InventoryOf(sim.Stash);
        }

        private DynamicBuffer<InventorySlot> Stash(SimTestWorld sim)
        {
            return sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash);
        }

        private int CountInStash(SimTestWorld sim, string itemKey)
        {
            int count = 0;
            foreach (var slot in Stash(sim))
            {
                if (slot.ItemId == new ContentId(itemKey))
                {
                    count += slot.Count;
                }
            }

            return count;
        }

        private int SlotOf(SimTestWorld sim, string itemKey)
        {
            var slots = Stash(sim);
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].ItemId == new ContentId(itemKey))
                {
                    return i;
                }
            }

            Assert.Fail($"No {itemKey} in the stash.");
            return -1;
        }

        private int Rejections(SimTestWorld sim)
        {
            return sim.CountEntitiesWith<CommandRejectedEvent>();
        }

        /// <summary>The reason of this tick's only rejection.</summary>
        private string RejectionReason(SimTestWorld sim)
        {
            Assert.That(Rejections(sim), Is.EqualTo(1));
            return sim.GetSingleton<CommandRejectedEvent>().Reason.ToString();
        }
    }
}
