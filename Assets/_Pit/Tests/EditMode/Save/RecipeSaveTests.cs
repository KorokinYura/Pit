using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using Pit.Tests.Support;

namespace Pit.Tests.Save
{
    /// <summary>The learned recipes in a save, and a save from before recipes were learned.</summary>
    public sealed class RecipeSaveTests
    {
        private readonly SaveWriter _writer = new SaveWriter();
        private readonly SaveSerializer _serializer = new SaveSerializer();
        private readonly SaveLoader _loader = new SaveLoader();
        private readonly SaveStates _states = new SaveStates();

        [Test]
        public void LearnedRecipes_RoundTrip()
        {
            var save = SaveOf(new RecipeContent().Create(), original =>
            {
                original.Hire("a", "warrior");
                var stash = original.InventoryOf(original.Stash);
                original.Put(stash, 0, RecipeContent.CapPage, 2);
                original.Put(stash, 1, RecipeContent.ShieldPage, 2);
                original.LearnRecipe(stash, 0);
                original.LearnRecipe(stash, 1);
            });
            Assert.That(save.LearnedRecipes, Is.EqualTo(new[] { Id(RecipeContent.Cap), Id(RecipeContent.Shield) }.OrderBy(id => id)), "ordered");

            using var sim = Loaded(_serializer.Serialize(save), new RecipeContent().Create(), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(Known(sim), Is.EqualTo(new[] { RecipeContent.Cap, RecipeContent.Shield }));
            Assert.That(_writer.Write(sim.World).LearnedRecipes, Is.EqualTo(save.LearnedRecipes));
        }

        /// <summary>An empty list knows nothing: not the old recipe either.</summary>
        [Test]
        public void NothingLearned_RoundTrip()
        {
            var save = SaveOf(new RecipeContent().Create(), original => original.Hire("a", "warrior"));
            Assert.That(save.LearnedRecipes, Is.Not.Null.And.Empty);

            using var sim = Loaded(_serializer.Serialize(save), new RecipeContent().Create(), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(Known(sim), Is.Empty);
        }

        /// <summary>Review Focus 1: without the field, a save with a character knows what was in the game then.</summary>
        [Test]
        public void SaveWithoutTheField_WithCharacters_KnowsTheOldRecipe()
        {
            string json = WithoutTheField(SaveOf(new RecipeContent().Create(), original => original.Hire("a", "warrior")));

            using var sim = Loaded(json, new RecipeContent().Create(), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(Known(sim), Is.EqualTo(new[] { RecipeContent.Old }));
        }

        /// <summary>Without a character it begins a new game, whatever it lists.</summary>
        [Test]
        public void SaveWithoutCharacters_KnowsNothing([Values] bool hasList)
        {
            var save = new SaveGame { RandomState = 1, LearnedRecipes = hasList ? new List<int> { Id(RecipeContent.Cap) } : null };

            using var sim = Loaded(_serializer.Serialize(save), new RecipeContent().Create(), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(Known(sim), Is.Empty);
        }

        [Test]
        public void UnknownRecipe_SkippedWithWarning_RepeatedOneWithout()
        {
            var save = SaveOf(new RecipeContent().Create(), original => original.Hire("a", "warrior"));
            save.LearnedRecipes = new List<int> { Id(RecipeContent.Cap), Id("no_such_recipe"), Id(RecipeContent.Cap) };

            using var sim = Loaded(_serializer.Serialize(save), new RecipeContent().Create(), out var report);

            Assert.That(report.Warnings, Has.Count.EqualTo(1));
            Assert.That(report.Warnings[0], Does.Contain(Id("no_such_recipe").ToString()));
            Assert.That(_writer.Write(sim.World).LearnedRecipes, Is.EqualTo(new[] { Id(RecipeContent.Cap) }), "once");
        }

        /// <summary>Content may make a learned recipe known from the start: it loads silently and is listed no more.</summary>
        [Test]
        public void RecipeKnownFromTheStart_NotListedAgain([Values] bool isOldSave)
        {
            var content = new RecipeContent().Create();
            content.Recipes.Single(recipe => recipe.Key == RecipeContent.Old).IsKnownFromStart = true;
            var save = SaveOf(new RecipeContent().Create(), original => original.Hire("a", "warrior"));
            save.LearnedRecipes = isOldSave ? null : new List<int> { Id(RecipeContent.Old), Id(RecipeContent.Cap) };

            using var sim = Loaded(_serializer.Serialize(save), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.IsRecipeKnown(RecipeContent.Old), Is.True);
            Assert.That(_writer.Write(sim.World).LearnedRecipes, Is.EqualTo(isOldSave ? new int[0] : new[] { Id(RecipeContent.Cap) }));
        }

        /// <summary>
        /// Review Focus 1 on the shipped content: the long sword's recipe is known, an enhanced one stays in its slot and gives
        /// what one gives today, and one it sold comes back for the price it was sold for.
        /// </summary>
        [Test]
        public void ShippedSaveFromBeforeRecipes_KeepsItsSwordItsSaleAndItsRecipe()
        {
            const int oldPrice = 777;
            ulong held = 0;
            int bareAttack = 0;
            int attack = 0;
            var save = SaveOf(new ShippedContent().Create(), original =>
            {
                var hero = original.Hire("a", "warrior");
                var mainHand = original.EquipmentOf(hero);
                original.CreateItemContainers().Set(mainHand, 0, default);
                original.EntityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
                original.Tick();
                bareAttack = original.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack;
                var sword = _states.CreateInstance(original, "long_sword", 2);
                held = original.EntityManager.GetComponentData<PersistentId>(sword).Value;
                original.Put(mainHand, 0, "long_sword", 1, instance: sword);
                original.EntityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
                original.Tick();
                attack = original.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack;
            });
            Assert.That(attack, Is.GreaterThan(bareAttack), "precondition: the sword counts");
            save.Buyback.Add(new BuybackRecord { ItemId = Id("long_sword"), Count = 1, Price = oldPrice });
            save.Gold = 1000;

            using var sim = Loaded(WithoutTheField(save), new ShippedContent().Create(), out var report);
            sim.Tick();

            Assert.That(report.Warnings, Is.Empty);
            var again = _writer.Write(sim.World);
            var worn = again.Characters[0].Equipment.Single(slot => slot.Slot == 0);
            Assert.That((worn.ItemId, worn.InstanceId), Is.EqualTo((Id("long_sword"), held)));
            Assert.That(again.Instances.Single(instance => instance.Id == held).EnhancementLevel, Is.EqualTo(2));
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(sim.FindCharacter("a")).Value.Attack, Is.EqualTo(attack));
            Assert.That(again.LearnedRecipes, Is.EqualTo(new[] { Id("long_sword") }));

            sim.Buyback(0);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That((sim.Gold, sim.CountOf(sim.Stash, "long_sword")), Is.EqualTo((1000L - oldPrice, 1)));
        }

        private SaveGame SaveOf(ContentDefinitions content, Action<SimTestWorld> fill)
        {
            using var original = new SimTestWorld(content, ticks: 1);
            fill(original);
            return _writer.Write(original.World);
        }

        /// <summary>The save as the game wrote it before recipes were learned.</summary>
        private string WithoutTheField(SaveGame save)
        {
            var json = JObject.Parse(_serializer.Serialize(save));
            json.Remove(nameof(SaveGame.LearnedRecipes));
            return json.ToString();
        }

        private SimTestWorld Loaded(string json, ContentDefinitions content, out SaveLoadReport report)
        {
            var sim = new SimTestWorld(content, ticks: 1);
            try
            {
                report = _loader.Load(sim.World, _serializer.Deserialize(json));
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        /// <summary>The known ones of <see cref="RecipeContent"/>'s own recipes.</summary>
        private string[] Known(SimTestWorld sim)
        {
            return new[] { RecipeContent.Cap, RecipeContent.Shield, RecipeContent.Old }.Where(sim.IsRecipeKnown).ToArray();
        }

        private int Id(string key)
        {
            return new ContentId(key).Value;
        }
    }
}
