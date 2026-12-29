using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Input;
using Pit.Sim.Content;
using Pit.Sim.Quests;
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
            "report_to_the_sergeant", "straw_man", "rats_in_the_stores", "worth_teaching", "without_thinking", "no_water_today", "nothing_stays_buried", "fat_on_our_bread", "the_rat_king",
        };

        private readonly ContentDefinitions _content = new ShippedContent().Create();
        private readonly UiConfig _config = AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath);

        [Test]
        public void Chain_InOrder_FromTheSergeant()
        {
            Assert.That(Training().Select(quest => quest.Key), Is.EqualTo(Chain));
            Assert.That(Training().Select(quest => quest.Giver).Distinct(), Is.EqualTo(new[] { "sergeant_bruna" }));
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
            }));
        }

        /// <summary>The cloak comes with the claim before the step that asks to wear it, and the king's claim opens the village.</summary>
        [Test]
        public void Rewards_TheCloakInTime_TheKingOpensTheVillage()
        {
            Assert.That(Quest(2).RewardItems.Select(reward => reward.Item), Is.EqualTo(new[] { "cloth_cloak" }));
            Assert.That(Quest(8).RewardItems.Select(reward => (reward.Item, reward.Count)), Is.EqualTo(new[] { ("kings_fang", 1) }));
            Assert.That(Quest(8).OpensLocations, Is.EquivalentTo(new[] { "hub", "field" }));
            Assert.That(Training().Take(8).SelectMany(quest => quest.OpensLocations), Is.Empty);
        }

        /// <summary>
        /// A mage has no auto-attack and mana comes back slowly, so it can't hunt the rats of step 5 or the vipers of step 6 without
        /// mana potions, and nothing sells them there.
        /// </summary>
        [Test]
        public void Rewards_ManaPotionsBeforeTheHunts([Values(3, 4)] int step)
        {
            Assert.That(Quest(step).RewardItems.Where(reward => reward.Item == "mana_potion").Sum(reward => reward.Count), Is.GreaterThanOrEqualTo(5));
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

        /// <summary>Step 2 teaches the skill in slot 1, where a new character's first skill goes.</summary>
        [Test]
        public void EveryStarterClass_StartsWithASkillForTheBar([Values("warrior", "archer", "elemental_mage")] string classKey)
        {
            var starter = _content.Classes.Find(candidate => candidate.Key == classKey);

            Assert.That(starter.Skills.Where(skill => skill != starter.BasicAttackSkill), Is.Not.Empty);
        }

        /// <summary>Their gold and places in the log stay out of the training.</summary>
        [Test]
        public void BoardQuests_WaitForTheKing()
        {
            var board = _content.Quests.Where(quest => !quest.IsTraining && string.IsNullOrEmpty(quest.Giver)).ToList();

            Assert.That(board, Is.Not.Empty);
            foreach (var quest in board)
            {
                var first = quest;
                while (_content.Quests.Find(candidate => candidate.Key == first.Requires) is { IsTraining: false } before)
                {
                    first = before;
                }

                Assert.That(first.Requires, Is.EqualTo(Chain[8]), quest.Key);
            }
        }

        [Test]
        public void Steps_OnePerQuest_InTheChainsOrder()
        {
            Assert.That(_config.TrainingSteps.Select(step => step.Quest.name), Is.EqualTo(Chain));
            Assert.That(_config.TrainingSteps.Select(step => step.Controls.Length), Has.All.Positive);
        }

        /// <summary>Inventory and Stats (its Auto-attack box) on the first rats, Skills when one is to be learned; the others, above all Groups with its Rejoin, from the start.</summary>
        [Test]
        public void Windows_ComeWithTheirStep()
        {
            var named = _config.TrainingSteps.SelectMany((step, index) => step.Windows.Select(window => (window, index + 1)));

            Assert.That(named, Is.EquivalentTo(new[] { (WindowId.Inventory, 3), (WindowId.Stats, 3), (WindowId.Skills, 4) }));
        }

        [Test]
        public void EveryControl_HasAnActionWithAKey()
        {
            var actions = new PitControls();
            try
            {
                var keys = new KeyNames();
                foreach (var control in _config.TrainingSteps.SelectMany(step => step.Controls).Concat(new[] { _config.TalkControl, _config.AutobattleOffControl, _config.RejoinControl }))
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
