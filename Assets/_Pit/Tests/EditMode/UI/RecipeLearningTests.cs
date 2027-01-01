using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Forge;
using Pit.UI.Shop;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;

namespace Pit.Tests.UI
{
    /// <summary>
    /// The recipe items in the shipped windows, over the shipped content: learning one from the stash or a bag, what a slot,
    /// a card and a tooltip say of it before and after, the line above the bottom bar, and the forge's list.
    /// </summary>
    public sealed class RecipeLearningTests
    {
        private const string SwordPage = "recipe_greywatch_sword";
        private const string AxePage = "recipe_greywatch_axe";
        private const string Learn = "Right click: learn";
        private const string KnownLine = "You know this recipe.";
        private const string LearnedLine = "Learned: Greywatch sword";

        private readonly ContentId _sword = new ContentId("greywatch_sword");
        private InventoryStage _stage = null!;

        private SimTestWorld Sim => _stage.Sim;

        private ItemCard Card => _stage.Parts.Card;

        private Tooltip Tooltip => _stage.Parts.Tooltip;

        [SetUp]
        public void SetUp()
        {
            var content = new ShippedContent().Create();
            new ShippedContent().UseTestMaps(content);
            _stage = new InventoryStage(hasEnhancement: true, content: content);
            try
            {
                _stage.Tick();
            }
            catch
            {
                _stage.Dispose();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
        }

        /// <summary>A second click before a tick handled the first sends nothing; the card goes.</summary>
        [Test]
        public void RightClick_SendsLearn_OnceATick_CardCloses([Values] bool isInBag)
        {
            var place = isInBag ? _stage.Bag : _stage.Stash;
            Sim.Put(place, 0, SwordPage, 3);
            var slot = Slot(isInBag, 0);
            _stage.Click(slot);
            Assert.That(Card.IsOpen, Is.True, "precondition");

            _stage.RightClick(slot);
            _stage.RightClick(slot);
            _stage.Refresh();
            _stage.RightClick(slot);

            Assert.That(_stage.Sent.LearnedRecipes, Is.EqualTo(new[] { (place, 0, new ContentId(SwordPage)) }));
            Assert.That(_stage.Sent.Moves, Is.Empty);
            Assert.That(Card.IsOpen, Is.False);

            _stage.Tick();
            _stage.RightClick(slot);
            Assert.That(_stage.Sent.LearnedRecipes, Has.Count.EqualTo(2), "the tick let the slot go");
        }

        /// <summary>
        /// The stash shows only filled slots, so once the last copy is used up the next item stands under the pointer: the
        /// second click of the double click doesn't learn that one; a click of its own does.
        /// </summary>
        [Test]
        public void DoubleRightClick_NextRecipeSlidUnderThePointer_LearnsOne()
        {
            Sim.Put(_stage.Stash, 0, SwordPage, 1);
            Sim.Put(_stage.Stash, 1, AxePage, 1);
            var slot = _stage.OpenStash().Slots[0];
            Assert.That(slot.Item.Id, Is.EqualTo(new ContentId(AxePage)), "precondition: by name");
            _stage.RightClick(slot);
            Deliver();
            _stage.Tick();
            Assert.That(slot.Item.Id, Is.EqualTo(new ContentId(SwordPage)), "precondition");

            _stage.RightClick(slot, clickCount: 2);
            Assert.That(_stage.Sent.LearnedRecipes, Is.Empty);

            _stage.RightClick(slot);
            Deliver();
            _stage.Tick();
            Assert.That((Sim.IsRecipeKnown("greywatch_sword"), Sim.IsRecipeKnown("greywatch_axe")), Is.EqualTo((true, true)));
        }

        /// <summary>A stack's second copy is not asked for by the same double click, so no refusal takes the line.</summary>
        [Test]
        public void DoubleRightClick_StackOfTwo_UsesUpOne_LineKeepsLearned([Values] bool isInBag)
        {
            Sim.Put(isInBag ? _stage.Bag : _stage.Stash, 0, SwordPage, 2);
            var slot = Slot(isInBag, 0);
            _stage.RightClick(slot);
            Deliver();
            _stage.Tick();

            _stage.RightClick(slot, clickCount: 2);
            Assert.That(_stage.Sent.LearnedRecipes, Is.Empty);
            _stage.Tick();

            AssertLine(LearnedLine);
            Assert.That(Sim.CountOf((isInBag ? _stage.Bag : _stage.Stash).Owner, SwordPage), Is.EqualTo(1));
        }

        /// <summary>Two slots wait each for itself.</summary>
        [Test]
        public void RightClick_TwoRecipesInOneTick_BothSent()
        {
            Sim.Put(_stage.Stash, 0, SwordPage, 1);
            Sim.Put(_stage.Stash, 1, AxePage, 1);
            var stash = _stage.OpenStash();

            _stage.RightClick(_stage.StashSlot(stash, 0));
            _stage.RightClick(_stage.StashSlot(stash, 1));

            Assert.That(_stage.Sent.LearnedRecipes.Select(sent => sent.Slot), Is.EqualTo(new[] { 0, 1 }));
        }

        /// <summary>The slot changed since it was drawn: nothing is asked for what the player didn't see.</summary>
        [Test]
        public void RightClick_SlotHoldsSomethingElseByNow_SendsNothing()
        {
            Sim.Put(_stage.Stash, 0, SwordPage, 1);
            var slot = Slot(false, 0);
            Sim.Put(_stage.Stash, 0, AxePage, 1);

            _stage.RightClick(slot);

            Assert.That(_stage.Sent.LearnedRecipes, Is.Empty);
        }

        /// <summary>The player asked for it, so the simulation says why not; nothing is used up.</summary>
        [Test]
        public void KnownRecipe_RightClick_RefusedInTheBarsLine_NothingUsedUp()
        {
            LearnSword();
            Sim.Put(_stage.Stash, 0, SwordPage, 2);

            _stage.RightClick(Slot(false, 0));
            Deliver();
            _stage.Tick();

            AssertLine(CraftRefusals.AlreadyKnown);
            Assert.That(Sim.CountOf(Sim.Stash, SwordPage), Is.EqualTo(2));
        }

        [Test]
        public void Learned_LineNamesWhatItMakes_ForAsLongAsARefusal()
        {
            LearnSword();

            AssertLine(LearnedLine);
            for (int i = 0; i <= _stage.Panel.Ui.Config.RejectionSeconds; i++)
            {
                _stage.Refresh();
            }

            Assert.That(_stage.BarView.Rejection.activeSelf, Is.False);
        }

        /// <summary>A double click on the last item, both handled by one tick: the second finds the slot empty.</summary>
        [Test]
        public void Learned_LastItemAskedTwice_LineKeepsLearned()
        {
            Sim.Put(_stage.Stash, 0, SwordPage, 1);
            Queue(_stage.Stash, 0, SwordPage);
            Queue(_stage.Stash, 0, SwordPage);

            _stage.Tick();

            Assert.That(_stage.Rejections.Reasons, Is.EqualTo(new[] { "The slot no longer holds that item." }), "precondition");
            AssertLine(LearnedLine);
            _stage.Tick();
            AssertLine(LearnedLine);
        }

        [Test]
        public void Learned_AnotherRefusalInTheSameTick_WinsTheLine()
        {
            Sim.Put(_stage.Stash, 0, SwordPage, 1);
            Sim.Put(_stage.Stash, 1, "leather", 1);
            Queue(_stage.Stash, 1, "leather");
            Queue(_stage.Stash, 0, SwordPage);
            Queue(_stage.Stash, 0, SwordPage);

            _stage.Tick();

            Assert.That(Sim.IsRecipeKnown("greywatch_sword"), Is.True, "precondition");
            Assert.That(_stage.Rejections.Reasons, Has.Count.EqualTo(2), "precondition");
            AssertLine(CraftRefusals.TeachesNothing);
        }

        /// <summary>A frame sees only its last tick: what that one learned, not what an earlier one refused.</summary>
        [Test]
        public void Learned_InTheLastOfTwoTicksOfAFrame_LineSaysSo()
        {
            Sim.Put(_stage.Stash, 0, SwordPage, 1);
            Sim.Put(_stage.Stash, 1, "leather", 1);
            Queue(_stage.Stash, 1, "leather");
            Sim.Tick();
            Queue(_stage.Stash, 0, SwordPage);

            _stage.Tick();

            AssertLine(LearnedLine);
        }

        /// <summary>What the interface refused itself in the same frame is a refusal as any other.</summary>
        [Test]
        public void Learned_InterfaceSaidARefusalInTheSameFrame_WinsTheLine()
        {
            Sim.Put(_stage.Stash, 0, SwordPage, 1);
            Queue(_stage.Stash, 0, SwordPage);
            _stage.Rejections.Say("Not ready yet.");

            _stage.Tick();

            Assert.That(Sim.IsRecipeKnown("greywatch_sword"), Is.True, "precondition");
            AssertLine("Not ready yet.");
        }

        /// <summary>Nothing learned: that the slot changed is said as before.</summary>
        [Test]
        public void SlotEmpty_NothingLearned_LineSaysSo()
        {
            Queue(_stage.Stash, 0, SwordPage);

            _stage.Tick();

            AssertLine("The slot no longer holds that item.");
        }

        [Test]
        public void Card_Recipe_KindWhatItMakesIngredientsAndHint([Values] bool isInBag)
        {
            Sim.Put(isInBag ? _stage.Bag : _stage.Stash, 0, SwordPage, 1);

            _stage.Click(Slot(isInBag, 0));

            Assert.That(Lines(Card.Box).Take(5), Is.EqualTo(new[] { "Recipe", "Makes Greywatch sword", "1 Greywatch steel", "5 Iron ingot", "3 Treated leather" }));
            Assert.That(Lines(Card.Box), Has.Member(Learn).And.No.Member(KnownLine));
        }

        [Test]
        public void Card_KnownRecipe_SaysSoInWarningColor_NoLearnHint([Values] bool isInBag)
        {
            LearnSword();
            Sim.Put(isInBag ? _stage.Bag : _stage.Stash, 0, SwordPage, 1);

            _stage.Click(Slot(isInBag, 0));

            Assert.That(Lines(Card.Box), Has.Member(KnownLine).And.No.Member(Learn));
            AssertColor(Card.Box, KnownLine, _stage.Panel.Ui.Config.WarningColor);
        }

        [Test]
        public void Tooltip_Recipe_NoTypeWhatItMakesAndIngredients_KnownLineOnceLearned()
        {
            Sim.Put(_stage.Stash, 0, SwordPage, 2);
            var slot = Slot(false, 0);

            _stage.Hover(slot);
            Assert.That((Tooltip.Name.text, Tooltip.Type.gameObject.activeSelf), Is.EqualTo(("Recipe: Greywatch sword", false)), "its name says what it is");
            Assert.That(Lines(Tooltip), Is.EqualTo(new[] { "Makes Greywatch sword", "1 Greywatch steel", "5 Iron ingot", "3 Treated leather" }));

            LearnSword();
            Assert.That(Lines(Tooltip).Last(), Is.EqualTo(KnownLine), "under the pointer, at once");
            AssertColor(Tooltip, KnownLine, _stage.Panel.Ui.Config.WarningColor);
        }

        /// <summary>What it teaches stands at the name's end, so a wrapped name would hide it on a second line.</summary>
        [Test]
        public void ShippedRecipes_EveryTooltipNameTakesOneLine()
        {
            Sim.Put(_stage.Stash, 0, SwordPage, 1);
            var slot = Slot(false, 0).Rect;
            var wrapped = new List<string>();
            int recipes = 0;
            foreach (var id in _stage.Panel.Assets.ItemIds)
            {
                if (!_stage.Panel.Assets.TryGetItem(id, out var item) || item.Kind != ItemKind.Recipe)
                {
                    continue;
                }

                _stage.Parts.ItemTooltip.Show(slot, slot, new ShownItem(id));
                Tooltip.Name.ForceMeshUpdate();
                Assert.That(Tooltip.Name.text, Is.EqualTo(item.DisplayName), "precondition");
                Assert.That(item.DisplayName, Does.StartWith("Recipe: "), "the tooltip shows no type");
                if (Tooltip.Name.textInfo.lineCount != 1)
                {
                    wrapped.Add(item.DisplayName);
                }

                recipes++;
            }

            Assert.That(recipes, Is.GreaterThan(0), "precondition");
            Assert.That(wrapped, Is.Empty);
        }

        /// <summary>The open card of another copy follows too.</summary>
        [Test]
        public void Card_RecipeLearnedWhileOpen_FollowsAtOnce()
        {
            Sim.Put(_stage.Stash, 0, SwordPage, 1);
            _stage.Click(Slot(false, 0));
            Assert.That(Lines(Card.Box), Has.Member(Learn), "precondition");

            LearnSword();

            Assert.That(Card.IsOpen, Is.True);
            Assert.That(Lines(Card.Box), Has.Member(KnownLine).And.No.Member(Learn));
        }

        /// <summary>Every shipped recipe names what it makes and each of its ingredients.</summary>
        [Test]
        public void ShippedRecipes_EveryCardNamesItsResultAndIngredients()
        {
            int recipes = 0;
            foreach (var id in _stage.Panel.Assets.ItemIds)
            {
                if (!_stage.Panel.Assets.TryGetItem(id, out var item) || item.Kind != ItemKind.Recipe)
                {
                    continue;
                }

                var body = new StringBuilder();
                _stage.Parts.ItemText.WriteStats(body, new ShownItem(id));
                var lines = Regex.Replace(body.ToString(), "<[^>]*>", "").Split('\n');
                Assert.That(lines[0], Is.EqualTo($"Makes {item.TaughtRecipe!.Result!.DisplayName}"), item.name);
                Assert.That(lines.Skip(1), Is.EqualTo(item.TaughtRecipe.Ingredients.Select(ingredient => $"{ingredient.Count} {ingredient.Item!.DisplayName}")), item.name);
                recipes++;
            }

            Assert.That(recipes, Is.GreaterThan(0), "precondition");
        }

        /// <summary>The padlock and the count keep their corners beside the mark.</summary>
        [Test]
        public void KnownMark_StashAndBag_AfterLearning_OnlyOnItsItem()
        {
            Sim.Put(_stage.Stash, 0, SwordPage, 3, isLocked: true);
            Sim.Put(_stage.Stash, 1, AxePage, 1);
            Sim.Put(_stage.Bag, 0, SwordPage, 1);
            Sim.Put(_stage.Bag, 1, "iron_sword", 1);
            var stash = _stage.OpenStash();
            var bag = _stage.Open();
            var slots = new[] { _stage.StashSlot(stash, 0), _stage.StashSlot(stash, 1), bag.Bag[0], bag.Bag[1], bag.Bag[2] };
            Assert.That(slots.Select(slot => slot.Slot.Known.enabled), Has.All.False, "precondition");

            LearnSword();

            Assert.That(slots.Select(slot => slot.Slot.Known.enabled), Is.EqualTo(new[] { true, false, true, false, false }));
            var known = slots[0].Slot;
            Assert.That(known.Known.sprite.name, Is.EqualTo("slot_known"));
            Assert.That((known.Lock.enabled, known.Count.enabled, known.Count.text), Is.EqualTo((true, true, "3")));
            Assert.That(known.Known.raycastTarget, Is.False);
            int layer = known.Known.transform.GetSiblingIndex();
            Assert.That(layer, Is.GreaterThan(known.Lock.transform.GetSiblingIndex()).And.LessThan(known.Count.transform.GetSiblingIndex()), "over the padlock, under the count");

            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            _stage.Refresh();
            Assert.That(bag.Bag[0].Slot.Known.enabled, Is.False, "another item in its slot");
        }

        /// <summary>Review Focus 3: learned while the shop is open, the tab's grid and its list show it in the next frame; it may still be bought.</summary>
        [Test]
        public void KnownMark_OpenShop_AtOnce([Values(ShopTab.Buy, ShopTab.Sell)] ShopTab tab)
        {
            Sim.Put(_stage.Stash, 0, SwordPage, 2);
            var shop = _stage.OpenShop();
            _stage.Click(shop.Tabs[(int)tab]);
            _stage.Refresh();
            shop.Search.Field.text = "Recipe: Greywatch sword";
            _stage.Refresh();
            var good = shop.Goods.ViewAt(0);
            Assert.That(good.Item.Id, Is.EqualTo(new ContentId(SwordPage)), "precondition");
            _stage.RightClick(good);
            _stage.Refresh();
            var line = shop.List.ViewAt(0);
            Assert.That((line.Item.Id, good.Slot.Known.enabled, line.Slot.Known.enabled), Is.EqualTo((new ContentId(SwordPage), false, false)), "precondition");
            _stage.Hover(good);

            LearnSword();

            Assert.That((good.Slot.Known.enabled, line.Slot.Known.enabled), Is.EqualTo((true, true)));
            Assert.That(Lines(Tooltip), Has.Member(KnownLine));
            _stage.RightClick(good);
            _stage.Refresh();
            Assert.That(line.Slot.Count.text, Is.EqualTo("2"), "one more to the list");
        }

        [Test]
        public void KnownMark_Buyback_AtOnce()
        {
            Sim.Put(_stage.Stash, 0, SwordPage, 1);
            Sim.Sell(0, SwordPage);
            var shop = _stage.OpenShop();
            _stage.Click(shop.Tabs[(int)ShopTab.Buyback]);
            _stage.Refresh();
            var sale = shop.Goods.ViewAt(0);
            Assert.That((sale.Item.Id, sale.Slot.Known.enabled), Is.EqualTo((new ContentId(SwordPage), false)), "precondition");

            LearnSword();

            Assert.That(sale.Slot.Known.enabled, Is.True);
        }

        [Test]
        public void Forge_ListsOnlyKnownRecipes_LearnedOneAtOnce_ChosenStays()
        {
            var forge = _stage.OpenForge();
            var before = Recipes(forge);
            Assert.That(before, Is.Not.Empty.And.EqualTo(KnownToTheSimulation().Take(forge.Rows.Count)));
            var chosen = before.Last();
            _stage.Click(Rows(forge).Single(row => row.Recipe == chosen).Button);
            _stage.Refresh();
            Assert.That(forge.Chosen, Is.EqualTo(chosen), "precondition");

            LearnSword();

            Assert.That(Recipes(forge), Is.EqualTo(KnownToTheSimulation().Take(forge.Rows.Count)));
            Assert.That(forge.Chosen, Is.EqualTo(chosen));
        }

        /// <summary>What the forge keeps beside the list (the runs, the places in the content) is made again with it.</summary>
        [Test]
        public void Forge_LearnedRecipe_FoundAndCanBeMade()
        {
            var forge = _stage.OpenForge();
            forge.Search.Field.text = "Greywatch sword";
            _stage.Refresh();
            Assert.That(Recipes(forge), Is.Empty, "precondition");

            LearnSword();

            Assert.That(Recipes(forge), Is.EqualTo(new[] { _sword }));
            Assert.That(forge.Make.interactable, Is.False, "nothing to make it of");
            Sim.Put(_stage.Stash, 0, "greywatch_steel", 1);
            Sim.Put(_stage.Stash, 1, "iron_ingot", 5);
            Sim.Put(_stage.Stash, 2, "treated_leather", 3);
            _stage.Refresh();
            Assert.That((forge.Chosen, forge.Make.interactable), Is.EqualTo((_sword, true)));
        }

        [Test]
        public void Forge_SteadyFrame_ReadsNothingAgain()
        {
            LearnSword();
            var forge = _stage.OpenForge();
            _stage.Refresh();

            forge.Rows[0].Forget();
            _stage.Refresh();

            Assert.That(forge.Rows[0].Name.text, Is.Empty);
        }

        /// <summary>The slot of the stash window or of the hero's bag, the window opened if it isn't.</summary>
        private ItemSlotView Slot(bool isInBag, int index)
        {
            return isInBag ? _stage.Open().Bag[index] : _stage.StashSlot(_stage.OpenStash(), index);
        }

        /// <summary>The player learns the sword's recipe from a stash slot of its own, and the frame after it.</summary>
        private void LearnSword()
        {
            int slot = Sim.EntityManager.GetBuffer<InventorySlot>(Sim.Stash, true).Length;
            Sim.Put(_stage.Stash, slot, SwordPage, 1);
            Queue(_stage.Stash, slot, SwordPage);
            _stage.Tick();
            Assert.That(Sim.IsRecipeKnown("greywatch_sword"), Is.True, "precondition");
        }

        private void Queue(ItemContainerRef container, int slot, string item)
        {
            Sim.Queue(new LearnRecipeRequest { Container = container, Slot = slot, ItemId = new ContentId(item) });
        }

        /// <summary>What was sent, queued for the next tick as the real sender does.</summary>
        private void Deliver()
        {
            Assert.That(_stage.Sent.LearnedRecipes, Is.Not.Empty);
            foreach (var (container, slot, item) in _stage.Sent.LearnedRecipes)
            {
                Sim.Queue(new LearnRecipeRequest { Container = container, Slot = slot, ItemId = item });
            }

            _stage.Sent.LearnedRecipes.Clear();
        }

        private void AssertLine(string text)
        {
            Assert.That((_stage.BarView.Rejection.activeSelf, _stage.BarView.RejectionText.text), Is.EqualTo((true, text)));
        }

        private string[] Lines(Tooltip box)
        {
            return default(DrawnText).Of(box.Description).Split('\n');
        }

        private void AssertColor(Tooltip box, string line, Color color)
        {
            int start = default(DrawnText).Of(box.Description).IndexOf(line, System.StringComparison.Ordinal);
            Assert.That(box.Description.textInfo.characterInfo[start].color, Is.EqualTo((Color32)color), line);
        }

        private RecipeRowView[] Rows(ForgeView view)
        {
            return view.Rows.Where(row => row.gameObject.activeSelf).ToArray();
        }

        private ContentId[] Recipes(ForgeView view)
        {
            return Rows(view).Select(row => row.Recipe).ToArray();
        }

        /// <summary>In the catalog's order.</summary>
        private ContentId[] KnownToTheSimulation()
        {
            return _stage.Panel.Assets.RecipeIds.Where(IsKnown).ToArray();
        }

        private bool IsKnown(ContentId recipe)
        {
            ref var content = ref Sim.GetSingleton<ContentDatabase>().Blob.Value;
            using var query = Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LearnedRecipe>());
            return new KnownRecipeLookup(query.GetSingletonBuffer<LearnedRecipe>(true)).IsKnown(ref content.Recipes[content.FindRecipe(recipe)]);
        }
    }
}
