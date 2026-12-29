using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// Whether a character may take or claim a quest where it stands: one an NPC gives (QuestBlob.GiverId) only beside that NPC
    /// (TalkRule), any other from anywhere. An NPC of several places gives its quests at each. Built in OnUpdate from up-to-date
    /// lookups; the NPCs are looked through only for a quest that has a giver.
    /// </summary>
    internal struct QuestGivers
    {
        private readonly TalkRule _rule;
        private readonly LivingUnits _living;
        private readonly EntityQuery _npcs;
        private ComponentLookup<Npc> _npcLookup;
        private ComponentLookup<LocalTransform> _transforms;
        private ComponentLookup<BodyRadius> _radii;

        /// <param name="npcs">A query over Npc, LocalTransform and LocationId.</param>
        public QuestGivers(in TalkRule rule, in LivingUnits living, EntityQuery npcs, ComponentLookup<Npc> npcLookup, ComponentLookup<LocalTransform> transforms, ComponentLookup<BodyRadius> radii)
        {
            _rule = rule;
            _living = living;
            _npcs = npcs;
            _npcLookup = npcLookup;
            _transforms = transforms;
            _radii = radii;
        }

        public bool IsFarFromGiver(Entity character, ref QuestBlob quest)
        {
            return !quest.GiverId.IsNone && !IsBeside(character, quest.GiverId);
        }

        private bool IsBeside(Entity character, ContentId npcId)
        {
            if (!_living.IsAlive(character))
            {
                return false;
            }

            var body = new UnitBody(_transforms[character].Position.xy, _radii[character].Value);
            var npcs = _npcs.ToEntityArray(Allocator.Temp);
            bool isBeside = false;
            for (int i = 0; i < npcs.Length && !isBeside; i++)
            {
                isBeside = _npcLookup[npcs[i]].DefinitionId == npcId
                    && _rule.CanTalk(_living.IsAliveInLocationOf(character, npcs[i]), body, _transforms[npcs[i]].Position.xy);
            }

            npcs.Dispose();
            return isBeside;
        }
    }
}
