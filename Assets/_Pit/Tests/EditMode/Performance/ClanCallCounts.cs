using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Combat;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// The enemies of a crowd that a call for help reached, tick by tick: those whose attacker was noted in the tick though nothing
    /// hit them in it.
    /// </summary>
    public sealed class ClanCallCounts
    {
        /// <summary>The enemies told in each tick.</summary>
        public List<int> Told { get; } = new List<int>();

        /// <summary>Call it after every measured tick. For a crowd whose every attack is a hit: a push or a failed debuff would count too.</summary>
        public void Look(SimTestWorld sim)
        {
            using var hits = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<HitEvent>());
            using var landed = hits.ToComponentDataArray<HitEvent>(Allocator.Temp);
            var hit = landed.Select(one => one.Target).ToHashSet();
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LastAttacker>());
            using var enemies = query.ToEntityArray(Allocator.Temp);
            Told.Add(enemies.Count(enemy => !hit.Contains(enemy) && WasNotedNow(sim, enemy)));
        }

        public string Describe()
        {
            return $"rats told of an attack on another {Told.Sum()}, per tick {Told.Average():F2} (most {Told.Max()}), in {Told.Count(told => told > 0)} of {Told.Count} ticks";
        }

        private bool WasNotedNow(SimTestWorld sim, Entity enemy)
        {
            var last = sim.EntityManager.GetComponentData<LastAttacker>(enemy);
            return last.Unit != Entity.Null && last.Tick == sim.CurrentTick;
        }
    }
}
