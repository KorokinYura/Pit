using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Presentation.Input;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Windowing;
using UnityEditor;
using UnityEngine;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The shipped training (new-game-and-tutorial.md): its chain, that the kills it asks for reach level 5, that its gold pays for one skill
    /// at each of the levels 2, 3 and 4 for every starter class, and that the plate has the controls of each step.
    /// </summary>
    public sealed class ShippedTrainingTests
    {
        private static readonly string[] Chain =
        {
            "report_to_the_sergeant", "straw_man", "rats_in_the_stores", "worth_teaching", "without_thinking", "no_water_today", "nothing_stays_buried", "fat_on_our_bread", "the_rat_king", "something_to_hold", "two_is_a_company",
        };

        private readonly ContentDefinitions _content = new ShippedContent().Create();
        private readonly UiConfig _config = AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath);

        /// <summary>The sergeant's nine in the outpost, then the quartermaster's, whom nobody meets.</summary>
        [Test]
        public void Chain_InOrder_TheSergeantsThenOdos()
        {
            Assert.That(Training().Select(quest => quest.Key), Is.EqualTo(Chain));
            Assert.That(Training().Select(quest => quest.Giver).Distinct(), Is.EqualTo(new[] { "sergeant_bruna", null }));
            Assert.That(Training().Count(quest => quest.Giver != null), Is.EqualTo(9));
            Assert.That(Training().SelectMany(quest => quest.Objectives.Select(objective => (quest.Key, objective.Kind, objective.Enemy ?? objective.Item ?? objective.Npc, objective.Location))), Is.EqualTo(new[]
            {
                (Chain[0], QuestObjectiveKind.TalkTo, "sergeant_bruna", null),
                (Chain[1], QuestObjectiveKind.HitEnemy, "training_dummy", null),
                (Chain[2], QuestObjectiveKind.Kill, "rat", null),
                (Chain[3], QuestObjectiveKind.WearItem, "cloth_cloak", null),
                (Chain[3], QuestObjectiveKind.ReachLevel, null, null),
                (Chain[3], QuestObjectiveKind.LearnSkill, null, null),
                (Chain[4], QuestObjectiveKind.Kill, "rat", null),
                (Chain[4], QuestObjectiveKind.Autobattle, null, null),
                (Chain[5], QuestObjectiveKind.Kill, "viper", null),
                (Chain[6], QuestObjectiveKind.Kill, "fox", null),
                (Chain[7], QuestObjectiveKind.Kill, "big_rat", null),
                (Chain[8], QuestObjectiveKind.Kill, "rat_king", (string?)"cellar"),
                (Chain[9], QuestObjectiveKind.Craft, "kings_fang", null),
                (Chain[10], QuestObjectiveKind.Hire, null, null),
                (Chain[10], QuestObjectiveKind.Visit, null, "fields"),
            }));
        }

        /// <summary>The cloak comes with the claim before the step that asks to wear it, the king's claim opens the village and gives what a weapon of his fang takes, and the craft opens the fields.</summary>
        [Test]
        public void Rewards_TheCloakInTime_TheKingOpensTheVillage_TheCraftTheFields()
        {
            Assert.That(Quest(2).RewardItems.Select(reward => reward.Item), Is.EqualTo(new[] { "cloth_cloak" }));
            Assert.That(Quest(8).RewardItems.Select(reward => (reward.Item, reward.Count)), Is.EqualTo(new[] { ("kings_fang", 1), ("iron_ore", 2), ("leather", 2) }));
            Assert.That(Quest(8).OpensLocations, Is.EqualTo(new[] { "hub" }));
            Assert.That(Quest(9).OpensLocations, Is.EqualTo(new[] { "fields" }));
            Assert.That(_content.Quests.SelectMany(quest => quest.OpensLocations), Has.None.EqualTo("field"), "the old field is of the old saves");
            Assert.That(Training().Take(8).SelectMany(quest => quest.OpensLocations), Is.Empty);
        }

        /// <summary>The free hire comes before the step that asks for a companion, and only there; the last claim pays for the way on. [Yura]</summary>
        [Test]
        public void Rewards_TheFreeHireInTime_ThenGoldAndPotions()
        {
            Assert.That(_content.Quests.Where(quest => quest.RewardFreeHires > 0).Select(quest => (quest.Key, quest.RewardFreeHires)), Is.EqualTo(new[] { (Chain[9], 1) }));
            Assert.That(Quest(10).Objectives.Select(objective => objective.Count), Is.EqualTo(new[] { 2, 2 }));
            Assert.That(Quest(10).RewardGold, Is.EqualTo(300));
            Assert.That(Quest(10).RewardItems.Select(reward => (reward.Item, reward.Count)), Is.EqualTo(new[] { ("heal_potion", 5) }));
            Assert.That(Quest(10).OpensLocations, Is.Empty);
        }

        /// <summary>The kills asked for, without one more: level 5 before the king. [Yura]</summary>
        [Test]
        public void Kills_ReachLevelFive()
        {
            Assert.That(LevelAt(Training().Take(8).Sum(Experience)), Is.EqualTo(5));
        }

        /// <summary>
        /// Every class can learn a skill in step 4 and at the claims of steps 6 and 7: it has the level, and the gold the training
        /// gave so far pays for one skill at each level.
        /// </summary>
        [Test]
        public void EveryStarterClass_PaysForASkillAtLevels2To4([Values("warrior", "archer", "elemental_mage")] string classKey)
        {
            var learnable = _content.Classes.Find(candidate => candidate.Key == classKey).Learnable;
            // In step 4 the level is asked for.
            Assert.That(LevelAt(Training().Take(6).Sum(Experience)), Is.GreaterThanOrEqualTo(3));
            Assert.That(LevelAt(Training().Take(7).Sum(Experience)), Is.GreaterThanOrEqualTo(4));
            long spent = 0;
            foreach (var (level, steps) in new[] { (2, 3), (3, 6), (4, 7) })
            {
                var skills = learnable.Where(skill => skill.Level == level && string.IsNullOrEmpty(skill.Book)).ToList();
                Assert.That(skills, Is.Not.Empty, $"a skill of level {level}");
                spent += skills.Min(skill => skill.GoldCost);
                Assert.That(Training().Take(steps).Sum(quest => quest.RewardGold), Is.GreaterThanOrEqualTo(spent), $"level {level}");
            }
        }

        /// <summary>
        /// Nothing a class can learn in step 4 needs other gear than it starts with: the shops are closed there, and the gold is enough for
        /// one skill.
        /// </summary>
        [Test]
        public void EveryStarterClass_SkillsOfStep4WorkInItsStartingGear([Values("warrior", "archer", "elemental_mage")] string classKey)
        {
            var starter = _content.Classes.Find(candidate => candidate.Key == classKey);
            var gear = starter.StartingGear.Select(key => _content.Items.Find(item => item.Key == key)).ToList();
            int level = Quest(3).Objectives.Single(objective => objective.Kind == QuestObjectiveKind.ReachLevel).Count;
            var skills = starter.Learnable.Where(learnable => learnable.Level <= level && string.IsNullOrEmpty(learnable.Book))
                .Select(learnable => _content.Skills.Find(skill => skill.Key == learnable.Skill)).ToList();

            Assert.That(skills, Is.Not.Empty);
            foreach (var skill in skills)
            {
                Assert.That(skill.Weapons == WeaponType.None || gear.Any(item => (item.Weapon & skill.Weapons) != WeaponType.None), Is.True, $"{skill.Key} needs {skill.Weapons}");
                Assert.That(skill.Armors == ArmorType.None || gear.Any(item => (item.Armor & skill.Armors) != ArmorType.None), Is.True, $"{skill.Key} needs {skill.Armors}");
            }
        }

        /// <summary>
        /// Nobody has to buy the plain step's armor: the shop opens with the rat king's claim, and every class, a hired companion too, starts in the
        /// cheapest body armor of its type that the shop sells. TrainingTests plays each starter class up to the king in that gear.
        /// </summary>
        [Test]
        public void EveryClass_StartsInThePlainBodyArmorOfItsType()
        {
            var sold = _content.Shops.Single(shop => shop.Key == "general_store").Items.Select(Item).Where(item => item.Equipment == EquipmentType.Armor).ToList();
            Assert.That(_content.Classes, Is.Not.Empty);
            foreach (var characterClass in _content.Classes)
            {
                var body = characterClass.StartingGear.Select(Item).Single(item => item.Equipment == EquipmentType.Armor);
                Assert.That((body.Rank, body.Price), Is.EqualTo((0, sold.Where(item => item.Armor == body.Armor).Min(item => item.Price))), characterClass.Key);
            }
        }

        /// <summary>Step 2 teaches the skill in slot 1, where a new character's first skill goes.</summary>
        [Test]
        public void EveryStarterClass_StartsWithASkillForTheBar([Values("warrior", "archer", "elemental_mage")] string classKey)
        {
            var starter = _content.Classes.Find(candidate => candidate.Key == classKey);

            Assert.That(starter.Skills.Where(skill => skill != starter.BasicAttackSkill), Is.Not.Empty);
        }

        /// <summary>
        /// Every class can wear a weapon of the king's fang of its starting weapon's type, so the skills it starts with work with it too, and it is
        /// stronger: more of an attack and no less of the other.
        /// </summary>
        [Test]
        public void EveryStarterClass_HasAStrongerWeaponOfTheFang()
        {
            var starters = _content.Classes.FindAll(candidate => candidate.IsStarter);

            Assert.That(starters, Is.Not.Empty, "precondition");
            starters.ForEach(AssertStrongerWeaponOfTheFang);
        }

        private void AssertStrongerWeaponOfTheFang(ClassDefinition starter)
        {
            var own = starter.StartingGear.Select(Item).Single(item => item.AttackSpeed > 0);
            var fang = FangRecipes().Select(recipe => Item(recipe.Result)).Single(item => item.Weapon == own.Weapon);

            foreach (var skill in starter.Skills.Select(key => _content.Skills.Find(skill => skill.Key == key)))
            {
                Assert.That(skill.Weapons == WeaponType.None || (skill.Weapons & fang.Weapon) != WeaponType.None, Is.True, $"{starter.Key}: {skill.Key}");
            }

            var gains = new[] { StatType.Attack, StatType.MagicAttack }.Select(stat => FlatOf(fang, stat) - FlatOf(own, stat)).ToArray();
            Assert.That(gains, Is.All.GreaterThanOrEqualTo(0), starter.Key);
            Assert.That(gains.Sum(), Is.Positive, starter.Key);

            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false, ticks: 1);
            var hero = sim.Hire("Bran", starter.Key);
            sim.Put(sim.InventoryOf(hero), 0, fang.Key, 1);
            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            Assert.That(sim.RejectionReasons(), Is.Empty, starter.Key);
        }

        /// <summary>Of rank 0: no weapon of the fang can be dismantled, and none takes a crystal.</summary>
        [Test]
        public void FangRecipes_MakeNoCrystals()
        {
            using var subscene = new SimulationSubscene();
            var economy = subscene.Find<SimConfigAuthoring>().CreateEconomyRules();
            using var blob = new ContentBlobBuilder().Build(_content, economy);
            var rule = new DismantleRule(blob, economy);

            Assert.That(rule.CrystalsOf(new ContentId("long_sword")), Is.Positive, "precondition: the rule gives crystals");
            Assert.That(FangRecipes(), Has.Count.EqualTo(8));
            foreach (var recipe in FangRecipes())
            {
                Assert.That(rule.CrystalsOf(new ContentId(recipe.Result)), Is.Zero, recipe.Key);
                Assert.That(recipe.Ingredients.Select(ingredient => ingredient.Item), Has.No.Member("crystal"), recipe.Key);
            }
        }

        /// <summary>The board's quests from before the demo are only for the saves that have them.</summary>
        [Test]
        public void OldBoardQuests_AreRetired()
        {
            Assert.That(_content.Quests.Where(quest => quest.IsRetired).Select(quest => quest.Key), Is.EquivalentTo(new[] { "king_slayer", "veteran", "rat_hunt", "tail_collector" }));
        }

        [Test]
        public void Steps_OnePerQuest_InTheChainsOrder()
        {
            Assert.That(_config.TrainingSteps.Select(step => step.Quest.name), Is.EqualTo(Chain));
            Assert.That(_config.TrainingSteps.Select(step => step.Controls.Length), Has.All.Positive);
        }

        /// <summary>What a control serves is there; only Odo's last step has any: the tavern until somebody is hired, the weapon, autobattle and the groups until the visit.</summary>
        [Test]
        public void Controls_ServeTheirObjective()
        {
            var served = _config.TrainingSteps.SelectMany(step => step.Controls.Where(control => control.Objective > 0).Select(control => (step.Quest.name, control.Text, step.Quest.Objectives[control.Objective - 1].Kind)));

            Assert.That(served, Is.EqualTo(new[]
            {
                (Chain[10], "Groups: Recall to village", QuestObjectiveKind.Visit),
                (Chain[10], "Storehouse: take the weapon", QuestObjectiveKind.Visit),
                (Chain[10], "Tavern: hire a companion", QuestObjectiveKind.Hire),
                (Chain[10], "Select your companion", QuestObjectiveKind.Visit),
                (Chain[10], "Autobattle on and off", QuestObjectiveKind.Visit),
                (Chain[10], "Groups: add and send", QuestObjectiveKind.Visit),
            }));
        }

        /// <summary>The way of the king's gifts into the stash, for the step that crafts of them there: the quest before it gives some.</summary>
        [Test]
        public void Controls_UntilTheMaterialsAreStored_OnlyTheCraftsWayToTheStash()
        {
            var until = _config.TrainingSteps.SelectMany(step => step.Controls.Where(control => control.UntilMaterialsStored).Select(control => (step.Quest.name, control.Text)));

            Assert.That(until, Is.EqualTo(new[] { (Chain[9], "Select your character"), (Chain[9], "Inventory: the materials"), (Chain[9], "+ click: to stash") }));
            Assert.That(Quest(9).Requires, Is.EqualTo(Chain[8]));
            Assert.That(Quest(8).RewardItems, Is.Not.Empty);
        }

        /// <summary>One that only leads to the village and works only there would never be shown, and a recall is one or the other of the two that lead there.</summary>
        [Test]
        public void Controls_HaveOneRuleOfTheVillageAtMost()
        {
            foreach (var control in _config.TrainingSteps.SelectMany(step => step.Controls))
            {
                Assert.That(new[] { control.LeadsToVillage, control.WorksInVillage, control.WhileGroupIsOut }.Count(isSet => isSet), Is.LessThanOrEqualTo(1), control.Text);
            }
        }

        /// <summary>Inventory and Stats (its Auto-attack box) on the first rats, Skills when one is to be learned; the others, above all Groups with its Rejoin, from the start.</summary>
        [Test]
        public void Windows_ComeWithTheirStep()
        {
            var named = _config.TrainingSteps.SelectMany((step, index) => step.Windows.Select(window => (window, index + 1)));

            Assert.That(named, Is.EquivalentTo(new[] { (WindowId.Inventory, 3), (WindowId.Stats, 3), (WindowId.Skills, 4), (WindowId.Wiki, 6) }));
        }

        [Test]
        public void EveryControl_HasAnActionWithAKey()
        {
            var actions = new PitControls();
            try
            {
                var keys = new KeyNames();
                foreach (var control in _config.TrainingSteps.SelectMany(step => step.Controls).Concat(new[] { _config.TalkControl, _config.ClaimControl, _config.AutobattleOffControl, _config.RejoinControl }))
                {
                    Assert.That(control.Text, Is.Not.Empty);
                    Assert.That(keys.FirstPathOf(actions.FindAction(control.Action, true)), Is.Not.Empty, control.Action);
                }
            }
            finally
            {
                // The generated Dispose works in play mode only.
                Object.DestroyImmediate(actions.asset);
            }
        }

        private List<QuestDefinition> Training()
        {
            var chain = new List<QuestDefinition>();
            string? last = null;
            while (_content.Quests.Find(quest => quest.IsTraining && (quest.Requires ?? "") == (last ?? "")) is { } next)
            {
                chain.Add(next);
                last = next.Key;
            }

            Assert.That(chain, Has.Count.EqualTo(_content.Quests.Count(quest => quest.IsTraining)), "one chain");
            return chain;
        }

        /// <summary>The recipes that take the king's fang.</summary>
        private List<RecipeDefinition> FangRecipes()
        {
            return _content.Recipes.Where(recipe => recipe.Ingredients.Any(ingredient => ingredient.Item == "kings_fang")).ToList();
        }

        private ItemDefinition Item(string key)
        {
            return _content.Items.Find(item => item.Key == key);
        }

        private int FlatOf(ItemDefinition item, StatType stat)
        {
            return item.Modifiers.Where(modifier => modifier.Stat == stat).Sum(modifier => modifier.Flat);
        }

        private QuestDefinition Quest(int index)
        {
            return Training()[index];
        }

        private int Experience(QuestDefinition quest)
        {
            return quest.Objectives.Where(objective => objective.Kind == QuestObjectiveKind.Kill).Sum(objective => objective.Count * _content.Enemies.Find(enemy => enemy.Key == objective.Enemy).XpReward);
        }

        private int LevelAt(int experience)
        {
            var rules = new TestConfig().CreateLevelingRules();
            int level = 1;
            for (long left = experience; left >= rules.CalculateXpToNextLevel(level); level++)
            {
                left -= rules.CalculateXpToNextLevel(level);
            }

            return level;
        }
    }
}
