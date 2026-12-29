using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>
    /// A guard in the arena who gives quests (Plan 08 M2 Task 4). The quest asks for one rat tail from the stash
    /// and gives two healing potions; the tests change it before they build a world.
    /// </summary>
    public sealed class NpcContent
    {
        public const string Arena = "arena";
        public const string Guard = DummyContent.Npc;
        public const string Quest = "report";
        public const string Reward = "heal_potion";

        /// <summary>Where the guard stands: the middle of the cell (6, 1), five cells right of the arena's entry (1.5, 1.5).</summary>
        public static readonly int2 Cell = new int2(6, 1);
        public static readonly float2 Place = new float2(6.5f, 1.5f);

        /// <summary>The test content with the guard and its quest.</summary>
        public ContentDefinitions Create()
        {
            var content = new TestContent().Create();
            Stand(content, Guard, Cell);
            AddQuest(content, Quest, Guard).RewardItems.Add(new QuestRewardDefinition { Item = Reward, Count = 2 });
            return content;
        }

        /// <summary>Puts an NPC of this key on a cell of the arena.</summary>
        public void Stand(ContentDefinitions content, string key, int2 cell)
        {
            content.Locations.Find(location => location.Key == Arena).Npcs.Add(new NpcDefinition { Key = key, Cell = cell, Faces = new float2(-1f, 0f) });
        }

        /// <summary>A one-time quest of this giver that asks only to bring one rat tail.</summary>
        public QuestDefinition AddQuest(ContentDefinitions content, string key, string giver)
        {
            var quest = new QuestDefinition
            {
                Key = key,
                Giver = giver,
                Objectives = new List<QuestObjectiveDefinition> { new QuestObjectiveDefinition { Kind = QuestObjectiveKind.BringItems, Item = "rat_tail", Count = 1 } },
            };
            content.Quests.Add(quest);
            return quest;
        }

        /// <summary>The arena as the catalog lists it, without a map: the asset index knows an NPC only from its location. The caller destroys it.</summary>
        public LocationAsset CreateArenaAsset(NpcAsset guard)
        {
            var arena = ScriptableObject.CreateInstance<LocationAsset>();
            arena.name = Arena;
            arena.DisplayName = "Arena";
            arena.Npcs.Add(new LocationAsset.NpcPlace { Npc = guard, Cell = Cell });
            return arena;
        }

        /// <summary>The NPC of this key whose place is nearest to the arena's corner.</summary>
        public Entity Find(SimTestWorld sim, string key = Guard)
        {
            using var query = sim.EntityManager.CreateEntityQuery(typeof(Npc));
            using var npcs = query.ToEntityArray(Allocator.Temp);
            var found = Entity.Null;
            foreach (var npc in npcs)
            {
                bool isNearer = found == Entity.Null || math.lengthsq(sim.LocalPosition(npc)) < math.lengthsq(sim.LocalPosition(found));
                if (sim.EntityManager.GetComponentData<Npc>(npc).DefinitionId == new ContentId(key) && isNearer)
                {
                    found = npc;
                }
            }

            return found;
        }

        /// <summary>A watched group of warriors at the arena's entry, all under manual control with their auto-attack off.</summary>
        /// <param name="name">The names' beginning: a second crew in one world needs another, since a character is found by its name.</param>
        public Entity[] Crew(SimTestWorld sim, int count = 1, string name = "hero")
        {
            var crew = new Entity[count];
            for (int i = 0; i < count; i++)
            {
                crew[i] = sim.Hire($"{name}{i}", "warrior");
            }

            var group = sim.CreateGroup(crew);
            sim.SendGroup(group, Arena);
            sim.Observe(group);
            foreach (var character in crew)
            {
                sim.SetAutoAttack(character, false);
                sim.SetControlMode(character, ControlMode.Manual);
            }

            return crew;
        }
    }
}
