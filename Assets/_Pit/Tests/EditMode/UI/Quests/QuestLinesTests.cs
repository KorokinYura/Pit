using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Quests;
using Pit.UI.Quests;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.Quests
{
    /// <summary>The quests window's objective and reward texts (decisions 34 and 35).</summary>
    public sealed class QuestLinesTests
    {
        private readonly List<ScriptableObject> _created = new List<ScriptableObject>();
        private readonly StringBuilder _text = new StringBuilder();
        private QuestLines _lines = null!;

        [SetUp]
        public void SetUp()
        {
            var rat = Create<EnemyAsset>("rat");
            rat.DisplayName = "Rat";
            var field = Create<LocationAsset>("field");
            field.DisplayName = "Field";
            var hub = Create<LocationAsset>("hub");
            hub.DisplayName = "Village";
            var bruna = Create<NpcAsset>("sergeant_bruna");
            bruna.DisplayName = "Sergeant Bruna";
            field.Npcs.Add(new LocationAsset.NpcPlace { Npc = bruna });
            var tail = Create<ItemAsset>("rat_tail");
            tail.DisplayName = "Rat tail";
            var potion = Create<ItemAsset>("rage_potion");
            potion.DisplayName = "Rage potion";
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.AddRange(new ScriptableObject[] { rat, field, hub, tail, potion });
            _lines = new QuestLines(new ContentAssetIndex(catalog));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _created)
            {
                Object.DestroyImmediate(asset);
            }

            _created.Clear();
        }

        [Test]
        public void Objective_KillWithAndWithoutLocation_Bring_Reach_Texts()
        {
            Assert.That(Objective(Kill(null), 2), Is.EqualTo("Kill Rat: 2/3"));
            Assert.That(Objective(Kill("field"), 2), Is.EqualTo("Kill Rat in Field: 2/3"));
            Assert.That(Objective(Bring(5), 1), Is.EqualTo("Bring Rat tail: 1/5"));
            Assert.That(Objective(Reach(5), 3), Is.EqualTo("Reach level 5: 3/5"));
            Assert.That(Objective(Bring(5), 5), Is.EqualTo("Bring Rat tail: 5/5"));

            var kill = Kill("field");
            _lines.AppendObjective(_text.Clear(), kill, 2, true);
            Assert.That(() => { _lines.AppendObjective(_text.Clear(), kill, 2, true); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Objective_NotTaken_ShowsNeedOnly()
        {
            Assert.That(Objective(Kill(null), 2, false), Is.EqualTo("Kill Rat: 3"));
            Assert.That(Objective(Kill("field"), 0, false), Is.EqualTo("Kill Rat in Field: 3"));
            Assert.That(Objective(Bring(5), 0, false), Is.EqualTo("Bring Rat tail: 5"));
            Assert.That(Objective(Reach(5), 0, false), Is.EqualTo("Reach level 5"));
        }

        /// <summary>What the training asks; not taken, only the hits and the crafts have a number worth saying.</summary>
        [TestCase(QuestObjectiveKind.TalkTo, 1, "Talk to Sergeant Bruna", "Talk to Sergeant Bruna")]
        [TestCase(QuestObjectiveKind.HitEnemy, 10, "Hit Rat", "Hit Rat: 10")]
        [TestCase(QuestObjectiveKind.WearItem, 1, "Wear Rat tail", "Wear Rat tail")]
        [TestCase(QuestObjectiveKind.LearnSkill, 1, "Learn a skill", "Learn a skill")]
        [TestCase(QuestObjectiveKind.Autobattle, 1, "Hit an enemy on autobattle", "Hit an enemy on autobattle")]
        [TestCase(QuestObjectiveKind.Craft, 2, "Craft with Rat tail", "Craft with Rat tail: 2")]
        public void TrainingObjective_Words(QuestObjectiveKind kind, int count, string need, string notTaken)
        {
            var objective = new QuestObjective(kind, new ContentId("rat"), default, new ContentId("rat_tail"), count, new ContentId("sergeant_bruna"));

            Assert.That(_lines.AppendNeed(_text.Clear(), objective).ToString(), Is.EqualTo(need));
            Assert.That(Objective(objective, 0, false), Is.EqualTo(notTaken));
            Assert.That(Objective(objective, 1), Is.EqualTo($"{need}: 1/{count}"));
        }

        [Test]
        public void OpenedLocations_AreAReward_InOneLine()
        {
            var opener = new QuestFacts(new ContentId("opener"), false, new QuestObjective[0], 0, new QuestReward[0], 0, opensLocations: new[] { new ContentId("hub"), new ContentId("field") });

            Assert.That((_lines.HasReward(opener), _lines.RewardCount(opener)), Is.EqualTo((true, 0)));
            Assert.That(_lines.AppendOpens(_text.Clear(), opener).ToString(), Is.EqualTo("Opens Village, Field"));
            Assert.That(_lines.HasReward(new QuestFacts(new ContentId("none"), false, new QuestObjective[0], 0, new QuestReward[0], 0)), Is.False);
        }

        [Test]
        public void Rewards_OneRowEach_GoldItemsSlots_InOrder_EmptyPartsLeftOut()
        {
            var full = new QuestFacts(new ContentId("full"), false, new QuestObjective[0], 1234,
                new[] { new QuestReward(new ContentId("rage_potion"), 2), new QuestReward(new ContentId("rat_tail"), 1500) }, 1);
            Assert.That(Rewards(full), Is.EqualTo(new[]
            {
                (QuestRewardKind.Gold, default(ContentId), "Gold", "1,234"),
                (QuestRewardKind.Item, new ContentId("rage_potion"), "Rage potion", "2"),
                (QuestRewardKind.Item, new ContentId("rat_tail"), "Rat tail", "1,500"),
                (QuestRewardKind.CharacterSlots, default(ContentId), "Character slots", "+1"),
            }));

            var itemsOnly = new QuestFacts(new ContentId("items"), true, new QuestObjective[0], 0, new[] { new QuestReward(new ContentId("rage_potion"), 1) }, 0);
            Assert.That(Rewards(itemsOnly), Is.EqualTo(new[] { (QuestRewardKind.Item, new ContentId("rage_potion"), "Rage potion", "1") }));
            var goldOnly = new QuestFacts(new ContentId("gold"), true, new QuestObjective[0], 40, new QuestReward[0], 0);
            Assert.That(Rewards(goldOnly).Select(row => row.Item3), Is.EqualTo(new[] { "Gold" }));
            var slotsOnly = new QuestFacts(new ContentId("slots"), false, new QuestObjective[0], 0, new QuestReward[0], 2);
            Assert.That(Rewards(slotsOnly).Select(row => row.Item4), Is.EqualTo(new[] { "+2" }));
            Assert.That(_lines.RewardCount(new QuestFacts(new ContentId("none"), false, new QuestObjective[0], 0, new QuestReward[0], 0)), Is.EqualTo(0));

            _lines.AppendRewardName(_text.Clear(), _lines.RewardAt(full, 1));
            Assert.That(() =>
            {
                for (int i = 0; i < _lines.RewardCount(full); i++)
                {
                    var reward = _lines.RewardAt(full, i);
                    _lines.AppendRewardName(_text.Clear(), reward);
                    _lines.AppendRewardAmount(_text.Clear(), reward);
                }
            }, Is.Not.AllocatingGCMemory());
        }

        private string Objective(QuestObjective objective, int progress, bool isTaken = true)
        {
            return _lines.AppendObjective(_text.Clear(), objective, progress, isTaken).ToString();
        }

        private List<(QuestRewardKind, ContentId, string, string)> Rewards(QuestFacts quest)
        {
            var rows = new List<(QuestRewardKind, ContentId, string, string)>();
            for (int i = 0; i < _lines.RewardCount(quest); i++)
            {
                var reward = _lines.RewardAt(quest, i);
                string name = _lines.AppendRewardName(_text.Clear(), reward).ToString();
                string amount = _lines.AppendRewardAmount(_text.Clear(), reward).ToString();
                rows.Add((reward.Kind, reward.ItemId, name, amount));
            }

            return rows;
        }

        private QuestObjective Kill(string? location)
        {
            return new QuestObjective(QuestObjectiveKind.Kill, new ContentId("rat"), location != null ? new ContentId(location) : default, default, 3);
        }

        private QuestObjective Bring(int count)
        {
            return new QuestObjective(QuestObjectiveKind.BringItems, default, default, new ContentId("rat_tail"), count);
        }

        private QuestObjective Reach(int level)
        {
            return new QuestObjective(QuestObjectiveKind.ReachLevel, default, default, default, level);
        }

        private T Create<T>(string name) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            _created.Add(asset);
            return asset;
        }
    }
}
