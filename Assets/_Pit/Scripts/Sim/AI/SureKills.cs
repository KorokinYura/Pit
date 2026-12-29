using System;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Whom the characters' own shots in flight are sure to kill: the least the shots of one character at one enemy do together
    /// (SkillHits.LeastDamage) is no less than the enemy's health now. That character doesn't go for such an enemy by itself
    /// (AutobattleTargets, LoopedSkills), and the others of its spread group pick it last (GroupLeaders). For everybody else, and
    /// for an order or a use by hand, it is an enemy like any other.
    /// Collected once a tick, before anybody decides; without shots nothing is allocated. One led out of its territory
    /// (LedOut) regains health in every tick, so nobody is sure to kill it.
    /// </summary>
    internal struct SureKills
    {
        /// <summary>After Settle one entry for each enemy a character is sure to kill, sorted by the character.</summary>
        private NativeList<Aimed> _kills;

        /// <summary>Counts a shot in flight. One with no unit to fly to, or whose skill does no damage, is sure of nothing.</summary>
        public void Add(in Projectile shot, ref SkillHits hits, ref ContentBlob content, in CombatRules rules)
        {
            int skillIndex = content.FindSkill(shot.SkillId);
            if (skillIndex < 0)
            {
                return;
            }

            // Only its target: whoever a burst reaches beside it may step away.
            int damage = hits.LeastDamage(hits.OriginOf(shot), shot.Target, ref content.Skills[skillIndex], rules);
            if (damage <= 0)
            {
                return;
            }

            if (!_kills.IsCreated)
            {
                _kills = new NativeList<Aimed>(16, Allocator.Temp);
            }

            _kills.Add(new Aimed { Shooter = shot.Source, Target = shot.Target, Damage = damage });
        }

        /// <summary>Sums the counted shots of each character at each enemy and keeps the sums that kill.</summary>
        public void Settle(ComponentLookup<Health> healths, ComponentLookup<LedOut> ledOut)
        {
            if (!_kills.IsCreated)
            {
                return;
            }

            _kills.Sort();
            int count = 0;
            for (int i = 0; i < _kills.Length;)
            {
                var sum = _kills[i];
                for (i++; i < _kills.Length && _kills[i].CompareTo(sum) == 0; i++)
                {
                    sum.Damage += _kills[i].Damage;
                }

                bool isHealing = ledOut.HasComponent(sum.Target) && ledOut.IsComponentEnabled(sum.Target);
                if (!isHealing && healths.TryGetComponent(sum.Target, out var health) && sum.Damage >= health.Current)
                {
                    _kills[count++] = sum;
                }
            }

            _kills.Length = count;
        }

        /// <summary>Whom the character's own shots in flight are sure to kill. Ask it once for many enemies.</summary>
        public OwnKills Of(Entity character)
        {
            if (!_kills.IsCreated || _kills.Length == 0)
            {
                return default;
            }

            // Entity.Null comes before every enemy, so nothing is found and the complement says where the character's own begin.
            int first = _kills.BinarySearch(new Aimed { Shooter = character, Target = Entity.Null });
            first = first < 0 ? ~first : first;
            int end = first;
            while (end < _kills.Length && _kills[end].Shooter == character)
            {
                end++;
            }

            return new OwnKills(_kills.AsArray().GetSubArray(first, end - first));
        }

        public void Dispose()
        {
            if (_kills.IsCreated)
            {
                _kills.Dispose();
            }
        }

        /// <summary>One character's part of the list: seldom more than one or two enemies.</summary>
        public readonly struct OwnKills
        {
            private readonly NativeArray<Aimed> _kills;

            internal OwnKills(NativeArray<Aimed> kills)
            {
                _kills = kills;
            }

            public int Length => _kills.Length;

            public Entity this[int index] => _kills[index].Target;

            public bool Contains(Entity enemy)
            {
                for (int i = 0; i < _kills.Length; i++)
                {
                    if (_kills[i].Target == enemy)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>
        /// What a character's shots do to an enemy. The order by entity only brings equal pairs together and finds them again; no
        /// decision depends on it.
        /// </summary>
        internal struct Aimed : IComparable<Aimed>
        {
            public Entity Shooter;
            public Entity Target;
            /// <summary>Long: the sum of several hits of up to int.MaxValue.</summary>
            public long Damage;

            public int CompareTo(Aimed other)
            {
                int order = Compare(Shooter, other.Shooter);
                return order != 0 ? order : Compare(Target, other.Target);
            }

            private int Compare(Entity unit, Entity other)
            {
                int order = unit.Index.CompareTo(other.Index);
                return order != 0 ? order : unit.Version.CompareTo(other.Version);
            }
        }
    }
}
