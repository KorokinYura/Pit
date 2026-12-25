using System.Collections.Generic;
using System.Linq;
using Pit.Sim.AI;
using Pit.Sim.Movement;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Which units of a test world followed their target by memory alone (ChaseMemory.Spend) in each tick, and which of those searched
    /// for a path in it, read from the components every tick left. A unit that a stun, a swing or a push held in the step before pays
    /// nothing and is missed for that tick.
    /// </summary>
    public sealed class MemoryFollowers
    {
        private readonly Dictionary<Entity, ChasedTarget> _last = new Dictionary<Entity, ChasedTarget>();
        private readonly HashSet<Entity> _following = new HashSet<Entity>();

        /// <summary>The followers of each counted tick.</summary>
        public List<int> Following { get; } = new List<int>();

        /// <summary>The path requests they made in each counted tick.</summary>
        public List<int> Searches { get; } = new List<int>();

        /// <summary>Whether the unit followed by memory alone in the last tick.</summary>
        public bool IsFollowing(Entity unit) => _following.Contains(unit);

        /// <summary>Call it after every tick, first after one that isn't counted.</summary>
        public void Look(SimTestWorld sim, bool isCounted)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ChasedTarget>(), ComponentType.ReadOnly<PathState>());
            using var units = query.ToEntityArray(Allocator.Temp);
            using var chased = query.ToComponentDataArray<ChasedTarget>(Allocator.Temp);
            using var paths = query.ToComponentDataArray<PathState>(Allocator.Temp);
            uint tick = sim.CurrentTick;
            int searches = 0;
            _following.Clear();
            for (int i = 0; i < units.Length; i++)
            {
                var last = _last.GetValueOrDefault(units[i]);
                _last[units[i]] = chased[i];
                // Only a tick that followed it by memory takes something off the walk; one that remembered it anew says so by its tick.
                if (chased[i].Unit != Entity.Null && chased[i].Unit == last.Unit && chased[i].WalkLeft < last.WalkLeft && chased[i].RememberedTick != tick)
                {
                    _following.Add(units[i]);
                    searches += paths[i].SearchTick == tick ? 1 : 0;
                }
            }

            if (isCounted)
            {
                Following.Add(_following.Count);
                Searches.Add(searches);
            }
        }

        /// <summary>Of the counted ticks from <paramref name="first"/> on.</summary>
        public string Describe(int first = 0)
        {
            var following = Following.Skip(first).ToList();
            var searches = Searches.Skip(first).ToList();
            return $"following by memory alone {following.Average():F2} a tick (most {following.Max()}, some in {following.Count(count => count > 0)} of {following.Count} ticks), "
                + $"their path requests {searches.Average():F2} a tick (most {searches.Max()}, {searches.Sum()} in all)";
        }
    }
}
