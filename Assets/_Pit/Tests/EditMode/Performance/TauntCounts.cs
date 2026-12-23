using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Movement;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// What taunts did to the living enemies of a world, tick by tick, read from the state each tick left.
    /// </summary>
    public sealed class TauntCounts
    {
        private readonly ContentId _taunted = new ContentId(TauntContent.Taunted);
        // Every living enemy's target and taunter after the last tick, Entity.Null for none, and the time its taunt had left.
        private Dictionary<Entity, (Entity Target, Entity Taunter, int RemainingTicks)> _last = new Dictionary<Entity, (Entity Target, Entity Taunter, int RemainingTicks)>();

        // The world's rules, read at the first look.
        private int _tauntTicks;
        private int _repathIntervalTicks;

        /// <summary>The enemies that held a taunt after each tick.</summary>
        public List<int> Taunted { get; } = new List<int>();

        /// <summary>Those of them that were after their taunter (one taunted in that very tick decided before it).</summary>
        public List<int> AfterTaunter { get; } = new List<int>();

        /// <summary>Those of them on their way to it, not in reach of it yet.</summary>
        public List<int> Walking { get; } = new List<int>();

        /// <summary>Those on their way to a taunter that walks itself.</summary>
        public List<int> WalkingAfterWalker { get; } = new List<int>();

        /// <summary>The enemies a taunt landed on in each tick, those that held one already too.</summary>
        public List<int> Landed { get; } = new List<int>();

        /// <summary>The enemies whose taunter another one replaced in each tick: overlapping taunts.</summary>
        public List<int> TakenOver { get; } = new List<int>();

        /// <summary>The enemies that turned from one target to another in each tick.</summary>
        public List<int> Turned { get; } = new List<int>();

        /// <summary>The tick in which the most enemies turned at once, the first of them.</summary>
        public int MostTurnedTick => Turned.IndexOf(Turned.Max());

        /// <summary>Call it after every tick, first after one that isn't counted.</summary>
        public void Look(SimTestWorld sim, bool isCounted)
        {
            var entityManager = sim.EntityManager;
            if (_tauntTicks == 0)
            {
                ReadRules(sim);
            }

            using var query = entityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<EnemyTarget>(), ComponentType.ReadOnly<ActiveEffect>() },
                None = new[] { ComponentType.ReadOnly<Dead>() },
            });
            using var enemies = query.ToEntityArray(Allocator.Temp);
            var now = new Dictionary<Entity, (Entity Target, Entity Taunter, int RemainingTicks)>();
            int taunted = 0, afterTaunter = 0, walking = 0, afterWalker = 0, landed = 0, takenOver = 0, turned = 0;
            foreach (var enemy in enemies)
            {
                var target = entityManager.GetComponentData<EnemyTarget>(enemy).Value;
                var (taunter, remainingTicks) = TauntOn(sim, enemy);
                now[enemy] = (target, taunter, remainingTicks);
                var last = _last.GetValueOrDefault(enemy);
                turned += last.Target != Entity.Null && target != Entity.Null && last.Target != target ? 1 : 0;
                if (taunter == Entity.Null)
                {
                    continue;
                }

                taunted++;
                landed += last.Taunter == Entity.Null || remainingTicks >= last.RemainingTicks ? 1 : 0;
                takenOver += last.Taunter != Entity.Null && last.Taunter != taunter ? 1 : 0;
                if (target != taunter)
                {
                    continue;
                }

                afterTaunter++;
                if (entityManager.IsComponentEnabled<MoveIntent>(enemy))
                {
                    walking++;
                    afterWalker += entityManager.IsComponentEnabled<MoveIntent>(taunter) ? 1 : 0;
                }
            }

            _last = now;
            if (!isCounted)
            {
                return;
            }

            Taunted.Add(taunted);
            AfterTaunter.Add(afterTaunter);
            Walking.Add(walking);
            WalkingAfterWalker.Add(afterWalker);
            Landed.Add(landed);
            TakenOver.Add(takenOver);
            Turned.Add(turned);
        }

        public string Describe()
        {
            return $"taunted enemies {Taunted.Average():F2} (fewest {Taunted.Min()}, most {Taunted.Max()}), after their taunter {AfterTaunter.Average():F2}, of them walking to it {Walking.Average():F2} (most {Walking.Max()}), {WalkingAfterWalker.Average():F2} to one that walks itself; " +
                $"taunts landed on {Landed.Sum()} (most in a tick {Landed.Max()}), taken over by another taunter {TakenOver.Sum()}, turned to another target {Turned.Sum()} (most in a tick {Turned.Max()})";
        }

        /// <summary>What the taunts did in one tick.</summary>
        public string DescribeTick(int tick)
        {
            return $"taunts landed on {Landed[tick]}, {Turned[tick]} turned";
        }

        /// <summary>
        /// The tick T in which taunts landed on the most enemies, then T + 1, in which these turn, and every RepathIntervalTicks
        /// after it for as long as the taunt lasts, in which they search again together. Each with all the path requests of the
        /// world: only where no other taunt lands meanwhile are they one wave's.
        /// </summary>
        public string DescribeWave(double[] tickMs, IReadOnlyList<PathSearchCounts> searches)
        {
            int counted = Math.Max(1, Landed.Count - _tauntTicks);
            int landing = Landed.IndexOf(Landed.Take(counted).Max());
            var ticks = new List<int> { landing };
            for (int tick = landing + 1; tick <= landing + _tauntTicks && tick < Landed.Count; tick += _repathIntervalTicks)
            {
                ticks.Add(tick);
            }

            return $"from the tick in which taunts landed on the most enemies, {Landed[landing]} in tick T = {landing}, while they last: " +
                string.Join("; ", ticks.Select(tick => $"T+{tick - landing} {tickMs[tick]:F3} ms, {searches[tick].Searches} requests closing {searches[tick].ClosedCells} cells"));
        }

        private void ReadRules(SimTestWorld sim)
        {
            _repathIntervalTicks = sim.GetSingleton<MovementRules>().RepathIntervalTicks;
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            _tauntTicks = content.Effects[content.FindEffect(_taunted)].FullTicks;
        }

        /// <summary>Who taunts the enemy and for how long yet; Entity.Null for nobody.</summary>
        private (Entity Taunter, int RemainingTicks) TauntOn(SimTestWorld sim, Entity enemy)
        {
            foreach (var effect in sim.EntityManager.GetBuffer<ActiveEffect>(enemy, true))
            {
                if (effect.EffectId == _taunted)
                {
                    return (effect.Source, effect.RemainingTicks);
                }
            }

            return (Entity.Null, 0);
        }
    }
}
