using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Crafting
{
    /// <summary>Learning recipes from their items, and what an unlearned recipe refuses. The content is <see cref="RecipeContent"/>'s.</summary>
    public sealed class LearnRecipeTests
    {
        private const string Cap = RecipeContent.Cap;
        private const string CapPage = RecipeContent.CapPage;

        [Test]
        public void NewGame_KnowsOnlyTheRecipesKnownFromTheStart()
        {
            using var sim = NewWorld();

            Assert.That((sim.IsRecipeKnown("treated_leather"), sim.IsRecipeKnown(Cap), sim.IsRecipeKnown(RecipeContent.Old)), Is.EqualTo((true, false, false)));
            Assert.That(Learned(sim), Is.Empty);
        }

        [Test]
        public void FromStash_StackOfTwo_LosesOne()
        {
            using var sim = NewWorld();
            sim.Put(Stash(sim), 0, CapPage, 2);

            sim.LearnRecipe(Stash(sim), 0);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertLearned(sim, Cap);
            AssertHolds(sim, Stash(sim), 0, 1);
            Assert.That(sim.Events<RecipeLearnedEvent>().Select(learned => learned.RecipeId), Is.EqualTo(new[] { new ContentId(Cap) }));
            sim.Tick();
            Assert.That(sim.CountEntitiesWith<RecipeLearnedEvent>(), Is.Zero, "for one tick");
        }

        [Test]
        public void FromBag_InTheVillage_LastOne_SlotEmpties()
        {
            using var sim = NewWorld();
            var bag = sim.InventoryOf(sim.Hire("a", "warrior"));
            sim.Put(bag, 3, CapPage, 1);

            sim.LearnRecipe(bag, 3);

            AssertLearned(sim, Cap);
            Assert.That(sim.SeenStack(bag, 3).IsEmpty, Is.True);
        }

        [Test]
        public void FromBag_OutInALocation()
        {
            using var sim = NewWorld();
            var bag = sim.InventoryOf(sim.HireInArena());
            sim.Put(bag, 0, CapPage, 2);

            sim.LearnRecipe(bag, 0);

            AssertLearned(sim, Cap);
            AssertHolds(sim, bag, 0, 1);
        }

        [Test]
        public void FromLockedSlot_TheRestStaysLocked([Values] bool isStash)
        {
            using var sim = NewWorld();
            var container = isStash ? Stash(sim) : sim.InventoryOf(sim.Hire("a", "warrior"));
            sim.Put(container, 0, CapPage, 2, isLocked: true);

            sim.LearnRecipe(container, 0);

            AssertLearned(sim, Cap);
            AssertHolds(sim, container, 0, 1);
            Assert.That(sim.SeenStack(container, 0).IsLocked, Is.True);
        }

        [Test]
        public void Refused_NoContainer()
        {
            using var sim = NewWorld();
            var before = new Belongings(sim);
            var gone = sim.EntityManager.CreateEntity();
            sim.EntityManager.DestroyEntity(gone);

            Learn(sim, sim.InventoryOf(gone), 0, CapPage);

            AssertRefused(sim, before, "Item container does not exist.");
        }

        /// <summary>The dead character comes before the slot: its bag isn't even looked into.</summary>
        [Test]
        public void Refused_DeadCharacter([Values] bool isSlotEmpty)
        {
            using var sim = NewWorld();
            var bag = sim.InventoryOf(sim.CreateDeadMember());
            if (!isSlotEmpty)
            {
                sim.Put(bag, 0, CapPage, 2);
            }

            var before = new Belongings(sim);

            Learn(sim, bag, 0, CapPage);

            AssertRefused(sim, before, ItemRefusals.DeadCharacter);
        }

        [TestCase("")]
        [TestCase("leather")]
        [TestCase(RecipeContent.ShieldPage)]
        public void Refused_SlotHoldsAnotherItem(string held)
        {
            using var sim = NewWorld();
            if (held.Length > 0)
            {
                sim.Put(Stash(sim), 0, held, 2);
            }

            var before = new Belongings(sim);

            Learn(sim, Stash(sim), 0, CapPage);

            AssertRefused(sim, before, "The slot no longer holds that item.");
        }

        [TestCase("leather")]
        [TestCase("rare_spellbook")]
        public void Refused_ItemTeachesNoRecipe(string item)
        {
            using var sim = NewWorld();
            sim.Put(Stash(sim), 0, item, 2);
            var before = new Belongings(sim);

            sim.LearnRecipe(Stash(sim), 0);

            AssertRefused(sim, before, "This item teaches no recipe.");
        }

        [Test]
        public void Refused_KnownAlready()
        {
            using var sim = NewWorld();
            sim.Put(Stash(sim), 0, CapPage, 2);
            sim.LearnRecipe(Stash(sim), 0);
            var before = new Belongings(sim);

            sim.LearnRecipe(Stash(sim), 0);

            before.AssertRefused("You know this recipe already.");
            AssertLearned(sim, Cap);
            Assert.That(sim.CountEntitiesWith<RecipeLearnedEvent>(), Is.Zero);
        }

        /// <summary>A window's read of the stash or of the recipes doesn't start over for a click that took nothing.</summary>
        [Test]
        public void Refused_ChangeVersionsUnchanged()
        {
            using var sim = NewWorld();
            sim.Put(Stash(sim), 0, CapPage, 2);
            sim.LearnRecipe(Stash(sim), 0);
            // Not through sim.LearnRecipe: the test world's own read of the slots writes.
            Queue(sim, Stash(sim), 0, CapPage);
            uint stash = sim.ChangeVersionOf<InventorySlot>(sim.Stash);
            uint learned = sim.ChangeVersionOf<LearnedRecipe>(LearnedEntity(sim));

            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { CraftRefusals.AlreadyKnown }), "precondition");
            Assert.That((sim.ChangeVersionOf<InventorySlot>(sim.Stash), sim.ChangeVersionOf<LearnedRecipe>(LearnedEntity(sim))), Is.EqualTo((stash, learned)));
        }

        /// <summary>Review Focus 2: the lower slot's is used up, whichever was clicked first.</summary>
        [Test]
        public void TwoStacksInOneTick_OneIsUsedUp([Values] bool isLowerFirst)
        {
            using var sim = NewWorld();
            sim.Put(Stash(sim), 0, CapPage, 1);
            sim.Put(Stash(sim), 1, CapPage, 1);
            Queue(sim, Stash(sim), isLowerFirst ? 0 : 1, CapPage);

            Learn(sim, Stash(sim), isLowerFirst ? 1 : 0, CapPage);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { CraftRefusals.AlreadyKnown }));
            AssertLearned(sim, Cap);
            Assert.That(sim.SeenStack(Stash(sim), 0).IsEmpty, Is.True);
            AssertHolds(sim, Stash(sim), 1, 1);
        }

        /// <summary>Review Focus 2: a double click on one slot uses up one; the second finds the recipe known, or the slot empty.</summary>
        [TestCase(2, "You know this recipe already.")]
        [TestCase(1, "The slot no longer holds that item.")]
        public void DoubleClickInOneTick_OneIsUsedUp(int count, string reason)
        {
            using var sim = NewWorld();
            sim.Put(Stash(sim), 0, CapPage, count);
            Queue(sim, Stash(sim), 0, CapPage);

            Learn(sim, Stash(sim), 0, CapPage);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { reason }));
            AssertLearned(sim, Cap);
            Assert.That(sim.CountOf(sim.Stash, CapPage), Is.EqualTo(count - 1));
        }

        /// <summary>The stash's item is used up before a character's, whichever was clicked first.</summary>
        [Test]
        public void StashAndBagInOneTick_TheStashsIsUsedUp([Values] bool isStashFirst)
        {
            using var sim = NewWorld();
            var bag = sim.InventoryOf(sim.Hire("a", "warrior"));
            sim.Put(Stash(sim), 0, "leather", 1);
            sim.Put(Stash(sim), 1, CapPage, 1);
            sim.Put(bag, 0, CapPage, 1);
            Queue(sim, isStashFirst ? Stash(sim) : bag, isStashFirst ? 1 : 0, CapPage);

            Learn(sim, isStashFirst ? bag : Stash(sim), isStashFirst ? 0 : 1, CapPage);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { CraftRefusals.AlreadyKnown }));
            AssertLearned(sim, Cap);
            Assert.That(sim.CountOf(sim.Stash, CapPage), Is.Zero);
            AssertHolds(sim, bag, 0, 1);
        }

        /// <summary>Review Focus 2: the one hired first uses up its item, whichever clicked first.</summary>
        [Test]
        public void TwoCharactersInOneTick_OneIsUsedUp([Values] bool isElderFirst)
        {
            using var sim = NewWorld();
            var elder = sim.InventoryOf(sim.Hire("a", "warrior"));
            var younger = sim.InventoryOf(sim.Hire("b", "warrior"));
            sim.Put(elder, 5, CapPage, 1);
            sim.Put(younger, 0, CapPage, 1);
            Queue(sim, isElderFirst ? elder : younger, isElderFirst ? 5 : 0, CapPage);

            Learn(sim, isElderFirst ? younger : elder, isElderFirst ? 0 : 5, CapPage);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { CraftRefusals.AlreadyKnown }));
            AssertLearned(sim, Cap);
            Assert.That(sim.SeenStack(elder, 5).IsEmpty, Is.True);
            AssertHolds(sim, younger, 0, 1);
        }

        [Test]
        public void TwoRecipesInOneTick_BothLearned()
        {
            using var sim = NewWorld();
            sim.Put(Stash(sim), 0, CapPage, 1);
            sim.Put(Stash(sim), 1, RecipeContent.ShieldPage, 1);
            Queue(sim, Stash(sim), 1, RecipeContent.ShieldPage);

            Learn(sim, Stash(sim), 0, CapPage);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertLearned(sim, Cap, RecipeContent.Shield);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.Zero);
        }

        /// <summary>Review Focus 4: learning needs no room.</summary>
        [TestCase(2)]
        [TestCase(1)]
        public void StashFullOrOverCapacity_Learns(int capacity)
        {
            using var sim = NewWorld(capacity);
            sim.Put(Stash(sim), 0, CapPage, 2);
            sim.Put(Stash(sim), 1, "leather_cap", 1);

            sim.LearnRecipe(Stash(sim), 0);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertLearned(sim, Cap);
            AssertHolds(sim, Stash(sim), 0, 1);
            Assert.That(sim.CountOf(sim.Stash, "leather_cap"), Is.EqualTo(1));
        }

        [Test]
        public void BagFull_Learns()
        {
            using var sim = NewWorld();
            var hero = sim.Hire("a", "warrior");
            var bag = sim.InventoryOf(hero);
            int slots = sim.EntityManager.GetBuffer<InventorySlot>(hero).Length;
            sim.Put(bag, 0, CapPage, 2);
            for (int slot = 1; slot < slots; slot++)
            {
                sim.Put(bag, slot, "leather_cap", 1);
            }

            sim.LearnRecipe(bag, 0);

            AssertLearned(sim, Cap);
            AssertHolds(sim, bag, 0, 1);
        }

        [Test]
        public void LearnedAndCraftedInOneTick()
        {
            using var sim = NewWorld();
            sim.Put(Stash(sim), 0, CapPage, 1);
            sim.Put(Stash(sim), 1, "leather", 1);
            sim.Queue(new CraftItemRequest { RecipeId = new ContentId(Cap), Times = 1 });

            Learn(sim, Stash(sim), 0, CapPage);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertLearned(sim, Cap);
            Assert.That(sim.CountOf(sim.Stash, "leather_cap"), Is.EqualTo(1));
        }

        /// <summary>Not learned comes before the count and the ingredients.</summary>
        [Test]
        public void Craft_NotLearned_Refused([Values(0, 1, 2)] int times)
        {
            using var sim = NewWorld();
            sim.Put(Stash(sim), 0, "leather", 1);
            var before = new Belongings(sim);

            sim.Craft(Cap, times);

            before.AssertRefused("This recipe isn't learned.");
            Assert.That(sim.CountEntitiesWith<ItemCraftedEvent>(), Is.Zero);
        }

        private SimTestWorld NewWorld(int? stashCapacity = null)
        {
            return new SimTestWorld(new RecipeContent().Create(), ticks: 1, stashCapacity: stashCapacity);
        }

        private ItemContainerRef Stash(SimTestWorld sim)
        {
            return sim.InventoryOf(sim.Stash);
        }

        /// <summary>A request that names this item, whatever the slot holds, for the next tick.</summary>
        private void Queue(SimTestWorld sim, ItemContainerRef container, int slot, string item)
        {
            sim.Queue(new LearnRecipeRequest { Container = container, Slot = slot, ItemId = new ContentId(item) });
        }

        private void Learn(SimTestWorld sim, ItemContainerRef container, int slot, string item)
        {
            Queue(sim, container, slot, item);
            sim.Tick();
        }

        private void AssertRefused(SimTestWorld sim, Belongings before, string reason)
        {
            before.AssertRefused(reason);
            Assert.That(Learned(sim), Is.Empty);
            Assert.That(sim.CountEntitiesWith<RecipeLearnedEvent>(), Is.Zero);
            Assert.That(sim.CountEntitiesWith<LearnRecipeRequest>(), Is.Zero, "handled");
        }

        /// <summary>Exactly these were learned, each once, and count as known.</summary>
        private void AssertLearned(SimTestWorld sim, params string[] recipes)
        {
            Assert.That(Learned(sim), Is.EquivalentTo(recipes.Select(key => new ContentId(key))));
            Assert.That(recipes.Where(key => !sim.IsRecipeKnown(key)), Is.Empty, "known");
        }

        private ContentId[] Learned(SimTestWorld sim)
        {
            return sim.EntityManager.GetBuffer<LearnedRecipe>(LearnedEntity(sim), true).AsNativeArray().ToArray().Select(learned => learned.RecipeId).ToArray();
        }

        private Entity LearnedEntity(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LearnedRecipes>());
            return query.GetSingletonEntity();
        }

        private void AssertHolds(SimTestWorld sim, ItemContainerRef container, int slot, int count)
        {
            var stack = sim.SeenStack(container, slot);
            Assert.That((stack.ItemId, stack.Count), Is.EqualTo((new ContentId(CapPage), count)));
        }
    }
}
