using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Unity.Entities;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Which NPC of the watched location a screen point shows, for an order to walk up to it: only one with a quest at hand
    /// (<see cref="NpcQuests.HasAny"/>), hit on its drawn body. For any other the click is the ground's.
    /// </summary>
    public sealed class NpcPointer
    {
        private readonly PresentationScene _scene;
        private readonly NpcViews _npcs;
        private readonly UnitLooks _looks;
        private readonly NpcQuests _quests;

        public NpcPointer(PresentationScene scene, NpcViews npcs, UnitLooks looks, NpcQuests quests)
        {
            _scene = scene;
            _npcs = npcs;
            _looks = looks;
            _quests = quests;
        }

        /// <summary>The front-most one: the lower feet on screen first, then the smaller entity index. False in the hub view, which draws none.</summary>
        public bool TryPick(Vector2 screenPosition, out Entity npc)
        {
            npc = Entity.Null;
            float frontFeet = float.MaxValue;
            var viewPoint = _scene.ViewPointAt(screenPosition);
            // By index: a foreach over the interface would allocate its enumerator.
            var visible = _npcs.Visible;
            for (int i = 0; i < visible.Count; i++)
            {
                var candidate = visible[i];
                var feet = candidate.View.Position;
                bool isInFront = feet.y < frontFeet || (feet.y == frontFeet && candidate.Entity.Index < npc.Index);
                if (isInFront && _looks.PickAreaOf(candidate.View, feet).Contains(viewPoint) && _quests.HasAny(candidate.DefinitionId))
                {
                    npc = candidate.Entity;
                    frontFeet = feet.y;
                }
            }

            return npc != Entity.Null;
        }
    }
}
