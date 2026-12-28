using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// The shipped damage over time on the rats of a crowd: every one of them gets one of the three effects each tick, in turn,
    /// from a tank of its location. Every other application of an effect is weaker, so the one held refuses it, and the ones
    /// between renew it; both are counted. A tank keeps at a rat for a while: a rat goes for whoever wounded it last, so one
    /// whose tank changed every few ticks would turn as often.
    /// </summary>
    public sealed class CrowdWounds
    {
        /// <summary>How long one tank wounds a rat.</summary>
        private const int SourceTicks = 80;
        /// <summary>
        /// The attacks of an effect's applications in turn, in points: each effect's hit is above the least a hit takes
        /// (EffectRules.CalculateHitDamage), else all would be as strong, and low enough for the rats to live through many.
        /// </summary>
        private readonly int[] _attacks = { 9, 7 };
        private readonly string[] _effects = { "bleeding", "poison", MageContent.Burning };
        /// <summary>What was asked for before the tick, and whether the rat held that effect then.</summary>
        private readonly List<(Entity Enemy, ContentId Effect, bool IsHeld)> _asked = new List<(Entity, ContentId, bool)>();

        /// <summary>The hits of damage over time in each tick.</summary>
        public List<int> Hits { get; } = new List<int>();

        /// <summary>The effects on living rats after each tick.</summary>
        public List<int> Held { get; } = new List<int>();

        /// <summary>The applications in each tick that a stronger effect of the same kind refused.</summary>
        public List<int> Refused { get; } = new List<int>();

        /// <summary>The applications in each tick that took the place of the same effect.</summary>
        public List<int> Replacing { get; } = new List<int>();

        public void AddContent(ContentDefinitions content)
        {
            var shipped = new ShippedContent().Create().Effects;
            content.Effects.RemoveAll(effect => _effects.Contains(effect.Key));
            content.Effects.AddRange(shipped.Where(effect => _effects.Contains(effect.Key)));
        }

        /// <summary>Before a tick: what lands in it.</summary>
        public void Land(SimTestWorld sim, Entity[] tanks, int tick)
        {
            _asked.Clear();
            var entityManager = sim.EntityManager;
            var tanksByLocation = tanks.ToLookup(tank => entityManager.GetSharedComponent<LocationId>(tank).Index);
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<LocationId>());
            using var enemies = query.ToEntityArray(Allocator.Temp);
            foreach (var enemy in enemies)
            {
                // The content's other locations have rats too, and no tanks.
                var sources = tanksByLocation[entityManager.GetSharedComponent<LocationId>(enemy).Index].ToArray();
                if (sources.Length == 0)
                {
                    continue;
                }

                // Not the entity's index, which differs from run to run.
                int turn = (int)entityManager.GetComponentData<PersistentId>(enemy).Value + tick;
                var effect = new ContentId(_effects[turn % _effects.Length]);
                int attack = PointReads.Hundredths(_attacks[turn / _effects.Length % _attacks.Length]);
                _asked.Add((enemy, effect, entityManager.GetBuffer<ActiveEffect>(enemy, true).AsNativeArray().Any(held => held.EffectId == effect)));
                sim.Queue(new ApplyEffectRequest
                {
                    Target = enemy,
                    Source = sources[turn / SourceTicks % sources.Length],
                    EffectId = effect,
                    ChancePermille = 1000,
                    Level = 1,
                    PowerPercent = 100,
                    Attack = attack,
                    MagicAttack = attack,
                });
            }
        }

        /// <summary>Call it after every measured tick.</summary>
        public void Look(SimTestWorld sim)
        {
            Hits.Add(sim.Events<HitEvent>().Count(hit => hit.IsOverTime));
            var ids = _effects.Select(key => new ContentId(key)).ToHashSet();
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<ActiveEffect>(), ComponentType.Exclude<Dead>());
            using var enemies = query.ToEntityArray(Allocator.Temp);
            Held.Add(enemies.Sum(enemy => sim.EntityManager.GetBuffer<ActiveEffect>(enemy, true).AsNativeArray().Count(effect => ids.Contains(effect.EffectId))));

            // A rat that died in the tick says nothing of its application.
            var living = enemies.ToArray().ToHashSet();
            var landed = _asked.Where(asked => living.Contains(asked.Enemy))
                .Select(asked => (asked.IsHeld, HasLanded: sim.EntityManager.GetBuffer<ActiveEffect>(asked.Enemy, true).AsNativeArray().Any(effect => effect.EffectId == asked.Effect && effect.AppliedTick == sim.CurrentTick)))
                .ToArray();
            Refused.Add(landed.Count(application => !application.HasLanded));
            Replacing.Add(landed.Count(application => application.HasLanded && application.IsHeld));
        }

        public string Describe(double[] tickMs)
        {
            var ticks = Enumerable.Range(0, Hits.Count).ToLookup(tick => Hits[tick] > 0, tick => tickMs[tick]);
            return $"effects on rats per tick {Held.Average():F0} (fewest {Held.Min()}); applications refused {Refused.Average():F0} (fewest {Refused.Min()}), replacing {Replacing.Average():F0} (fewest {Replacing.Min()}); the {ticks[true].Count()} ticks with hits of damage over time, up to {Hits.Max()} hits: {ticks[true].Average():F3} ms (worst {ticks[true].Max():F3}); the {ticks[false].Count()} others: {ticks[false].Average():F3} ms (worst {ticks[false].Max():F3})";
        }
    }
}
