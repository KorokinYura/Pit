using Pit.Sim.Content;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// Whom no control takes hold of: an enemy that is EnemyBlob.IsControlImmune. Asked by what lands a stun (ApplyEffectSystem)
    /// and a knockback (ApplyPushSystem). Built on demand from a current read-only lookup.
    /// </summary>
    public readonly struct ControlImmunity
    {
        private readonly ComponentLookup<EnemyUnit> _enemies;

        public ControlImmunity(ComponentLookup<EnemyUnit> enemies)
        {
            _enemies = enemies;
        }

        public bool Covers(Entity unit, ref ContentBlob content)
        {
            if (!_enemies.TryGetComponent(unit, out var enemy))
            {
                return false;
            }

            int index = content.FindEnemy(enemy.DefinitionId);
            return index >= 0 && content.Enemies[index].IsControlImmune;
        }
    }
}
