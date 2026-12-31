using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Units;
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
        private const string King = "training_king";
        /// <summary>A step no NPC gives, after the guard's last quest.</summary>
        private const string Step = "training_step";
        private const int RespawnTicks = 300;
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

        /// <summary>Taken in the tick of the claim before it, also into a full log, with nothing counted; one that has a giver waits for its talk.</summary>
        [Test]
        public void Claim_NextStepWithoutGiver_TakenAtOnce([Values] bool isLogFull)
        {
            using var sim = Begun(WithStep(), out var hero);
            Begin(sim, TrainingContent.Last);
            sim.TakeQuest("rat_hunt");
            if (isLogFull)
            {
                var config = sim.GetSingleton<SimConfig>();
                config.MaxActiveQuests = 1;
                sim.SetSingleton(config);
            }

            sim.TurnInQuest(TrainingContent.Last, hero);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { QuestRefusals.NotFinished }));
            Assert.That(sim.ActiveQuests, Has.Length.EqualTo(2), "a refused claim gives no step");

            sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity).ElementAt(0).Progress.x = 1;
            sim.TurnInQuest(TrainingContent.Last, hero);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.ActiveQuests.Select(quest => quest.QuestId), Is.EqualTo(new[] { new ContentId("rat_hunt"), new ContentId(Step) }));
            Assert.That(ProgressOf(sim, Step), Is.Zero);
        }

        [Test]
        public void Claim_TwiceInOneTick_OneStepAndOneRefusal()
        {
            using var sim = Begun(WithStep(), out var hero);
            Begin(sim, TrainingContent.Last);
            sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity).ElementAt(0).Progress.x = 1;
            var claim = new TurnInQuestRequest { QuestId = new ContentId(TrainingContent.Last), Character = hero };
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), claim);

            sim.TurnInQuest(TrainingContent.Last, hero);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { QuestRefusals.NotTaken }));
            Assert.That(sim.ActiveQuests.Select(quest => quest.QuestId), Is.EqualTo(new[] { new ContentId(Step) }));
            Assert.That(sim.CompletedQuests, Is.EqualTo(new[] { new ContentId(TrainingContent.Last) }));
        }

        [Test]
        public void Claim_NextStepWithGiver_NotTaken()
        {
            using var sim = Begun(WithStep(), out var hero);
            sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity).ElementAt(0).Progress.x = 1;

            sim.TurnInQuest(TrainingContent.First, hero);

            Assert.That(sim.CompletedQuests, Is.EqualTo(new[] { new ContentId(TrainingContent.First) }), "precondition");
            Assert.That(sim.ActiveQuests, Is.Empty);
        }

        /// <summary>Claimed by nobody in particular, from the quests window; what it gives goes into the stash, unlocked.</summary>
        [Test]
        public void StepWithoutGiver_ClaimedFromAnywhere_NeverAbandoned()
        {
            var content = WithStep();
            content.Quests.Find(quest => quest.Key == Step).RewardItems.Add(new QuestRewardDefinition { Item = "heal_potion", Count = 2 });
            using var sim = Begun(content, out _);
            Begin(sim, Step);
            var before = new Belongings(sim);
            sim.AbandonQuest(Step);
            before.AssertRefused(QuestRefusals.Training);

            sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity).ElementAt(0).Progress.x = 1;
            sim.TurnInQuest(Step);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CountOf(sim.Stash, "heal_potion"), Is.EqualTo(2));
            Assert.That(sim.SeenStack(sim.InventoryOf(sim.Stash), 0).IsLocked, Is.False);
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

        /// <summary>His door is found by walking, so he can be dead before the step that asks for him: nobody waits for the next one.</summary>
        [TestCase(1, 1)]
        [TestCase(3, 2)]
        public void Take_ItsEnemiesDeadThere_CountAtMostWhatItAsks(int count, int expected)
        {
            using var sim = Begun(WithKings(count, "cellar", isTraining: true), out var hero);
            KillKings(sim, hero);
            Complete(sim, TrainingContent.Last);

            sim.TakeQuest(King, hero);

            Assert.That(ProgressOf(sim, King), Is.EqualTo(expected));
        }

        [Test]
        public void Take_DeadKingMet_ClaimedAtOnce()
        {
            using var sim = Begun(WithKings(1, "cellar", isTraining: true), out var hero);
            KillKings(sim, hero);
            Complete(sim, TrainingContent.Last);

            sim.TakeQuest(King, hero);
            sim.TurnInQuest(King, hero);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CompletedQuests, Has.Member(new ContentId(King)));
        }

        /// <summary>A load brings the king back to life, and the step met by his death stays met.</summary>
        [Test]
        public void Take_DeadKingMet_StaysMetAfterALoad()
        {
            var content = WithKings(1, "cellar", isTraining: true);
            SaveGame save;
            using (var original = Begun(content, out var hero))
            {
                KillKings(original, hero);
                Complete(original, TrainingContent.Last);
                original.TakeQuest(King, hero);
                save = new SaveWriter().Write(original.World);
            }

            using var sim = new SimTestWorld(content, decisions: false, ticks: 1, startLocation: NpcContent.Arena);
            new SaveLoader().Load(sim.World, save);
            sim.TickUntilEnemyIn("cellar");
            sim.Tick(2);

            Assert.That(ProgressOf(sim, King), Is.EqualTo(1));
        }

        [Test]
        public void Take_TheyLiveAgain_StartsAtZero([Values] bool wereKilled)
        {
            using var sim = Begun(WithKings(1, "cellar", isTraining: true), out var hero);
            Complete(sim, TrainingContent.Last);
            if (wereKilled)
            {
                KillKings(sim, hero);
                sim.Tick(RespawnTicks);
            }

            sim.TakeQuest(King, hero);

            Assert.That(ProgressOf(sim, King), Is.Zero);
        }

        /// <summary>Every other kill counts from the take on.</summary>
        [TestCase(null, true)]
        [TestCase("cellar", false)]
        public void Take_NoPlaceNamedOrNoTraining_StartsAtZero(string? location, bool isTraining)
        {
            using var sim = Begun(WithKings(1, location, isTraining), out var hero);
            KillKings(sim, hero);
            Complete(sim, TrainingContent.Last);

            sim.TakeQuest(King, hero);

            Assert.That(ProgressOf(sim, King), Is.Zero);
        }

        private ContentDefinitions WithStep()
        {
            var content = _training.Create();
            _training.AddStepWithoutGiver(content, Step, TrainingContent.Last);
            return content;
        }

        /// <summary>The training with two kings in the cellar and a quest of the guard for them after its last.</summary>
        private ContentDefinitions WithKings(int count, string? location, bool isTraining)
        {
            var content = _training.Create();
            content.Locations.Find(candidate => candidate.Key == "cellar").SpawnZones = new List<SpawnZoneDefinition>
            {
                new TestContent().Zone("rat_king", RespawnTicks, new int2(6, 6)),
                new TestContent().Zone("rat_king", RespawnTicks, new int2(9, 9)),
            };
            _training.AddQuest(content, King, TrainingContent.Last, new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Kill, Enemy = "rat_king", Location = location, Count = count }).IsTraining = isTraining;
            return content;
        }

        private void KillKings(SimTestWorld sim, Entity hero)
        {
            for (int i = 0; i < 2; i++)
            {
                sim.RequestDamage(sim.TickUntilEnemyIn("cellar"), 100_000, source: hero);
                sim.Tick(2);
            }

            Assert.That(sim.CountEntitiesWith<EnemyUnit>(), Is.EqualTo(1), "precondition: the field's rat alone is left");
        }

        private int ProgressOf(SimTestWorld sim, string quest)
        {
            return sim.ActiveQuests.Single(active => active.QuestId == new ContentId(quest)).Progress.x;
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
