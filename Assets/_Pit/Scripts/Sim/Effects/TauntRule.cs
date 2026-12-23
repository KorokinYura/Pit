using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// The one rule of a taunt (EffectBlob.IsTaunt): whom it makes an enemy attack, and until when. It holds while its source
    /// is alive in the taunted unit's location and has not fallen since it was applied (one that a Rejoin raised at once is
    /// nobody's taunter any more). EnemyDecisionSystem asks for the taunter; EffectTickSystem ends a taunt that no longer
    /// holds. Both ask before the tick's countdown. Built in OnUpdate from up-to-date read-only lookups.
    /// </summary>
    public struct TauntRule
    {
        private LivingUnits _living;
        private ComponentLookup<Fallen> _fallen;
        private BufferLookup<ActiveEffect> _effects;
        private BlobAssetReference<ContentBlob> _content;

        public TauntRule(LivingUnits living, ComponentLookup<Fallen> fallen, BufferLookup<ActiveEffect> effects, BlobAssetReference<ContentBlob> content)
        {
            _living = living;
            _fallen = fallen;
            _effects = effects;
            _content = content;
        }

        /// <summary>
        /// Whether the taunt on the unit still holds in this tick, before the tick counts it down. A fall in the very tick the
        /// taunt was applied in came after it, so that ends it too.
        /// </summary>
        /// <param name="blob">The effect's content; it is a taunt.</param>
        public bool Holds(in ActiveEffect effect, ref EffectBlob blob, Entity taunted, uint tick)
        {
            // Applied in tick T with its full time, it is counted down first in T + 1.
            uint appliedTick = tick - 1 - (uint)(blob.FullTicks - effect.RemainingTicks);
            return _living.IsStillAliveInLocationOf(effect.Source, taunted, appliedTick, _fallen);
        }

        /// <summary>The unit whose taunt holds on this one in this tick, before the tick counts it down.</summary>
        public bool TryGetTaunter(Entity unit, uint tick, out Entity taunter)
        {
            var effects = _effects[unit];
            for (int i = 0; i < effects.Length; i++)
            {
                int index = _content.Value.FindEffect(effects[i].EffectId);
                if (index < 0)
                {
                    continue;
                }

                ref var blob = ref _content.Value.Effects[index];
                if (blob.IsTaunt && Holds(effects[i], ref blob, unit, tick))
                {
                    taunter = effects[i].Source;
                    return true;
                }
            }

            taunter = Entity.Null;
            return false;
        }
    }
}
