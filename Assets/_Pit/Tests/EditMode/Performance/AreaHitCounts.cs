using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// What the area skills of a crowd's fighters did, tick by tick, by the events and the swings each tick left: the areas
    /// that landed, the enemies they hit, the second hits of the skills that land two, and every damage request that was applied.
    /// </summary>
    public sealed class AreaHitCounts
    {
        private readonly HashSet<ContentId> _twiceHitting;
        // The swings the last tick left going, by who swings.
        private Dictionary<Entity, Swing> _swings = new Dictionary<Entity, Swing>();
        // Of the swings going, those seen while they still had a hit after the next one, by who swings: their last hit is a second one.
        private readonly Dictionary<Entity, ContentId> _repeating = new Dictionary<Entity, ContentId>();

        /// <param name="twiceHitting">The skills that land two hits a use, upgrades counted.</param>
        public AreaHitCounts(params string[] twiceHitting)
        {
            _twiceHitting = twiceHitting.Select(key => new ContentId(key)).ToHashSet();
        }

        /// <summary>The areas that landed in each tick, those that hit nobody too.</summary>
        public List<int> Areas { get; } = new List<int>();

        /// <summary>
        /// The enemies those areas hit in each tick. A fighter's plain arrow that lands in the tick of its own burst counts in:
        /// the events don't tell them apart.
        /// </summary>
        public List<int> Targets { get; } = new List<int>();

        /// <summary>The damage requests applied in each tick, everybody's.</summary>
        public List<int> Damages { get; } = new List<int>();

        /// <summary>
        /// Over all ticks, how often each skill's second hit landed on somebody: the last hit of a swing that was seen before
        /// with one more to come, so a skill that lands only one hit counts nothing.
        /// </summary>
        public Dictionary<ContentId, int> SecondHits { get; } = new Dictionary<ContentId, int>();

        /// <summary>How many enemies an area hit on average.</summary>
        public double TargetsPerArea => (double)Targets.Sum() / Math.Max(1, Areas.Sum());

        /// <summary>
        /// How many enemies the areas hit beyond one each: nothing for skills that hit one enemy a use, and an area that hits
        /// nobody takes one away.
        /// </summary>
        public int HitsBeyondOne => Targets.Sum() - Areas.Sum();

        public int SecondHitsOf(string skill) => SecondHits.TryGetValue(new ContentId(skill), out int count) ? count : 0;

        /// <summary>Call it after every tick, first after one that isn't counted.</summary>
        public void Look(SimTestWorld sim, IReadOnlyList<Entity> fighters, bool isCounted)
        {
            if (isCounted)
            {
                Count(sim);
            }

            var swings = new Dictionary<Entity, Swing>();
            foreach (var fighter in fighters)
            {
                if (sim.EntityManager.HasComponent<Swing>(fighter) && sim.EntityManager.IsComponentEnabled<Swing>(fighter))
                {
                    swings[fighter] = sim.EntityManager.GetComponentData<Swing>(fighter);
                }

                Follow(fighter, swings);
            }

            _swings = swings;
        }

        public string Describe()
        {
            return $"areas {Areas.Sum()}, per tick {Areas.Average():F2} (most {Areas.Max()}), enemies hit by them {Targets.Sum()}, per area {TargetsPerArea:F2}, beyond one each {HitsBeyondOne}; " +
                $"second hits that landed {SecondHits.Values.Sum()}; damage requests per tick {Damages.Average():F2} (most {Damages.Max()})";
        }

        public string DescribeTick(int tick)
        {
            return $"{Damages[tick]} damage requests, {Areas[tick]} areas hitting {Targets[tick]}";
        }

        /// <summary>Marks a swing with a hit after its next one, and forgets the mark once that swing is over.</summary>
        private void Follow(Entity fighter, Dictionary<Entity, Swing> swings)
        {
            if (!swings.TryGetValue(fighter, out var swing))
            {
                _repeating.Remove(fighter);
            }
            else if (swing.HitsLeft > 0)
            {
                _repeating[fighter] = swing.SkillId;
            }
            else if (_repeating.TryGetValue(fighter, out var skill) && skill != swing.SkillId)
            {
                _repeating.Remove(fighter);
            }
        }

        private void Count(SimTestWorld sim)
        {
            var hits = Events<HitEvent>(sim);
            var areas = Events<AreaHitEvent>(sim);
            // A unit lands one swing a tick, so its blows in the tick of its area are the area's.
            var strikers = new HashSet<(Entity Source, bool IsShot)>();
            foreach (var area in areas)
            {
                strikers.Add((area.Source, area.IsShot));
            }

            Areas.Add(areas.Length);
            Targets.Add(hits.Count(hit => !hit.IsOverTime && strikers.Contains((hit.Source, hit.IsShot))));
            Damages.Add(hits.Length);

            var struck = hits.Where(hit => !hit.IsOverTime && !hit.IsShot).Select(hit => hit.Source).ToHashSet();
            foreach (var (fighter, swing) in _swings)
            {
                bool isSecondHit = swing.HitsLeft == 0 && _repeating.TryGetValue(fighter, out var skill) && skill == swing.SkillId;
                if (isSecondHit && _twiceHitting.Contains(swing.SkillId) && swing.ImpactTick <= sim.CurrentTick && struck.Contains(fighter))
                {
                    SecondHits[swing.SkillId] = SecondHits.GetValueOrDefault(swing.SkillId) + 1;
                }
            }
        }

        private T[] Events<T>(SimTestWorld sim) where T : unmanaged, IComponentData
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            using var events = query.ToComponentDataArray<T>(Allocator.Temp);
            return events.ToArray();
        }
    }
}
