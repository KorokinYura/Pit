using Pit.Sim.Core;
using Pit.Sim.Physics;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Whether an item may go from one character into another's container out in a location (the taker is not in the
    /// hub): only into the taker's inventory, only from the giver's inventory or equipment, only while both are living
    /// units in one location, and only while their bodies' edges are at most SimConfig.HandOverDistance apart. The hub's
    /// rule doesn't ask it. ItemCommandSystem and the interface (HandOverReach) ask this one call, so they can't disagree.
    /// </summary>
    public readonly struct HandOverRule
    {
        private readonly float _distance;

        public HandOverRule(in SimConfig config)
        {
            _distance = config.HandOverDistance;
        }

        /// <param name="isTogether">Both are living units in one location (LivingUnits); the bodies are read only then.</param>
        public HandOver Check(ContainerKind from, ContainerKind to, bool isTogether, in UnitBody giver, in UnitBody taker)
        {
            bool isFromCharacter = from == ContainerKind.Inventory || from == ContainerKind.Equipment;
            if (to != ContainerKind.Inventory || !isFromCharacter || !isTogether)
            {
                return HandOver.NotHere;
            }

            return giver.EdgeDistanceTo(taker) > _distance ? HandOver.TooFar : HandOver.Allowed;
        }
    }
}
