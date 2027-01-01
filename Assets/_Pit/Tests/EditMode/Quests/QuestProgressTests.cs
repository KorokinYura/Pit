using System.Linq;
using NUnit.Framework;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Quests
{
    public sealed class QuestProgressTests
    {
        [Test]
        public void KillInQuestLocation_Progresses()
        {
            using var sim = Started();
            var hero = SendHero(sim, "field");
            sim.TakeQuest("rat_hunt");

            Kill(sim, hero, "rat", "field");

            Assert.That(Progress(sim, "rat_hunt").x, Is.EqualTo(1));
        }

        [Test]
        public void KillElsewhere_NotCounted()
        {
            using var sim = Started();
            var hero = SendHero(sim, "arena");
            sim.TakeQuest("rat_hunt");

            Kill(sim, hero, "rat", "arena");

            Assert.That(Progress(sim, "rat_hunt").x, Is.EqualTo(0));
        }

        [Test]
        public void AnyLocationQuest_CountsEverywhere()
        {
            using var sim = Started();
            var hero = SendHero(sim, "arena");
            sim.TakeQuest("tail_collector");

            Kill(sim, hero, "rat", "arena");

            Assert.That(Progress(sim, "tail_collector").x, Is.EqualTo(1));
        }

        [Test]
        public void AnyLocationChainQuest_CountsInArena()
        {
            using var sim = Started();
            var hero = SendHero(sim, "arena");
            sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId("rat_hunt") });
            sim.TakeQuest("king_slayer");

            Kill(sim, hero, "rat_king", "arena");

            Assert.That(Progress(sim, "king_slayer").x, Is.EqualTo(1));
        }

        [Test]
        public void OtherEnemy_NotCounted()
        {
            using var sim = Started();
            var hero = SendHero(sim, "field");
            sim.TakeQuest("rat_hunt");

            Kill(sim, hero, "rat_king", "field");

            Assert.That(Progress(sim, "rat_hunt").x, Is.EqualTo(0));
        }

        [Test]
        public void Progress_CapsAtKillCount()
        {
            using var sim = Started();
            var hero = SendHero(sim, "field");
            sim.TakeQuest("rat_hunt");

            Kill(sim, hero, "rat", "field", 4);

            Assert.That(Progress(sim, "rat_hunt").x, Is.EqualTo(3));
            Assert.That(sim.ActiveQuests.Length, Is.EqualTo(1), "nothing is claimed automatically");
        }

        [Test]
        public void KillByCharacterOutsideAGroup_NotCounted()
        {
            using var sim = Started();
            SendHero(sim, "field");
            var loner = sim.Hire("loner", "warrior");
            sim.TakeQuest("rat_hunt");

            Kill(sim, loner, "rat", "field");
            Kill(sim, Entity.Null, "rat", "field");

            Assert.That(Progress(sim, "rat_hunt").x, Is.EqualTo(0));
        }

        [Test]
        public void BringItems_ProgressFollowsStash()
        {
            using var sim = Started();
            sim.TakeQuest("tail_collector");

            sim.Give(sim.Stash, "rat_tail", 2);
            sim.Tick();
            Assert.That(Progress(sim, "tail_collector").y, Is.EqualTo(2));

            sim.Give(sim.Stash, "rat_tail", 5);
            sim.Tick();
            Assert.That(Progress(sim, "tail_collector").y, Is.EqualTo(3), "capped at the objective's count");

            sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Clear();
            sim.Tick();
            Assert.That(Progress(sim, "tail_collector").y, Is.EqualTo(0));
        }

        [Test]
        public void BringItems_CharacterInventoryNotCounted()
        {
            using var sim = Started();
            var hero = sim.Hire("hero", "warrior");
            sim.TakeQuest("tail_collector");

            sim.Give(hero, "rat_tail", 3);
            sim.Tick();

            Assert.That(Progress(sim, "tail_collector").y, Is.EqualTo(0));
        }

        /// <summary>A dismissed character's level counts no more, also one that carried nothing, whose going touches no other input.</summary>
        [Test]
        public void ReachLevel_TheHighestDismissed_ProgressFollows()
        {
            using var sim = Started();
            sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var worn = sim.EntityManager.GetBuffer<EquipmentSlot>(b);
            for (int i = 0; i < worn.Length; i++)
            {
                worn[i] = new EquipmentSlot { Kind = worn[i].Kind };
            }

            sim.SetLevel(b, 3);
            sim.TakeQuest("veteran");
            sim.Tick(2);
            Assert.That(Progress(sim, "veteran").x, Is.EqualTo(3), "precondition");

            sim.Queue(new DismissCharacterRequest { Character = b });
            sim.Tick();

            Assert.That(sim.EntityManager.Exists(b), Is.False, "precondition: gone");
            Assert.That(Progress(sim, "veteran").x, Is.EqualTo(1));
        }

        [Test]
        public void ReachLevel_ProgressIsHighestLevel()
        {
            using var sim = Started();
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            sim.TakeQuest("veteran");

            sim.SetLevel(b, 2);
            sim.Tick();
            Assert.That(Progress(sim, "veteran").x, Is.EqualTo(2));

            sim.SetLevel(a, 5);
            sim.Tick();
            Assert.That(Progress(sim, "veteran").x, Is.EqualTo(3), "capped at the objective's level");
        }

        [Test]
        public void TurnIn_MultiObjective_NeedsAll()
        {
            using var sim = Started();
            var hero = SendHero(sim, "field");
            sim.TakeQuest("tail_collector");
            Kill(sim, hero, "rat", "field", 2);
            sim.Give(sim.Stash, "rat_tail", 2);

            sim.TurnInQuest("tail_collector");
            Assert.That(RejectionReason(sim), Is.EqualTo("The quest is not finished."), "two tails of three");

            sim.Give(sim.Stash, "rat_tail", 2);
            long gold = sim.Gold;
            sim.TurnInQuest("tail_collector");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(gold + 40));
            Assert.That(CountInStash(sim, "rat_tail"), Is.EqualTo(1), "three tails taken, the rest stays");
            Assert.That(sim.ActiveQuests, Is.Empty);
        }

        [Test]
        public void TurnIn_BringItems_ChecksStashNow()
        {
            using var sim = Started();
            var hero = SendHero(sim, "field");
            sim.TakeQuest("tail_collector");
            Kill(sim, hero, "rat", "field", 2);
            sim.Give(sim.Stash, "rat_tail", 3);
            sim.Tick();
            Assert.That(Progress(sim, "tail_collector").y, Is.EqualTo(3));

            // The tails are sold earlier in the same tick as the claim, so the stored progress is stale.
            sim.Queue(new SellRequest(), new SellRequestLine { Slot = 0, ItemId = new ContentId("rat_tail"), Count = 3 });
            sim.TurnInQuest("tail_collector");

            Assert.That(RejectionReason(sim), Is.EqualTo("The quest is not finished."));
            Assert.That(CountInStash(sim, "rat_tail"), Is.EqualTo(0));
            Assert.That(sim.ActiveQuests.Length, Is.EqualTo(1));
        }

        [Test]
        public void TurnIn_TakesLockedStashItems()
        {
            using var sim = Started();
            var hero = SendHero(sim, "field");
            sim.TakeQuest("tail_collector");
            Kill(sim, hero, "rat", "field", 2);
            sim.Give(sim.Stash, "rat_tail", 3);
            var slots = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash);
            slots[0] = new InventorySlot { ItemId = slots[0].ItemId, Count = slots[0].Count, IsLocked = true };

            sim.TurnInQuest("tail_collector");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(CountInStash(sim, "rat_tail"), Is.EqualTo(0), "locked stacks are taken, as crafting does");
        }

        [Test]
        public void TurnIn_GivesGoldAndItemsToStash()
        {
            using var sim = Started();
            var hero = SendHero(sim, "field");
            sim.TakeQuest("rat_hunt");
            Kill(sim, hero, "rat", "field", 3);
            long gold = sim.Gold;

            sim.TurnInQuest("rat_hunt");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(gold + 30));
            Assert.That(CountInStash(sim, "rage_potion"), Is.EqualTo(1));
            Assert.That(sim.ActiveQuests, Is.Empty);
            Assert.That(sim.CompletedQuests, Is.EqualTo(new[] { new ContentId("rat_hunt") }));
            sim.TakeQuest("rat_hunt");
            Assert.That(Rejections(sim), Is.EqualTo(0), "repeatable");
        }

        [Test]
        public void TurnIn_Repeatable_CanBeTakenAgainFromZero()
        {
            using var sim = Started();
            var hero = SendHero(sim, "field");
            sim.TakeQuest("rat_hunt");
            Kill(sim, hero, "rat", "field", 3);
            sim.TurnInQuest("rat_hunt");

            sim.TakeQuest("rat_hunt");
            Kill(sim, hero, "rat", "field", 3);
            sim.TurnInQuest("rat_hunt");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.CompletedQuests, Is.EqualTo(new[] { new ContentId("rat_hunt") }), "recorded once");
            Assert.That(CountInStash(sim, "rage_potion"), Is.EqualTo(2));
        }

        [Test]
        public void TurnIn_UnlocksChain()
        {
            using var sim = Started();
            var hero = SendHero(sim, "field");
            sim.TakeQuest("king_slayer");
            Assert.That(RejectionReason(sim), Is.EqualTo("The quest needs another quest completed first."));

            sim.TakeQuest("rat_hunt");
            Kill(sim, hero, "rat", "field", 3);
            sim.TurnInQuest("rat_hunt");
            sim.TakeQuest("king_slayer");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.ActiveQuests.Select(quest => quest.QuestId), Is.EqualTo(new[] { new ContentId("king_slayer") }));
        }

        [Test]
        public void TurnIn_OneTime_CannotBeTakenAgain()
        {
            using var sim = Started();
            sim.SetLevel(sim.Hire("hero", "warrior"), 3);
            sim.TakeQuest("veteran");

            sim.TurnInQuest("veteran");
            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(200));

            sim.TakeQuest("veteran");
            Assert.That(RejectionReason(sim), Is.EqualTo("The quest is already completed."));
        }

        [Test]
        public void TurnIn_Unfinished_Rejected()
        {
            using var sim = Started();
            var hero = SendHero(sim, "field");
            sim.TakeQuest("rat_hunt");
            Kill(sim, hero, "rat", "field", 2);

            sim.TurnInQuest("rat_hunt");

            Assert.That(RejectionReason(sim), Is.EqualTo("The quest is not finished."));
            Assert.That(Progress(sim, "rat_hunt").x, Is.EqualTo(2), "progress is kept");
            Assert.That(sim.CompletedQuests, Is.Empty);
        }

        [Test]
        public void TurnIn_NotTaken_Rejected()
        {
            using var sim = Started();
            sim.SetLevel(sim.Hire("hero", "warrior"), 3);

            sim.TurnInQuest("veteran");

            Assert.That(RejectionReason(sim), Is.EqualTo("The quest is not taken."));
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void TurnIn_TwiceInOneTick_PaysOnce()
        {
            using var sim = Started();
            sim.SetLevel(sim.Hire("hero", "warrior"), 3);
            sim.TakeQuest("veteran");

            for (int i = 0; i < 2; i++)
            {
                sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new TurnInQuestRequest { QuestId = new ContentId("veteran") });
            }

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("The quest is not taken."));
            Assert.That(sim.Gold, Is.EqualTo(200));
        }

        [Test]
        public void TurnIn_QuestRemovedFromContent_RejectedButCanBeAbandoned()
        {
            using var sim = Started();
            sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity).Add(new ActiveQuest { QuestId = new ContentId("removed_quest") });

            sim.TurnInQuest("removed_quest");
            Assert.That(RejectionReason(sim), Is.EqualTo("Unknown quest."));

            sim.AbandonQuest("removed_quest");
            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.ActiveQuests, Is.Empty);
        }

        /// <summary>Review Focus 3: a steady tick moves neither the quest log's nor the stash's change version, so their readers skip it.</summary>
        [Test]
        public void QuestProgress_NothingChanged_VersionsStay()
        {
            using var sim = Started();
            var hero = sim.Hire("hero", "warrior");
            sim.TakeQuest("rat_hunt");
            sim.TakeQuest("tail_collector");
            sim.TakeQuest("veteran");
            sim.Give(sim.Stash, "rat_tail", 1);
            sim.SetLevel(hero, 2);
            sim.Tick();
            Assert.That(Progress(sim, "tail_collector").y, Is.EqualTo(1));
            Assert.That(Progress(sim, "veteran").x, Is.EqualTo(2));
            uint quests = sim.ChangeVersionOf<ActiveQuest>(sim.QuestLogEntity);
            uint stash = sim.ChangeVersionOf<InventorySlot>(sim.Stash);

            sim.Tick(3);

            Assert.That(sim.ChangeVersionOf<ActiveQuest>(sim.QuestLogEntity), Is.EqualTo(quests), "the quest log");
            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(stash), "the stash");
        }

        [Test]
        public void QuestProgress_NoQuestTaken_VersionsStay()
        {
            using var sim = Started();
            sim.Give(sim.Stash, "rat_tail", 1);
            sim.Tick();
            uint quests = sim.ChangeVersionOf<ActiveQuest>(sim.QuestLogEntity);
            uint stash = sim.ChangeVersionOf<InventorySlot>(sim.Stash);

            sim.Tick(3);

            Assert.That(sim.ChangeVersionOf<ActiveQuest>(sim.QuestLogEntity), Is.EqualTo(quests), "the quest log");
            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(stash), "the stash");
        }

        [Test]
        public void QuestProgress_KillCounted_OnlyThatQuestWritten()
        {
            using var sim = Started();
            var hero = SendHero(sim, "field");
            sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId("rat_hunt") });
            sim.TakeQuest("rat_hunt");
            sim.TakeQuest("king_slayer");
            sim.TakeQuest("veteran");
            sim.Tick();
            var before = sim.ActiveQuests;
            uint quests = sim.ChangeVersionOf<ActiveQuest>(sim.QuestLogEntity);
            uint stash = sim.ChangeVersionOf<InventorySlot>(sim.Stash);

            Kill(sim, hero, "rat", "field");

            var after = sim.ActiveQuests;
            Assert.That(after[0].Progress.x, Is.EqualTo(1), "rat_hunt counted the kill");
            Assert.That(after.Skip(1), Is.EqualTo(before.Skip(1)), "the other quests as they were");
            Assert.That(sim.ChangeVersionOf<ActiveQuest>(sim.QuestLogEntity), Is.Not.EqualTo(quests), "the quest log written");
            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(stash), "the stash never written");
        }

        [Test]
        public void QuestProgress_StashCountChanged_BringUpdated()
        {
            using var sim = Started();
            sim.TakeQuest("tail_collector");
            sim.Tick();
            uint quests = sim.ChangeVersionOf<ActiveQuest>(sim.QuestLogEntity);

            sim.Give(sim.Stash, "rat_tail", 2);
            uint given = sim.ChangeVersionOf<InventorySlot>(sim.Stash);
            sim.Tick();

            Assert.That(Progress(sim, "tail_collector").y, Is.EqualTo(2));
            Assert.That(sim.ChangeVersionOf<ActiveQuest>(sim.QuestLogEntity), Is.Not.EqualTo(quests), "the quest log written");
            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(given), "the stash only read");
        }

        // The early-out: each input of the full pass, the only change on its tick, after ticks that skipped the pass.

        [Test]
        public void Progress_StashItemArrives_Updates()
        {
            using var sim = Started();
            sim.TakeQuest("tail_collector");
            Settle(sim);

            sim.Give(sim.Stash, "rat_tail", 2);
            sim.Tick();

            Assert.That(Progress(sim, "tail_collector").y, Is.EqualTo(2));
        }

        /// <summary>LevelUpSystem runs after the quest progress, so its level must be seen on the next tick, not lost.</summary>
        [Test]
        public void Progress_LevelUp_Updates()
        {
            using var sim = Started();
            var hero = sim.Hire("hero", "warrior");
            sim.TakeQuest("veteran");
            Settle(sim);
            Assert.That(Progress(sim, "veteran").x, Is.EqualTo(1));

            sim.Queue(new GiveXpRequest { Character = hero, Amount = 100 });
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<Character>(hero).Level, Is.EqualTo(2), "the level gained this tick");
            sim.Tick();

            Assert.That(Progress(sim, "veteran").x, Is.EqualTo(2));
        }

        [Test]
        public void Progress_Kill_Updates()
        {
            using var sim = Started();
            var hero = SendHero(sim, "field");
            sim.TakeQuest("rat_hunt");
            Settle(sim);

            Kill(sim, hero, "rat", "field");
            Assert.That(Progress(sim, "rat_hunt").x, Is.EqualTo(1));
            Settle(sim);
            Assert.That(Progress(sim, "rat_hunt").x, Is.EqualTo(1), "counted once");

            Kill(sim, hero, "rat", "field");
            Assert.That(Progress(sim, "rat_hunt").x, Is.EqualTo(2));
        }

        /// <summary>
        /// The killer falls in the tick of its kill, so nobody living gets experience and no character is written: the death
        /// alone starts the pass. The kill counts (characters-and-progression.md: a killer that died in the same tick too).
        /// </summary>
        [Test]
        public void Progress_KillByHeroDyingSameTick_Updates()
        {
            using var sim = Started();
            var hero = SendHero(sim, "field");
            sim.TakeQuest("rat_hunt");
            Settle(sim);
            long xp = sim.EntityManager.GetComponentData<Character>(hero).Xp;

            sim.RequestDamage(hero, 10000);
            Kill(sim, hero, "rat", "field");

            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: the hero fell in this tick");
            Assert.That(sim.EntityManager.GetComponentData<Character>(hero).Xp, Is.EqualTo(xp), "precondition: no experience given");
            Assert.That(Progress(sim, "rat_hunt").x, Is.EqualTo(1));
        }

        [Test]
        public void Progress_NewQuestTaken_Updates()
        {
            using var sim = Started();
            sim.SetLevel(sim.Hire("hero", "warrior"), 2);
            sim.TakeQuest("tail_collector");
            Settle(sim);

            sim.TakeQuest("veteran");

            Assert.That(Progress(sim, "veteran").x, Is.EqualTo(2), "on the tick it is taken");
        }

        /// <summary>Everything the first quest counts changed while no quest was taken, on ticks that returned at once.</summary>
        [Test]
        public void Progress_InputsChangedBeforeAnyQuest_CountedWhenTaken()
        {
            using var sim = Started();
            sim.Give(sim.Stash, "rat_tail", 2);
            sim.Tick(3);

            sim.TakeQuest("tail_collector");

            Assert.That(Progress(sim, "tail_collector").y, Is.EqualTo(2));
        }

        /// <summary>Review Focus 3: a load is written between ticks, and its first tick counts the loaded stash and levels.</summary>
        [Test]
        public void Progress_SaveLoaded_Updates()
        {
            SaveGame save;
            using (var original = Started())
            {
                original.SetLevel(original.Hire("hero", "warrior"), 2);
                original.TakeQuest("tail_collector");
                original.TakeQuest("veteran");
                // Given after the last tick, so the saved progress is behind the saved stash and level.
                original.Give(original.Stash, "rat_tail", 2);
                original.SetLevel(original.FindCharacter("hero"), 3);
                save = new SaveWriter().Write(original.World);
            }

            using var sim = Started();
            // A quest of the world before the load, so the quest progress has made a pass there already.
            sim.TakeQuest("rat_hunt");
            Settle(sim);
            new SaveLoader().Load(sim.World, save);
            Assert.That(Progress(sim, "tail_collector").y, Is.EqualTo(0), "precondition: the saved progress is behind");
            sim.Tick();

            Assert.That(Progress(sim, "tail_collector").y, Is.EqualTo(2));
            Assert.That(Progress(sim, "veteran").x, Is.EqualTo(3));
        }

        /// <summary>The objectives' counts cap the progress, so replaced content (a re-streamed subscene) counts as a change.</summary>
        [Test]
        public void Progress_ContentReplaced_Updates()
        {
            using var sim = Started();
            sim.SetLevel(sim.Hire("hero", "warrior"), 5);
            sim.TakeQuest("veteran");
            Settle(sim);
            Assert.That(Progress(sim, "veteran").x, Is.EqualTo(3));
            var original = sim.GetSingleton<ContentDatabase>();
            var definitions = new TestContent().Create();
            definitions.Quests.Find(quest => quest.Key == "veteran").Objectives[0].Count = 4;
            var replaced = new ContentBlobBuilder().Build(definitions);
            try
            {
                sim.SetSingleton(new ContentDatabase { Blob = replaced });
                sim.Tick();

                Assert.That(Progress(sim, "veteran").x, Is.EqualTo(4));
            }
            finally
            {
                sim.SetSingleton(original);
                replaced.Dispose();
            }
        }

        /// <summary>Replaced content may land at the address of the freed one, so the pass goes by the write, not by the address.</summary>
        [Test]
        public void Progress_ContentReplacedAtSameAddress_Updates()
        {
            using var sim = Started();
            sim.SetLevel(sim.Hire("hero", "warrior"), 5);
            sim.TakeQuest("veteran");
            Settle(sim);
            var content = sim.GetSingleton<ContentDatabase>();
            content.Blob.Value.Quests[content.Blob.Value.FindQuest(new ContentId("veteran"))].Objectives[0].Count = 4;

            sim.SetSingleton(content);
            sim.Tick();

            Assert.That(Progress(sim, "veteran").x, Is.EqualTo(4));
        }

        /// <summary>A quiet tick returns before the full pass, with a group out in a location too, and the system's own write starts no new pass.</summary>
        [Test]
        public void Progress_NothingChanged_NoFullPass()
        {
            using var sim = Started();
            SendHero(sim, "field");
            sim.TakeQuest("tail_collector");
            sim.TakeQuest("veteran");
            Settle(sim);
            int settled = FullPasses(sim);

            sim.Tick(5);
            Assert.That(FullPasses(sim), Is.EqualTo(settled), "quiet ticks");

            sim.Give(sim.Stash, "rat_tail", 1);
            sim.Tick(5);
            Assert.That(Progress(sim, "tail_collector").y, Is.EqualTo(1));
            Assert.That(FullPasses(sim), Is.EqualTo(settled + 1), "one pass for the tail, none for the quest log it wrote");
        }

        /// <summary>Ticks until the writes of the set-up are behind the quest progress.</summary>
        private void Settle(SimTestWorld sim)
        {
            sim.Tick(3);
        }

        private int FullPasses(SimTestWorld sim)
        {
            var handle = sim.World.Unmanaged.GetExistingUnmanagedSystem<QuestProgressSystem>();
            return sim.World.Unmanaged.GetUnsafeSystemRef<QuestProgressSystem>(handle).FullPasses;
        }

        private SimTestWorld Started()
        {
            var sim = new SimTestWorld(ticks: 1);
            try
            {
                sim.DisableDecisions();
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private Entity SendHero(SimTestWorld sim, string locationKey)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), locationKey);
            return hero;
        }

        /// <summary>Spawns <paramref name="count"/> enemies in the location and kills them all in one tick, credited to <paramref name="killer"/>.</summary>
        private void Kill(SimTestWorld sim, Entity killer, string enemyKey, string locationKey, int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                var enemy = sim.SpawnEnemy(enemyKey, locationKey, new float2(3.5f + i, 5.5f));
                sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new DamageRequest { Target = enemy, Source = killer, Amount = PointReads.Hundredths(10000) });
            }

            sim.Tick();
        }

        private int4 Progress(SimTestWorld sim, string questKey)
        {
            return sim.ActiveQuests.Single(quest => quest.QuestId == new ContentId(questKey)).Progress;
        }

        private int CountInStash(SimTestWorld sim, string itemKey)
        {
            return sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).AsNativeArray().ToArray().Where(slot => slot.ItemId == new ContentId(itemKey)).Sum(slot => slot.Count);
        }

        private int Rejections(SimTestWorld sim)
        {
            return sim.CountEntitiesWith<CommandRejectedEvent>();
        }

        /// <summary>The reason of this tick's only rejection.</summary>
        private string RejectionReason(SimTestWorld sim)
        {
            Assert.That(Rejections(sim), Is.EqualTo(1));
            return sim.GetSingleton<CommandRejectedEvent>().Reason.ToString();
        }
    }
}
