using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Presentation.Roster
{
    /// <summary>
    /// The one read of whether a character's item may go into another character's bag now, as ItemCommandSystem would
    /// decide it: read-only, on the main thread after the simulation. A taker in the hub takes from anyone (the hub's
    /// rule), but nothing goes from or to a fallen character, as the system refuses a fallen character's items. Out in a
    /// location both must be living units in one location (LivingUnits.IsAliveInLocationOf both ways) and near enough
    /// (HandOverRule, the same call the system makes). Allocates nothing.
    /// </summary>
    public sealed class HandOverReach
    {
        private readonly EntityManager _entityManager;
        private readonly EntityQuery _config;

        public HandOverReach(World world)
        {
            _entityManager = world.EntityManager;
            // Owned by the world and disposed with it.
            _config = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
        }

        /// <summary>
        /// Whether the item in <paramref name="giver"/>'s container of kind <paramref name="from"/> may go into
        /// <paramref name="taker"/>'s inventory. Without a SimConfig (a subscene re-bake) nothing is: NotHere.
        /// </summary>
        public HandOver Check(Entity giver, ContainerKind from, Entity taker)
        {
            if (!_config.TryGetSingleton<SimConfig>(out var config))
            {
                return HandOver.NotHere;
            }

            if (IsInHub(taker))
            {
                return IsFallen(giver) || IsFallen(taker) ? HandOver.NotHere : HandOver.Allowed;
            }

            if (_entityManager.HasComponent<SharedStash>(giver))
            {
                return HandOver.NotHere;
            }

            bool isTogether = IsAlive(giver) && IsAlive(taker) && LocationOf(giver) == LocationOf(taker);
            var giverBody = isTogether ? Body(giver) : default;
            var takerBody = isTogether ? Body(taker) : default;
            return new HandOverRule(config).Check(from, ContainerKind.Inventory, isTogether, giverBody, takerBody);
        }

        /// <summary>As ItemContainers.IsInHub decides it for a character's inventory: its group is not out in a location.</summary>
        private bool IsInHub(Entity character)
        {
            if (!_entityManager.HasComponent<GroupMember>(character))
            {
                return false;
            }

            var group = _entityManager.GetComponentData<GroupMember>(character).Group;
            return !_entityManager.HasComponent<Group>(group) || _entityManager.GetComponentData<Group>(group).Location == Entity.Null;
        }

        /// <summary>As ItemContainers.IsFallen: nothing goes into or out of a fallen character's containers.</summary>
        private bool IsFallen(Entity owner)
        {
            return _entityManager.HasComponent<Fallen>(owner) && _entityManager.IsComponentEnabled<Fallen>(owner);
        }

        /// <summary>The living-unit test of LivingUnits: a unit (Team, Dead) with Dead disabled.</summary>
        private bool IsAlive(Entity unit)
        {
            return _entityManager.HasComponent<Team>(unit) && _entityManager.HasComponent<Dead>(unit) && !_entityManager.IsComponentEnabled<Dead>(unit);
        }

        private int LocationOf(Entity unit)
        {
            return _entityManager.GetSharedComponent<LocationId>(unit).Index;
        }

        private UnitBody Body(Entity unit)
        {
            return new UnitBody(_entityManager.GetComponentData<LocalTransform>(unit).Position.xy, _entityManager.GetComponentData<BodyRadius>(unit).Value);
        }
    }
}
