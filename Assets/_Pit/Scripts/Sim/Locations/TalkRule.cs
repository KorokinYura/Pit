using Pit.Sim.Core;
using Pit.Sim.Physics;
using Unity.Mathematics;

namespace Pit.Sim.Locations
{
    /// <summary>
    /// Whether a character stands near enough to an NPC to talk to it: at most SimConfig.TalkRange from its body's edge to the NPC's
    /// place, walls or not. The arrival of an approach order (ManualOrders), a take and a claim of the NPC's quest (QuestGivers) and
    /// the NPC's window (TalkReach) ask this one call, so they can't disagree.
    /// </summary>
    public readonly struct TalkRule
    {
        private readonly float _range;

        public TalkRule(in SimConfig config)
        {
            _range = config.TalkRange;
        }

        /// <param name="isTogether">The character is a living unit in the NPC's location (LivingUnits); its body is read only then.</param>
        public bool CanTalk(bool isTogether, in UnitBody character, float2 npcPlace)
        {
            return isTogether && character.EdgeDistanceTo(npcPlace) <= _range;
        }
    }
}
