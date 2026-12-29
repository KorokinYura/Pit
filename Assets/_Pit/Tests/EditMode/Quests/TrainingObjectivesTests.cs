using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Quests
{
    /// <summary>The objectives the training brought (Plan 08 M2 Task 5): what counts for each, what doesn't, and what a claim asks again.</summary>
    public sealed class TrainingObjectivesTests
    {
        private const string Quest = TrainingContent.Second;
        private const string Cap = "leather_cap";
        private const int HelmetSlot = 2;

        private readonly TrainingContent _training = new TrainingContent();
        private readonly NpcContent _npcs = new NpcContent();
        private readonly float2 _beside = new float2(5.5f, 1.5f);

        [Test]
        public void TalkTo_CountsATalkWithThatNpcOnce()
        {
            using var sim = Taken(out var hero, new QuestObjectiveDefinition { Kind = QuestObjectiveKind.TalkTo, Npc = NpcContent.Guard });
            Assert.That(Progress(sim).x, Is.Zero);

            sim.OrderManualApproach(hero, _npcs.Find(sim));
            Assert.That(Progress(sim).x, Is.EqualTo(1));

            sim.OrderManualApproach(hero, _npcs.Find(sim));
            Assert.That(Progress(sim).x, Is.EqualTo(1), "capped");
        }

        [Test]
        public void TalkTo_AnotherNpc_DoesNotCount()
        {
            var content = _training.Create(new QuestObjectiveDefinition { Kind = QuestObjectiveKind.TalkTo, Npc = "other" });
            _npcs.Stand(content, "other", new int2(1, 6));
            using var sim = Taken(content, out var hero);

            sim.OrderManualApproach(hero, _npcs.Find(sim));

            Assert.That(sim.Events<TalkedEvent>().Length, Is.EqualTo(1), "precondition: it talked");
            Assert.That(Progress(sim).x, Is.Zero);
        }

        [Test]
        public void HitEnemy_CountsEveryBlowOnThatEnemy()
        {
            using var sim = Taken(out var hero, Hit(4));
            var rat = sim.SpawnEnemy("rat", NpcContent.Arena, new float2(8.5f, 8.5f));
            var king = sim.SpawnEnemy("rat_king", NpcContent.Arena, new float2(2.5f, 8.5f));

            Blow(sim, king, hero);
            Assert.That(Progress(sim).x, Is.Zero, "another enemy");
            Blow(sim, rat, hero);
            Assert.That(Progress(sim).x, Is.EqualTo(1));
            sim.RequestDamage(rat, 1, source: hero);
            Blow(sim, rat, hero);
            Assert.That(Progress(sim).x, Is.EqualTo(3), "two in one tick");
        }

        [Test]
        public void HitEnemy_StopsAtItsCount()
        {
            using var sim = Taken(out var hero, Hit(2));
            var rat = sim.SpawnEnemy("rat", NpcContent.Arena, new float2(8.5f, 8.5f));

            for (int i = 0; i < 3; i++)
            {
                Blow(sim, rat, hero);
            }

            Assert.That(Progress(sim).x, Is.EqualTo(2));
        }

        /// <summary>Damage over time goes on after the character stopped fighting; an enemy's blow and one of nobody's are no hits of the player's side.</summary>
        [Test]
        public void HitEnemy_NotDamageOverTime_NotAnEnemysBlow()
        {
            using var sim = Taken(out var hero, Hit(2));
            var rat = sim.SpawnEnemy("rat", NpcContent.Arena, new float2(8.5f, 8.5f));

            sim.RequestDamage(rat, 1, source: hero, effectId: new ContentId("poison"));
            sim.RequestDamage(hero, 1, source: rat);
            sim.RequestDamage(rat, 1);
            sim.Tick();

            Assert.That(sim.CountEntitiesWith<HitEvent>(), Is.EqualTo(3), "precondition: all landed");
            Assert.That(Progress(sim).x, Is.Zero);
        }

        [Test]
        public void Autobattle_CountsOnlyABlowOnAutobattle()
        {
            using var sim = Taken(out var hero, new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Autobattle });
            sim.DisableDecisions();
            var rat = sim.SpawnEnemy("rat", NpcContent.Arena, new float2(8.5f, 8.5f));

            Blow(sim, rat, hero);
            Assert.That(Progress(sim).x, Is.Zero, "by hand");
            sim.SetControlMode(hero, ControlMode.Auto);
            Assert.That(Progress(sim).x, Is.Zero, "nothing was hit");
            Blow(sim, rat, hero);
            Assert.That(Progress(sim).x, Is.EqualTo(1));
            sim.SetControlMode(hero, ControlMode.Manual);
            Assert.That(Progress(sim).x, Is.EqualTo(1), "kept");
        }

        [Test]
        public void WearItem_FollowsTheGear_AndTheClaimAsksAgain()
        {
            using var sim = Taken(out var hero, new QuestObjectiveDefinition { Kind = QuestObjectiveKind.WearItem, Item = Cap });
            sim.Equip(hero, "rusty_sword", 0);
            sim.Tick();
            Assert.That(Progress(sim).x, Is.Zero, "another item");

            sim.Equip(hero, Cap, HelmetSlot);
            sim.Tick();
            Assert.That(Progress(sim).x, Is.EqualTo(1));

            // Taken off in the tick of the claim, before the progress is counted again.
            sim.Queue(new MoveItemRequest { From = sim.EquipmentOf(hero), FromSlot = HelmetSlot, ItemId = new ContentId(Cap), To = sim.InventoryOf(hero), ToSlot = 5 });
            sim.TurnInQuest(Quest, hero);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { QuestRefusals.NotFinished }));
            Assert.That(Progress(sim).x, Is.Zero);

            sim.MoveItem(sim.InventoryOf(hero), 5, sim.EquipmentOf(hero), HelmetSlot);
            sim.TurnInQuest(Quest, hero);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CompletedQuests, Does.Contain(new ContentId(Quest)));
        }

        /// <summary>A skill the class gives at the hire was never learned.</summary>
        [Test]
        public void LearnSkill_CountsALearnedOne_NotAStartingOne()
        {
            using var sim = Taken(out var hero, new QuestObjectiveDefinition { Kind = QuestObjectiveKind.LearnSkill });
            Assert.That(Progress(sim).x, Is.Zero, "Battle cry is the class's");
            sim.TurnInQuest(Quest, hero);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { QuestRefusals.NotFinished }));

            sim.Gold = 500;
            sim.Learn(hero, "pack_mule");
            Assert.That(sim.RejectionReasons(), Is.Empty);
            sim.Tick();

            Assert.That(Progress(sim).x, Is.EqualTo(1));
        }

        /// <summary>What was worn and learned before the quest counts at once: a player ahead of the training isn't sent back.</summary>
        [Test]
        public void WornAndLearnedBeforeTheQuest_CountAtOnce()
        {
            var content = _training.Create(new QuestObjectiveDefinition { Kind = QuestObjectiveKind.WearItem, Item = Cap }, new QuestObjectiveDefinition { Kind = QuestObjectiveKind.LearnSkill });
            using var sim = new SimTestWorld(content);
            var hero = _npcs.Crew(sim).Single();
            sim.Gold = 500;
            sim.Learn(hero, "pack_mule");
            sim.Equip(hero, Cap, HelmetSlot);

            Take(sim, hero);

            Assert.That(Progress(sim).xy, Is.EqualTo(new int2(1, 1)));
        }

        /// <summary>Neither a quiet tick nor a fight nobody asked about goes through the quests.</summary>
        [Test]
        public void QuietTicks_AndUnaskedHits_NoFullPass()
        {
            using var sim = Taken(out var hero, new QuestObjectiveDefinition { Kind = QuestObjectiveKind.WearItem, Item = Cap }, new QuestObjectiveDefinition { Kind = QuestObjectiveKind.LearnSkill });
            var king = sim.SpawnEnemy("rat_king", NpcContent.Arena, new float2(8.5f, 8.5f));
            sim.Tick(5);
            int settled = FullPasses(sim);

            sim.Tick(5);
            Assert.That(FullPasses(sim), Is.EqualTo(settled), "quiet ticks");
            Blow(sim, king, hero);
            Assert.That(sim.CountEntitiesWith<HitEvent>(), Is.EqualTo(1), "precondition: a hit");
            Assert.That(FullPasses(sim), Is.EqualTo(settled), "a hit no quest asks for");
        }

        /// <summary>The quest may stay taken long after its hits are done.</summary>
        [Test]
        public void HitsPastAMetObjective_NoFullPass()
        {
            using var sim = Taken(out var hero, Hit(1), new QuestObjectiveDefinition { Kind = QuestObjectiveKind.WearItem, Item = Cap });
            var rat = sim.SpawnEnemy("rat", NpcContent.Arena, new float2(8.5f, 8.5f));
            Blow(sim, rat, hero);
            Assert.That(Progress(sim).x, Is.EqualTo(1), "precondition: met");
            sim.Tick(5);
            int settled = FullPasses(sim);

            Blow(sim, rat, hero);

            Assert.That(sim.CountEntitiesWith<HitEvent>(), Is.EqualTo(1), "precondition: a hit");
            Assert.That(FullPasses(sim), Is.EqualTo(settled));
        }

        private QuestObjectiveDefinition Hit(int count)
        {
            return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.HitEnemy, Enemy = "rat", Count = count };
        }

        private SimTestWorld Taken(out Entity hero, params QuestObjectiveDefinition[] objectives)
        {
            return Taken(_training.Create(objectives), out hero);
        }

        /// <summary>The second quest of the training taken by a warrior under manual control beside the guard; no enemy decides anything.</summary>
        private SimTestWorld Taken(ContentDefinitions content, out Entity hero)
        {
            var sim = new SimTestWorld(content, enemyDecisions: false);
            try
            {
                hero = _npcs.Crew(sim).Single();
                Take(sim, hero);
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        private void Take(SimTestWorld sim, Entity hero)
        {
            sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId(TrainingContent.First) });
            sim.Teleport(hero, _beside);
            sim.TakeQuest(Quest, hero);
            Assert.That(sim.RejectionReasons(), Is.Empty, "precondition: taken");
            sim.Tick();
        }

        /// <summary>One point of damage by the character, landed in this tick.</summary>
        private void Blow(SimTestWorld sim, Entity target, Entity source)
        {
            sim.RequestDamage(target, 1, source: source);
            sim.Tick();
        }

        private int4 Progress(SimTestWorld sim)
        {
            return sim.ActiveQuests.Single(quest => quest.QuestId == new ContentId(Quest)).Progress;
        }

        private int FullPasses(SimTestWorld sim)
        {
            var handle = sim.World.Unmanaged.GetExistingUnmanagedSystem<QuestProgressSystem>();
            return sim.World.Unmanaged.GetUnsafeSystemRef<QuestProgressSystem>(handle).FullPasses;
        }
    }
}
