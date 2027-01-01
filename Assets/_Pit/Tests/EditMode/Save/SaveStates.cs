using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Save
{
    /// <summary>World states shared by the save tests.</summary>
    public sealed class SaveStates
    {
        /// <summary>
        /// Gold 120, two free hires and an active character limit of 5; hero "a" at level 2 with 30 XP, a heal threshold of 35, a mana
        /// threshold of 45, its auto-attack off and the learned pack_mule, 5 locked rat tails in inventory slot 25, a +2 iron sword in the main
        /// hand and a copper ring in the second ring slot; hero "b" in a hub group with "a"; heal potions ×2 in stash slot 0
        /// and crystals ×4 in slot 2; rat_hunt (progress 1) and tail_collector (progress 2 and 1) taken, rat_hunt completed
        /// before; a +1 iron sword and 4 rat tails sold.
        /// </summary>
        public SimTestWorld CreateFullState(out Entity a, out Entity b, out Entity equippedSword, out Entity soldSword)
        {
            var sim = new SimTestWorld();
            try
            {
                Fill(sim, out a, out b, out equippedSword, out soldSword);
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private void Fill(SimTestWorld sim, out Entity a, out Entity b, out Entity equippedSword, out Entity soldSword)
        {
            a = sim.Hire("a", "warrior");
            b = sim.Hire("b", "warrior");
            sim.Gold = 500;
            sim.Learn(a, "pack_mule");
            sim.SetLevel(a, 2);
            sim.SetHealThreshold(a, 35);
            sim.SetManaThreshold(a, 45);
            sim.SetAutoAttack(a, false);
            sim.SetAutoLoot(a, false);
            sim.Put(sim.InventoryOf(a), 25, "rat_tail", 5, isLocked: true);
            equippedSword = CreateInstance(sim, "iron_sword", 2);
            sim.Put(sim.EquipmentOf(a), 0, "iron_sword", 1, instance: equippedSword);
            sim.Equip(a, "copper_ring", 7);
            sim.CreateGroup(a, b);

            var stash = sim.InventoryOf(sim.Stash);
            soldSword = CreateInstance(sim, "iron_sword", 1);
            sim.Put(stash, 0, "heal_potion", 2);
            sim.Put(stash, 1, "iron_sword", 1, instance: soldSword);
            sim.Put(stash, 2, "crystal", 4);
            sim.Put(stash, 3, "rat_tail", 4);
            sim.Sell(1, "iron_sword");
            sim.Sell(3, "rat_tail");

            sim.TakeQuest("rat_hunt");
            sim.TakeQuest("tail_collector");

            // Direct writes after the last tick, so no system recalculates them.
            var data = sim.EntityManager.GetComponentData<Character>(a);
            data.Xp = 30;
            sim.EntityManager.SetComponentData(a, data);
            sim.Gold = 120;
            sim.FreeHires = 2;
            sim.HiredCount = 7;
            sim.ActiveCharacterLimit = 5;
            var quests = sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity);
            quests[0] = new ActiveQuest { QuestId = quests[0].QuestId, Progress = new int4(1, 0, 0, 0) };
            quests[1] = new ActiveQuest { QuestId = quests[1].QuestId, Progress = new int4(2, 1, 0, 0) };
            sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId("rat_hunt") });
        }

        public Entity CreateInstance(SimTestWorld sim, string itemKey, int level)
        {
            var ids = sim.GetSingleton<PersistentIdAllocator>();
            ulong id = ids.Allocate();
            sim.SetSingleton(ids);
            var instance = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(instance, new ItemInstance { ItemId = new ContentId(itemKey) });
            sim.EntityManager.AddComponentData(instance, new Enhancement { Level = level });
            sim.EntityManager.AddComponentData(instance, new PersistentId { Value = id });
            return instance;
        }
    }
}
