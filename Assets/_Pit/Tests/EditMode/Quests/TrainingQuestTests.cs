using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Quests
{
    /// <summary>
    /// The training's chain: its first quest comes with a new game, no step can be abandoned, a claim opens locations, an unload
    /// leaves what a step asks to wear, and the dev tool that completes it.
    /// </summary>
    public sealed class TrainingQuestTests
    {
        private const string Cap = "leather_cap";
        private static readonly string[] Everything = { "field", "cellar", "arena", "hub" };

        private readonly TrainingContent _training = new TrainingContent();
        private readonly float2 _beside = new float2(5.5f, 1.5f);

        [Test]
        public void NewGame_TakesTheFirst()
        {
            using var sim = Begun(out _);

            Assert.That(sim.ActiveQuests.Select(quest => quest.QuestId), Is.EqualTo(new[] { new ContentId(TrainingContent.First) }));
        }

        [Test]
        public void NewGame_WithoutATraining_TakesNone()
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 1, startLocation: NpcContent.Arena);

            sim.StartGame("Bran", "warrior");

            Assert.That(sim.ActiveQuests, Is.Empty);
        }

        [Test]
        public void Abandon_Refused_OthersAllowed()
        {
            using var sim = Begun(out _);
            sim.TakeQuest("rat_hunt");
            var before = new Belongings(sim);

            sim.AbandonQuest(TrainingContent.First);
            before.AssertRefused(QuestRefusals.Training);

            sim.AbandonQuest("rat_hunt");
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.ActiveQuests, Has.Length.EqualTo(1));
        }

        [Test]
        public void Claim_OpensItsLocations_ARefusedOneNothing()
        {
            using var sim = Begun(out var hero);
            Begin(sim, TrainingContent.Last);

            sim.TurnInQuest(TrainingContent.Last, hero);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { QuestRefusals.NotFinished }));
            Assert.That(sim.OpenOf(Everything), Is.EqualTo(new[] { NpcContent.Arena }));

            sim.RequestDamage(sim.SpawnEnemy("rat", NpcContent.Arena, new float2(8.5f, 8.5f)), 10000, source: hero);
            sim.Tick();
            sim.TurnInQuest(TrainingContent.Last, hero);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.OpenOf(Everything), Is.EqualTo(new[] { "field", NpcContent.Arena, "hub" }));
        }

        /// <summary>A location that is open already stays listed once.</summary>
        [Test]
        public void Claim_OpenedBefore_ListedOnce()
        {
            var content = _training.Create();
            content.Quests.Find(quest => quest.Key == TrainingContent.First).OpensLocations.AddRange(new[] { NpcContent.Arena, "field" });
            using var sim = Begun(content, out var hero);
            sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity).ElementAt(0).Progress.x = 1;

            sim.TurnInQuest(TrainingContent.First, hero);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(OpenedCount(sim), Is.EqualTo(2));
        }

        /// <summary>The stash is out of reach during the training: what a step asks to wear stays, also between the claim that gave it and the step.</summary>
        [Test]
        public void Unload_LeavesWhatAStepAsksToWear([Values] bool isTaken)
        {
            using var sim = Begun(_training.Create(new QuestObjectiveDefinition { Kind = QuestObjectiveKind.WearItem, Item = Cap }), out var hero);
            Complete(sim, TrainingContent.First);
            if (isTaken)
            {
                sim.TakeQuest(TrainingContent.Second, hero);
                Assert.That(sim.RejectionReasons(), Is.Empty);
            }

            PutCapAndTail(sim, hero);
            sim.Unload(hero);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That((sim.CountOf(hero, Cap), sim.CountOf(hero, "rat_tail")), Is.EqualTo((1, 0)));
        }

        [Test]
        public void Unload_StepNotReachedOrDone_TakesIt([Values] bool isDone)
        {
            using var sim = Begun(_training.Create(new QuestObjectiveDefinition { Kind = QuestObjectiveKind.WearItem, Item = Cap }), out var hero);
            if (isDone)
            {
                Complete(sim, TrainingContent.First);
                Complete(sim, TrainingContent.Second);
            }

            PutCapAndTail(sim, hero);
            sim.Unload(hero);

            Assert.That((sim.CountOf(hero, Cap), sim.CountOf(sim.Stash, Cap)), Is.EqualTo((0, 1)));
        }

        /// <summary>After the training the stash is there to take it back from.</summary>
        [Test]
        public void Unload_AskedByAnotherQuest_TakesIt()
        {
            var content = _training.Create();
            _training.AddQuest(content, "worn", null, new QuestObjectiveDefinition { Kind = QuestObjectiveKind.WearItem, Item = Cap }).IsTraining = false;
            using var sim = Begun(content, out var hero);

            PutCapAndTail(sim, hero);
            sim.Unload(hero);

            Assert.That((sim.CountOf(hero, Cap), sim.CountOf(sim.Stash, Cap)), Is.EqualTo((0, 1)));
        }

        /// <summary>What it opens is open for the commands of the same tick; its quests leave the log, the others stay.</summary>
        [Test]
        public void CompleteTraining_CompletesAndOpensAll_InTheSameTick()
        {
            using var sim = Begun(out var hero);
            sim.TakeQuest("rat_hunt");
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;

            sim.Queue(new CompleteTrainingRequest());
            sim.Recall(group);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.OpenOf(Everything), Is.EqualTo(Everything));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(sim.CompletedQuests, Is.EquivalentTo(new[] { new ContentId(TrainingContent.First), new ContentId(TrainingContent.Second), new ContentId(TrainingContent.Last) }));
            Assert.That(sim.ActiveQuests.Select(quest => quest.QuestId), Is.EqualTo(new[] { new ContentId("rat_hunt") }));
            Assert.That(sim.CountEntitiesWith<CompleteTrainingRequest>(), Is.Zero);
        }

        [Test]
        public void CompleteTraining_Again_ListsNothingTwice()
        {
            using var sim = Begun(out _);
            for (int i = 0; i < 2; i++)
            {
                sim.Queue(new CompleteTrainingRequest());
                sim.Tick();
            }

            Assert.That(OpenedCount(sim), Is.EqualTo(sim.GetSingleton<ContentDatabase>().Blob.Value.Locations.Length));
            Assert.That(sim.CompletedQuests, Has.Length.EqualTo(3));
        }

        private int OpenedCount(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<OpenedLocation>());
            return query.GetSingletonBuffer<OpenedLocation>(true).Length;
        }

        private SimTestWorld Begun(out Entity hero)
        {
            return Begun(_training.Create(), out hero);
        }

        /// <summary>A new game in the arena, its warrior under manual control beside the guard.</summary>
        private SimTestWorld Begun(ContentDefinitions content, out Entity hero)
        {
            var sim = new SimTestWorld(content, decisions: false, ticks: 1, startLocation: NpcContent.Arena);
            try
            {
                hero = sim.StartGame("Bran", "warrior");
                sim.Tick();
                sim.Teleport(hero, _beside);
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        /// <summary>Puts the quest in the log as the only one.</summary>
        private void Begin(SimTestWorld sim, string quest)
        {
            var active = sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity);
            active.Clear();
            active.Add(new ActiveQuest { QuestId = new ContentId(quest) });
        }

        /// <summary>Records the quest as completed; the log is emptied.</summary>
        private void Complete(SimTestWorld sim, string quest)
        {
            sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity).Clear();
            sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId(quest) });
        }

        private void PutCapAndTail(SimTestWorld sim, Entity hero)
        {
            sim.Put(sim.InventoryOf(hero), 5, Cap, 1);
            sim.Put(sim.InventoryOf(hero), 6, "rat_tail", 2);
        }
    }
}
