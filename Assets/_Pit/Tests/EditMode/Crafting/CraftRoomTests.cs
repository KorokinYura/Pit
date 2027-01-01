using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Crafting
{
    /// <summary>
    /// The craft rule's room, over the simulation's InventoryEditor and the forge's StashCounts alike, against what taking
    /// the ingredients and adding the result really does and against what CraftItemSystem does, for every number of runs the
    /// ingredients allow. Small stacks: 10 leather, 3 treated leather, 4 coal; a long sword takes a slot each.
    /// </summary>
    public sealed class CraftRoomTests
    {
        private const string Refine = "treated_leather";
        private const string Sword = "long_sword";
        /// <summary>3 leather and 1 coal into 4 leather: the result is an ingredient too.</summary>
        private const string Regrow = "regrow";
        /// <summary>2 leather and 3 coal into 4 treated leather.</summary>
        private const string Bundle = "bundle";

        private SimTestWorld _sim = null!;
        private StashCounts _counts = null!;
        private Entity _scratch;

        [SetUp]
        public void SetUp()
        {
            var content = new TestContent().Create();
            content.Items.Find(item => item.Key == "leather").MaxStack = 10;
            content.Items.Find(item => item.Key == "treated_leather").MaxStack = 3;
            content.Items.Find(item => item.Key == "coal").MaxStack = 4;
            content.Recipes.Add(Recipe(Regrow, "leather", 4, ("leather", 3), ("coal", 1)));
            content.Recipes.Add(Recipe(Bundle, "treated_leather", 4, ("leather", 2), ("coal", 3)));
            _sim = new SimTestWorld(content, ticks: 1);
            _counts = new StashCounts(_sim.World);
            _scratch = _sim.EntityManager.CreateEntity(typeof(InventorySlot));
        }

        [TearDown]
        public void TearDown()
        {
            _sim.Dispose();
        }

        [Test]
        public void Room_ForThreeOfTenSwords()
        {
            AssertAgrees(new[] { Slot("long_sword_blade", 11), Slot("iron_ore", 31), Slot("crystal", 101), Slot("coal", 99) }, 7, Sword, "1 2 3");
        }

        /// <summary>Each coal stack the runs empty is a sword's slot.</summary>
        [Test]
        public void Room_EmptiedStacksTakeSwords()
        {
            var stash = new[] { Slot("long_sword_blade", 11), Slot("iron_ore", 31), Slot("coal", 4), Slot("coal", 4), Slot("coal", 4), Slot("coal", 4), Slot("coal", 4), Slot("coal", 1), Slot("crystal", 101) };

            // Two coal a run: the last coal stack goes with the first run, the next ones with the third, the fifth, the seventh and the ninth.
            AssertAgrees(stash, stash.Length, Sword, "1");
            AssertAgrees(stash, stash.Length + 3, Sword, "1 2 3 4 5 6 7");
        }

        /// <summary>One run leaves the stack, two empty it.</summary>
        [Test]
        public void Room_FewerDontFit_MoreDo()
        {
            AssertAgrees(new[] { Slot("leather", 10) }, 1, Refine, "2");
            AssertAgrees(new[] { Slot("leather_cap", 1), Slot("leather", 10), Slot("leather", 10), Slot("leather", 6) }, 4, Refine, "2 3 4 5");
        }

        [Test]
        public void Room_Full_NoStackEmptied_None()
        {
            AssertAgrees(new[] { Slot("leather_cap", 1), Slot("leather", 9) }, 2, Refine, "");
        }

        /// <summary>The result's own stack takes 2 of it, then a slot is needed; an emptied stack gives one.</summary>
        [Test]
        public void Room_ResultStackPartlyFilled()
        {
            AssertAgrees(new[] { Slot("treated_leather", 1), Slot("leather", 10), Slot("leather", 10) }, 3, Refine, "1 2 3 4");
            AssertAgrees(new[] { Slot("treated_leather", 1), Slot("leather", 99) }, 2, Refine, "1 2");
        }

        /// <summary>Over its capacity the stash takes back as many slots as the craft frees, and no more.</summary>
        [Test]
        public void Room_OverCapacity()
        {
            AssertAgrees(new[] { Slot("leather_cap", 1), Slot("rusty_sword", 1), Slot("leather", 8) }, 1, Refine, "");
            AssertAgrees(new[] { Slot("leather_cap", 1), Slot("leather", 10), Slot("leather", 5) }, 1, Refine, "1 2 3");
            AssertAgrees(new[] { Slot("treated_leather", 2), Slot("leather", 99), Slot("rusty_sword", 1) }, 1, Refine, "1");
        }

        /// <summary>Holes are room; a locked stack is taken and topped up, an enhanced one neither.</summary>
        [Test]
        public void Room_Holes_LockedAndInstancedStacks()
        {
            var locked = Slot("treated_leather", 2);
            locked.IsLocked = true;
            var lockedLeather = Slot("leather", 5);
            lockedLeather.IsLocked = true;
            var instanced = Slot("treated_leather", 1);
            instanced.Instance = _sim.EntityManager.CreateEntity();
            var instancedLeather = Slot("leather", 10);
            instancedLeather.Instance = instanced.Instance;

            AssertAgrees(new[] { locked, default, instanced, default, lockedLeather, Slot("leather", 99), instancedLeather }, 6, Refine, "1 2 3 4");
        }

        [Test]
        public void Room_ResultIsAnIngredient()
        {
            AssertAgrees(new[] { Slot("leather", 10), Slot("coal", 4) }, 2, Regrow, "");
            AssertAgrees(new[] { Slot("leather", 7), Slot("coal", 99) }, 2, Regrow, "1 2");
        }

        [Test]
        public void RunsOf_NoRoomOrNoIngredients_Zero()
        {
            AssertAgrees(new[] { Slot("leather_cap", 1) }, 1, Refine, "");
            AssertAgrees(new InventorySlot[0], 5, Refine, "");
        }

        /// <summary>Random small stashes, with holes and over their capacity too: both sources against the real taking and adding.</summary>
        [Test]
        public void Room_RandomStashes_AgreesWithTakingAndAdding()
        {
            var random = new System.Random(12345);
            var items = new[] { ("leather", 10), ("coal", 4), ("treated_leather", 3), ("leather_cap", 1) };
            int nonMonotonic = 0;
            for (int n = 0; n < 600; n++)
            {
                var stash = new InventorySlot[random.Next(1, 14)];
                for (int slot = 0; slot < stash.Length; slot++)
                {
                    var (item, most) = items[random.Next(items.Length)];
                    stash[slot] = random.Next(6) == 0 ? default : Slot(item, random.Next(1, most + 1));
                }

                int capacity = random.Next(1, 16);
                foreach (string recipe in new[] { Refine, Regrow, Bundle })
                {
                    var fitting = AssertRuleAgrees(stash, capacity, recipe);
                    nonMonotonic += fitting.Count > 0 && fitting.Count < fitting.Max() ? 1 : 0;
                }
            }

            Assert.That(nonMonotonic, Is.GreaterThan(20), "precondition: stashes where more runs fit and fewer don't");
        }

        /// <summary>The rule, over both sources, and the system for every number of runs; the runs that fit are these.</summary>
        private void AssertAgrees(InventorySlot[] stash, int capacity, string recipe, string expected)
        {
            var fitting = AssertRuleAgrees(stash, capacity, recipe);
            Assert.That(string.Join(" ", fitting), Is.EqualTo(expected), "the runs that fit");
            int runs = RunsOfIngredients(stash, recipe);
            for (int times = 1; times <= runs; times++)
            {
                Write(_sim.Stash, stash);

                _sim.Craft(recipe, times);

                var made = Read(_sim.Stash);
                if (fitting.Contains(times))
                {
                    Assert.That(_sim.RejectionReasons(), Is.Empty, $"{times} runs");
                    Assert.That(made, Is.EqualTo(TakeAndAdd(stash, capacity, recipe, times, out _)), $"{times} runs");
                }
                else
                {
                    Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { CraftRefusals.StashFull }), $"{times} runs");
                    Assert.That(made, Is.EqualTo(stash), $"{times} runs: nothing taken");
                }
            }
        }

        /// <summary>The runs that fit, as taking the ingredients and adding the result has it, which the rule must say too.</summary>
        private List<int> AssertRuleAgrees(InventorySlot[] stash, int capacity, string recipeKey)
        {
            int runs = RunsOfIngredients(stash, recipeKey);
            var fitting = Enumerable.Range(1, runs).Where(times =>
            {
                TakeAndAdd(stash, capacity, recipeKey, times, out bool fits);
                return fits;
            }).ToList();

            _sim.SetSingleton(new SharedStash { Capacity = capacity });
            Write(_sim.Stash, stash);
            // So StashCounts keeps what it counts, as in a frame after a tick.
            _sim.Tick();
            _ = _counts.Version;
            ref var recipe = ref Content.Value.Recipes[Content.Value.FindRecipe(new ContentId(recipeKey))];
            var simulation = new CraftRule<InventoryEditor>(new InventoryEditor(_sim.EntityManager.GetBuffer<InventorySlot>(_sim.Stash, true), Content, capacity));
            var forge = new CraftRule<StashCounts>(_counts);
            string about = $"{recipeKey}, capacity {capacity}, {string.Join(", ", stash.Select(slot => $"{slot.ItemId.Value} {slot.Count}"))}";
            for (int times = 1; times <= runs; times++)
            {
                Assert.That(simulation.Fits(ref recipe, times), Is.EqualTo(fitting.Contains(times)), $"{times} runs, the editor: {about}");
                Assert.That(forge.Fits(ref recipe, times), Is.EqualTo(fitting.Contains(times)), $"{times} runs, the counts: {about}");
                int most = fitting.LastOrDefault(fit => fit <= times);
                Assert.That(simulation.RunsOf(ref recipe, times), Is.EqualTo(most), $"of at most {times}, the editor: {about}");
                Assert.That(forge.RunsOf(ref recipe, times), Is.EqualTo(most), $"of at most {times}, the counts: {about}");
            }

            Assert.That(simulation.RunsOf(ref recipe), Is.EqualTo(fitting.LastOrDefault()), about);
            Assert.That(forge.RunsOf(ref recipe), Is.EqualTo(fitting.LastOrDefault()), about);
            return fitting;
        }

        private BlobAssetReference<ContentBlob> Content => _sim.GetSingleton<ContentDatabase>().Blob;

        /// <summary>What the stash is after the ingredients are out and as much of the result as fits is in.</summary>
        private InventorySlot[] TakeAndAdd(InventorySlot[] stash, int capacity, string recipeKey, int times, out bool fits)
        {
            Write(_scratch, stash);
            ref var recipe = ref Content.Value.Recipes[Content.Value.FindRecipe(new ContentId(recipeKey))];
            var editor = new InventoryEditor(_sim.EntityManager.GetBuffer<InventorySlot>(_scratch), Content, capacity);
            for (int n = 0; n < recipe.Ingredients.Length; n++)
            {
                editor.TryRemove(recipe.Ingredients[n].ItemId, recipe.Ingredients[n].Count * times);
            }

            fits = editor.TryAdd(recipe.ResultItemId, recipe.ResultCount * times) == recipe.ResultCount * times;
            return Read(_scratch);
        }

        private int RunsOfIngredients(InventorySlot[] stash, string recipeKey)
        {
            ref var recipe = ref Content.Value.Recipes[Content.Value.FindRecipe(new ContentId(recipeKey))];
            int runs = int.MaxValue;
            for (int n = 0; n < recipe.Ingredients.Length; n++)
            {
                var item = recipe.Ingredients[n].ItemId;
                int held = stash.Where(slot => slot.ItemId == item && slot.Instance == Entity.Null).Sum(slot => slot.Count);
                runs = System.Math.Min(runs, held / recipe.Ingredients[n].Count);
            }

            return runs;
        }

        private void Write(Entity owner, InventorySlot[] slots)
        {
            var buffer = _sim.EntityManager.GetBuffer<InventorySlot>(owner);
            using var written = new NativeArray<InventorySlot>(slots, Allocator.Temp);
            buffer.CopyFrom(written);
        }

        private InventorySlot[] Read(Entity owner)
        {
            return _sim.EntityManager.GetBuffer<InventorySlot>(owner, true).AsNativeArray().ToArray();
        }

        private InventorySlot Slot(string item, int count)
        {
            return new InventorySlot { ItemId = new ContentId(item), Count = count };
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
    }
}
