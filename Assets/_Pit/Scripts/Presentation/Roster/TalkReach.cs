using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Presentation.Roster
{
    /// <summary>
    /// The one read of whether a character may talk to an NPC now, as the simulation would decide it (TalkRule, the same call):
    /// read-only, on the main thread after the simulation. Allocates nothing.
    /// </summary>
    public sealed class TalkReach
    {
        private readonly EntityManager _entityManager;
        private readonly EntityQuery _config;

        public TalkReach(World world)
        {
            _entityManager = world.EntityManager;
            // Owned by the world and disposed with it.
            _config = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
        }

        /// <summary>False for a character or an NPC that is gone, and without a SimConfig (a subscene re-bake).</summary>
        public bool CanTalk(Entity character, Entity npc)
        {
            bool isTogether = _entityManager.HasComponent<Npc>(npc) && IsAlive(character) && LocationOf(character) == LocationOf(npc);
            return isTogether && _config.TryGetSingleton<SimConfig>(out var config)
                && new TalkRule(config).CanTalk(true, Body(character), _entityManager.GetComponentData<LocalTransform>(npc).Position.xy);
        }

        /// <summary>The living-unit test of LivingUnits: a unit (Team, Dead) with Dead disabled.</summary>
        private bool IsAlive(Entity unit)
        {
            return _entityManager.HasComponent<Team>(unit) && _entityManager.HasComponent<Dead>(unit) && !_entityManager.IsComponentEnabled<Dead>(unit);
        }

        private int LocationOf(Entity entity)
        {
            return _entityManager.GetSharedComponent<LocationId>(entity).Index;
        }

        private UnitBody Body(Entity unit)
        {
            return new UnitBody(_entityManager.GetComponentData<LocalTransform>(unit).Position.xy, _entityManager.GetComponentData<BodyRadius>(unit).Value);
        }
    }
}
