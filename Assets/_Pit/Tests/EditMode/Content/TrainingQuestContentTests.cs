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

        /// <summary>The steps after the last with a giver need none, and what they craft with is kept.</summary>
        [Test]
        public void Build_StepsWithoutAGiver_AfterThoseWithOne()
        {
            var content = _training.Create();
            var step = _training.AddStepWithoutGiver(content, "step", TrainingContent.Last);
            step.Objectives = new List<QuestObjectiveDefinition> { new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Craft, Item = "leather", Count = 2 } };
            _training.AddStepWithoutGiver(content, "next", "step");

            using var blob = new ContentBlobBuilder().Build(content);

            ref var built = ref blob.Value.Quests[blob.Value.FindQuest(new ContentId("step"))];
            Assert.That((built.IsTraining, built.GiverId.IsNone), Is.EqualTo((true, true)));
            Assert.That((built.Objectives[0].Kind, built.Objectives[0].ItemId, built.Objectives[0].Count), Is.EqualTo((QuestObjectiveKind.Craft, new ContentId("leather"), 2)));
        }

        [Test]
        public void Build_HireAndVisit_Kept()
        {
            using var blob = new ContentBlobBuilder().Build(_training.Create(
                new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Hire, Count = 2 },
                new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Visit, Location = "field", Count = 3 }));

            ref var built = ref blob.Value.Quests[blob.Value.FindQuest(new ContentId(TrainingContent.Second))];
            Assert.That((built.Objectives[0].Kind, built.Objectives[0].Count), Is.EqualTo((QuestObjectiveKind.Hire, 2)));
            Assert.That((built.Objectives[1].Kind, built.Objectives[1].LocationId, built.Objectives[1].Count), Is.EqualTo((QuestObjectiveKind.Visit, new ContentId("field"), 3)));
        }

        /// <summary>One that is taken by itself starts at zero, so a king killed before it would be waited for.</summary>
        [Test]
        public void Build_StepWithoutAGiver_KillInALocation_Throws()
        {
            var content = _training.Create();
            _training.AddStepWithoutGiver(content, "step", TrainingContent.Last).Objectives[0].Location = "cellar";

            Assert.That(() => new ContentBlobBuilder().Build(content), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'step'").And.Message.Contains("cellar"));
        }

        /// <summary>A boss's den has no dead to count before the step: its slots wait for the next entry, not for a respawn.</summary>
        [Test]
        public void Build_KillInADen_Throws()
        {
            var content = new TestContent().AddDen(_training.Create(new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Kill, Enemy = "rat_king", Location = TestContent.Den, Count = 1 }));

            Assert.That(() => new ContentBlobBuilder().Build(content), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(TrainingContent.Second).And.Message.Contains(TestContent.Den));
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
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Craft };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Craft, Item = "leather", Count = 0 };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Craft, Item = "leather", Enemy = "rat" };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Hire };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Hire, Count = 2, Location = "field" };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Visit, Count = 2 };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Visit, Count = 1, Location = "field" };
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Visit, Count = 2, Location = "field", Enemy = "rat" };
            // Nobody is a unit there.
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Visit, Count = 2, Location = "hub" };
            // No recipe takes it, though one makes it.
            yield return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Craft, Item = "long_sword" };
        }

        private static IEnumerable<TestCaseData> BrokenChains()
        {
            yield return Broken("the first without a giver", content => Find(content, TrainingContent.First).Giver = null);
            yield return Broken("one with a giver after one without", content => Find(content, TrainingContent.Second).Giver = null);
            yield return Broken("retired", content => Find(content, TrainingContent.Last).IsRetired = true);
            yield return Broken("a live quest after a retired one", content => Find(content, "rat_hunt").IsRetired = true);
            yield return Broken("repeatable", content => Find(content, TrainingContent.Second).IsRepeatable = true);
            yield return Broken("asks for a level", content => Find(content, TrainingContent.Second).RequiredLevel = 1);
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
