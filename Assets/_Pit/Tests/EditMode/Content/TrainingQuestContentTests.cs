using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Sim.Content;
using Pit.Sim.Quests;
using Pit.Tests.Support;

namespace Pit.Tests.Content
{
    /// <summary>How a training is built into the blob, and which mistakes of its content are refused.</summary>
    public sealed class TrainingQuestContentTests
    {
        private readonly TrainingContent _training = new TrainingContent();

        [Test]
        public void Build_KeepsTheTrainingsFields()
        {
            using var blob = new ContentBlobBuilder().Build(_training.Create());
            ref var content = ref blob.Value;

            ref var first = ref content.Quests[content.FindTrainingRoot()];
            Assert.That((first.Id, first.IsTraining), Is.EqualTo((new ContentId(TrainingContent.First), true)));
            Assert.That(first.Objectives[0].NpcId, Is.EqualTo(new ContentId(NpcContent.Guard)));
            Assert.That(first.OpensLocations.Length, Is.Zero);
            ref var last = ref content.Quests[content.FindQuest(new ContentId(TrainingContent.Last))];
            Assert.That(new[] { last.OpensLocations[0], last.OpensLocations[1] }, Is.EqualTo(new[] { new ContentId("field"), new ContentId("hub") }));
            Assert.That(content.Quests[content.FindQuest(new ContentId("rat_hunt"))].IsTraining, Is.False);
        }

        [Test]
        public void FindTrainingRoot_WithoutATraining_None()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());

            Assert.That(blob.Value.FindTrainingRoot(), Is.EqualTo(-1));
        }

        /// <summary>Each kind names what it counts and nothing else.</summary>
        [TestCaseSource(nameof(BrokenObjectives))]
        public void Build_BrokenObjective_Throws(QuestObjectiveDefinition objective)
        {
            Assert.That(() => new ContentBlobBuilder().Build(_training.Create(objective)), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(TrainingContent.Second));
        }

        [Test]
        public void Build_UnknownNpc_Throws()
        {
            var content = _training.Create(new QuestObjectiveDefinition { Kind = QuestObjectiveKind.TalkTo, Npc = "nobody" });

            Assert.That(() => new ContentBlobBuilder().Build(content), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("nobody"));
        }

        [TestCaseSource(nameof(BrokenChains))]
        public void Build_BrokenChain_Throws(string why, Action<ContentDefinitions> spoil)
        {
            var content = _training.Create();
            spoil(content);

            Assert.That(() => new ContentBlobBuilder().Build(content), Throws.TypeOf<ArgumentOutOfRangeException>(), why);
        }

        /// <summary>Whoever reads it has to find the one that is wrong.</summary>
        [Test]
        public void Build_TwoBeginnings_NamesBoth()
        {
            var content = _training.Create();
            Find(content, TrainingContent.Second).Requires = null;

            Assert.That(() => new ContentBlobBuilder().Build(content), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(TrainingContent.First).And.Message.Contains(TrainingContent.Second));
        }

        private static IEnumerable<QuestObjectiveDefinition> BrokenObjectives()
        {
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.TalkTo };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.TalkTo, Npc = NpcContent.Guard, Count = 2 };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.TalkTo, Npc = NpcContent.Guard, Enemy = "rat" };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.HitEnemy };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.HitEnemy, Enemy = "rat", Count = 0 };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.HitEnemy, Enemy = "rat", Location = "field" };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.WearItem };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.WearItem, Item = "rat_tail" };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.WearItem, Item = "leather_cap", Count = 2 };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.LearnSkill, Item = "leather_cap" };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.LearnSkill, Count = 2 };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Autobattle, Enemy = "rat" };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Kill, Enemy = "rat", Npc = NpcContent.Guard };
        }

        private static IEnumerable<TestCaseData> BrokenChains()
        {
            yield return Broken("no giver", content => Find(content, TrainingContent.Second).Giver = null);
            yield return Broken("repeatable", content => Find(content, TrainingContent.Second).IsRepeatable = true);
            yield return Broken("a second beginning", content => Find(content, TrainingContent.Second).Requires = null);
            yield return Broken("requires a quest outside the training", content => Find(content, TrainingContent.Second).Requires = "rat_hunt");
            yield return Broken("two after one", content => Find(content, TrainingContent.Last).Requires = TrainingContent.First);
            yield return Broken("a location twice", content => Find(content, TrainingContent.Last).OpensLocations.Add("hub"));
        }

        private static TestCaseData Broken(string why, Action<ContentDefinitions> spoil)
        {
            return new TestCaseData(why, spoil).SetName($"Build_BrokenChain_Throws({why})");
        }

        private static QuestDefinition Find(ContentDefinitions content, string key)
        {
            return content.Quests.Find(quest => quest.Key == key);
        }
    }
}
