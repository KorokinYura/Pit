using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Quests
{
    /// <summary>Claiming a quest; its rules are in QuestProgressTests, this is what a refusal leaves.</summary>
    public sealed class TurnInQuestTests
    {
        /// <summary>A refused claim moves no change version, so the stash's and the quest log's readers skip the tick.</summary>
        [Test]
        public void RefusedTurnIn_StashAndLogVersionsUnchanged()
        {
            using var sim = new SimTestWorld(ticks: 1);
            sim.DisableDecisions();
            sim.TakeQuest("tail_collector");
            sim.Give(sim.Stash, "rat_tail", 3);
            sim.Tick();
            var log = sim.QuestLogEntity;
            uint stash = sim.ChangeVersionOf<InventorySlot>(sim.Stash);
            uint active = sim.ChangeVersionOf<ActiveQuest>(log);
            uint completed = sim.ChangeVersionOf<CompletedQuest>(log);

            sim.TurnInQuest("tail_collector");
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo(QuestRefusals.NotFinished), "no rat killed");
            sim.TurnInQuest("veteran");
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo(QuestRefusals.NotTaken));
            sim.TurnInQuest("missing_quest");
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo(QuestRefusals.NotTaken));

            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(stash), "the stash");
            Assert.That(sim.ChangeVersionOf<ActiveQuest>(log), Is.EqualTo(active), "the taken quests");
            Assert.That(sim.ChangeVersionOf<CompletedQuest>(log), Is.EqualTo(completed), "the completed quests");
            Assert.That(sim.ActiveQuests.Length, Is.EqualTo(1));
        }

        /// <summary>Only a quest's first completion is recorded, so a repeatable quest's next claim leaves the completed list unwritten.</summary>
        [Test]
        public void RepeatableSecondClaim_CompletedQuestNotWritten()
        {
            using var sim = new SimTestWorld(ticks: 1);
            sim.DisableDecisions();
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "field");
            ClaimRatHunt(sim, hero);
            var log = sim.QuestLogEntity;
            uint completed = sim.ChangeVersionOf<CompletedQuest>(log);

            ClaimRatHunt(sim, hero);

            Assert.That(sim.ChangeVersionOf<CompletedQuest>(log), Is.EqualTo(completed));
            Assert.That(sim.CompletedQuests, Is.EqualTo(new[] { new ContentId("rat_hunt") }));
        }

        private void ClaimRatHunt(SimTestWorld sim, Entity hero)
        {
            sim.TakeQuest("rat_hunt");
            for (int i = 0; i < 3; i++)
            {
                var enemy = sim.SpawnEnemy("rat", "field", new float2(3.5f + i, 5.5f));
                sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new DamageRequest { Target = enemy, Source = hero, Amount = 10000 });
            }

            sim.Tick();
            sim.TurnInQuest("rat_hunt");
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0), "claimed");
        }
    }
}
