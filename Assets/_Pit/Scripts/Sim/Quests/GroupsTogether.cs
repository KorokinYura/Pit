using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// How many living members of one group stand in a location at once: what a Visit objective counts. Built in OnUpdate from up-to-date
    /// read-only lookups.
    /// </summary>
    public struct GroupsTogether
    {
        private readonly EntityQuery _groups;
        private readonly LocationLookup _registry;
        private readonly ComponentLookup<Location> _locations;
        private readonly ComponentLookup<Group> _places;
        private readonly BufferLookup<GroupMemberEntry> _members;
        private LivingUnits _living;

        /// <param name="groups">A query over Group.</param>
        public GroupsTogether(EntityQuery groups, LocationLookup registry, ComponentLookup<Location> locations, ComponentLookup<Group> places, BufferLookup<GroupMemberEntry> members, LivingUnits living)
        {
            _groups = groups;
            _registry = registry;
            _locations = locations;
            _places = places;
            _members = members;
            _living = living;
        }

        /// <summary>The most any group has there now; 0 where nobody is.</summary>
        public int CountMost(ContentId locationId)
        {
            if (!_registry.TryFindLocation(locationId, _locations, out var location))
            {
                return 0;
            }

            int index = _locations[location].Index;
            int most = 0;
            var groups = _groups.ToEntityArray(Allocator.Temp);
            for (int g = 0; g < groups.Length; g++)
            {
                if (_places[groups[g]].Location == location)
                {
                    most = math.max(most, CountLiving(_members[groups[g]], index));
                }
            }

            groups.Dispose();
            return most;
        }

        private int CountLiving(DynamicBuffer<GroupMemberEntry> members, int locationIndex)
        {
            int living = 0;
            for (int m = 0; m < members.Length; m++)
            {
                living += _living.IsAliveIn(members[m].Character, locationIndex) ? 1 : 0;
            }

            return living;
        }
    }
}
