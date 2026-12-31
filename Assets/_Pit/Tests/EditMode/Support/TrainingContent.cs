using System.Linq;
using Pit.Sim.Content;
using Pit.Sim.Quests;

namespace Pit.Tests.Support
{
    /// <summary>
    /// A training of the test content (Plan 08 M2 Task 5): quests of the arena's guard (<see cref="NpcContent"/>), each requiring the
    /// one before it. The shared test content has none, or every test that begins a game would have one taken.
    /// </summary>
    public sealed class TrainingContent
    {
        /// <summary>The first quest: talk to the guard.</summary>
        public const string First = "training_first";
        /// <summary>The second, which asks what the test gives.</summary>
        public const string Second = "training_second";
        /// <summary>The last: one rat, and its claim opens the field and the hub.</summary>
        public const string Last = "training_last";

        private readonly NpcContent _npcs = new NpcContent();

        /// <summary>The test content with the three quests.</summary>
        /// <param name="objectives">What the second asks; none: two rats.</param>
        public ContentDefinitions Create(params QuestObjectiveDefinition[] objectives)
        {
            var content = _npcs.Create();
            AddQuest(content, First, null, new QuestObjectiveDefinition { Kind = QuestObjectiveKind.TalkTo, Npc = NpcContent.Guard });
            AddQuest(content, Second, First, objectives.Length > 0 ? objectives : new[] { Kill(2) });
            AddQuest(content, Last, Second, Kill(1)).OpensLocations.AddRange(new[] { "field", "hub" });
            return content;
        }

        /// <summary>A step after the guard's quests that no NPC gives: taken by itself, claimed from anywhere. It asks for one rat.</summary>
        public QuestDefinition AddStepWithoutGiver(ContentDefinitions content, string key, string requires)
        {
            var quest = AddQuest(content, key, requires, Kill(1));
            quest.Giver = null;
            return quest;
        }

        public QuestDefinition AddQuest(ContentDefinitions content, string key, string? requires, params QuestObjectiveDefinition[] objectives)
        {
            var quest = new QuestDefinition { Key = key, Giver = NpcContent.Guard, IsTraining = true, Requires = requires, Objectives = objectives.ToList() };
            content.Quests.Add(quest);
            return quest;
        }

        private QuestObjectiveDefinition Kill(int count)
        {
            return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Kill, Enemy = "rat", Count = count };
        }
    }
}
