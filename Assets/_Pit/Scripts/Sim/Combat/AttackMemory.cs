using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Remembers who attacked an enemy last (LastAttacker): whoever damaged it (ApplyDamageSystem), and whoever pushed it
    /// (ApplyPushSystem) or tried a debuff on it but for a taunt (ApplyEffectSystem), whether or not that did anything; after them whoever attacked one
    /// of its clan near it (CallForHelpSystem). Made in OnUpdate from up-to-date lookups.
    /// </summary>
    public struct AttackMemory
    {
        private ComponentLookup<LastAttacker> _lastAttackers;
        private ComponentLookup<Team> _teams;
        private LivingUnits _living;

        public AttackMemory(ComponentLookup<LastAttacker> lastAttackers, ComponentLookup<Team> teams, LivingUnits living)
        {
            _lastAttackers = lastAttackers;
            _teams = teams;
            _living = living;
        }

        /// <summary>
        /// Changes nothing for a target that remembers no attacker (a character), nor for a source of the target's own side or one
        /// that is no living unit in its location (any more: an arrow may outlive its shooter's stay).
        /// </summary>
        public void Notice(Entity target, Entity source, uint tick)
        {
            if (_lastAttackers.HasComponent(target) && _living.IsAliveInLocationOf(source, target) && _teams[source].Value != _teams[target].Value)
            {
                _lastAttackers[target] = new LastAttacker { Unit = source, Tick = tick };
            }
        }
    }
}
