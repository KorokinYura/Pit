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
        private const int RiseTicks = 10;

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

        /// <summary>However they came and wherever they are, the dead too; one the player has before the quest counts at once.</summary>
        [Test]
        public void Hire_CountsTheCharacters_AlsoOneHiredBefore([Values] bool isBefore)
        {
            var content = _training.Create(new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Hire, Count = 2 });
            using var sim = new SimTestWorld(content, enemyDecisions: false);
            var hero = _npcs.Crew(sim).Single();
            if (isBefore)
            {
                sim.Hire("other", "warrior");
            }

            Take(sim, hero);
            Assert.That(Progress(sim).x, Is.EqualTo(isBefore ? 2 : 1));

            sim.Hire("third", "warrior");
            Assert.That(Progress(sim).x, Is.EqualTo(2), "capped");
            sim.TurnInQuest(Quest, hero);
            Assert.That(sim.RejectionReasons(), Is.Empty);
        }

        /// <summary>It asks for the characters there are, not for those ever hired: one dismissed counts no more, for the claim too.</summary>
        [Test]
        public void Hire_OneDismissed_GoesBack_ClaimRefused()
        {
            var content = _training.Create(new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Hire, Count = 2 });
            using var sim = new SimTestWorld(content, enemyDecisions: false);
            var hero = _npcs.Crew(sim).Single();
            var other = sim.Hire("other", "warrior");
            Take(sim, hero);
            Assert.That(Progress(sim).x, Is.EqualTo(2), "precondition");

            sim.Queue(new DismissCharacterRequest { Character = other });
            sim.Tick();

            Assert.That(sim.EntityManager.Exists(other), Is.False, "precondition: gone");
            Assert.That(Progress(sim).x, Is.EqualTo(1));
            sim.TurnInQuest(Quest, hero);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { QuestRefusals.NotFinished }));
        }

        /// <summary>The most that ever stood there is kept, so the claim works from anywhere later.</summary>
        [Test]
        public void Visit_CountsLivingMembersTogether_KeepsTheMost()
        {
            using var sim = Party(out var hero, out _, Visit(2));
            var group = GroupOf(sim, hero);
            Assert.That(Progress(sim).x, Is.Zero, "in another location");

            Send(sim, group, "field");
            Assert.That(Progress(sim).x, Is.EqualTo(2));

            Send(sim, group, NpcContent.Arena);
            Assert.That(Progress(sim).x, Is.EqualTo(2), "kept");
            sim.Teleport(hero, _beside);
            sim.TurnInQuest(Quest, hero);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CompletedQuests, Does.Contain(new ContentId(Quest)));
        }

        /// <summary>Review Focus 5 of the village's plan: a companion lying there doesn't count, and once raised on the spot it does.</summary>
        [Test]
        public void Visit_CompanionDead_CountsOnceRaisedThere()
        {
            var visit = new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Visit, Location = NpcContent.Arena, Count = 2 };
            using var sim = new SimTestWorld(new ReviveContent().Add(_training.Create(visit)), enemyDecisions: false);
            var crew = _npcs.Crew(sim, 2);
            var (hero, companion) = (crew[0], crew[1]);
            sim.RequestDamage(companion, 100_000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(companion), Is.True, "precondition");
            Take(sim, hero);
            Assert.That(Progress(sim).x, Is.EqualTo(1), "one lies");

            sim.SetKnownLevel(hero, ReviveContent.Resurrection, 1);
            sim.Equip(hero, ReviveContent.Staff, 0);
            sim.OrderSkill(hero, ReviveContent.Resurrection, companion);
            sim.Tick(ReviveContent.ImpactTicks + 1);
            Assert.That(Progress(sim).x, Is.EqualTo(1), "still getting up");
            sim.Tick(RiseTicks + 2);

            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(companion), Is.False, "precondition: raised");
            Assert.That(Progress(sim).x, Is.EqualTo(2));
        }

        /// <summary>A hero alone is one, and the companion who comes after counts with it.</summary>
        [Test]
        public void Visit_Alone_IsNotTogether()
        {
            using var sim = Party(out var hero, out var companion, Visit(2));
            var group = GroupOf(sim, hero);
            sim.Recall(group);
            sim.MoveMember(companion, Entity.Null);
            Send(sim, group, "field");
            Assert.That(Progress(sim).x, Is.EqualTo(1));

            sim.Recall(group);
            sim.MoveMember(companion, group);
            Send(sim, group, "field");
            Assert.That(Progress(sim).x, Is.EqualTo(2));
        }

        [Test]
        public void Visit_TwoGroupsOfOne_AreNotTogether()
        {
            using var sim = Party(out var hero, out var companion, Visit(2));
            var group = GroupOf(sim, hero);
            sim.Recall(group);
            sim.MoveMember(companion, Entity.Null);
            var other = sim.CreateGroup(companion);

            Send(sim, group, "field");
            Send(sim, other, "field");

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.EntityManager.GetComponentData<Group>(other).Location), "precondition");
            Assert.That(Progress(sim).x, Is.EqualTo(1));
        }

        /// <summary>Those who are there already count when the quest is taken.</summary>
        [Test]
        public void Visit_ThereAtTheTake_CountsAtOnce()
        {
            var content = _training.Create(new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Visit, Location = NpcContent.Arena, Count = 2 });
            using var sim = new SimTestWorld(content, enemyDecisions: false);
            var crew = _npcs.Crew(sim, 2);

            Take(sim, crew[0]);

            Assert.That(Progress(sim).x, Is.EqualTo(2));
        }

        /// <summary>It is looked at every tick, and the quests are gone through only when more stand there than ever.</summary>
        [Test]
        public void VisitUnmetOrMet_QuietTicks_NoFullPass()
        {
            using var sim = Party(out var hero, out var companion, Visit(2));
            var group = GroupOf(sim, hero);
            sim.Tick(5);
            int settled = FullPasses(sim);
            sim.Tick(5);
            Assert.That(FullPasses(sim), Is.EqualTo(settled), "nobody there");

            sim.Recall(group);
            sim.MoveMember(companion, Entity.Null);
            Send(sim, group, "field");
            sim.Tick(5);
            Assert.That(Progress(sim).x, Is.EqualTo(1), "precondition");
            settled = FullPasses(sim);
            sim.Tick(5);
            Assert.That(FullPasses(sim), Is.EqualTo(settled), "one there, seen already");

            sim.Recall(group);
            sim.MoveMember(companion, group);
            Send(sim, group, "field");
            sim.Tick(5);
            Assert.That(Progress(sim).x, Is.EqualTo(2), "precondition");
            settled = FullPasses(sim);
            sim.Tick(5);
            Assert.That(FullPasses(sim), Is.EqualTo(settled), "met");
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

        private QuestObjectiveDefinition Visit(int count)
        {
            return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Visit, Location = "field", Count = count };
        }

        /// <summary>As <see cref="Taken(ContentDefinitions, out Entity)"/>, by a group of two.</summary>
        private SimTestWorld Party(out Entity hero, out Entity companion, params QuestObjectiveDefinition[] objectives)
        {
            var sim = new SimTestWorld(_training.Create(objectives), enemyDecisions: false);
            try
            {
                var crew = _npcs.Crew(sim, 2);
                (hero, companion) = (crew[0], crew[1]);
                Take(sim, hero);
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        private Entity GroupOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(character).Group;
        }

        /// <summary>Through the hub into the location, and a tick there.</summary>
        private void Send(SimTestWorld sim, Entity group, string location)
        {
            if (sim.EntityManager.GetComponentData<Group>(group).Location != Entity.Null)
            {
                sim.Recall(group);
                Assert.That(sim.RejectionReasons(), Is.Empty, "precondition: recalled");
            }

            sim.SendGroup(group, location);
            Assert.That(sim.RejectionReasons(), Is.Empty, "precondition: sent");
            sim.Tick();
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
