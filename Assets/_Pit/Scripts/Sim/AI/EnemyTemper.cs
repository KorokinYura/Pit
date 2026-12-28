using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Whether an enemy is a calm passive one, which starts no fight by itself, as this tick's decisions of the enemies left it:
    /// they decide before characters.
    /// </summary>
    internal struct EnemyTemper
    {
        [ReadOnly] private ComponentLookup<EnemyUnit> _enemyUnits;
        [ReadOnly] private ComponentLookup<EnemyTarget> _targets;
        [ReadOnly] private ComponentLookup<LastAttacker> _lastAttackers;
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly DecisionRules _rules;
        private readonly uint _tick;

        public EnemyTemper(ComponentLookup<EnemyUnit> enemyUnits, ComponentLookup<EnemyTarget> targets, ComponentLookup<LastAttacker> lastAttackers, BlobAssetReference<ContentBlob> content, in DecisionRules rules, uint tick)
        {
            _enemyUnits = enemyUnits;
            _targets = targets;
            _lastAttackers = lastAttackers;
            _content = content;
            _rules = rules;
            _tick = tick;
        }

        public bool IsCalmPassive(Entity enemy)
        {
            if (_rules.IsAngry(_targets[enemy].Value, _lastAttackers[enemy], _tick))
            {
                return false;
            }

            ref var content = ref _content.Value;
            return content.Enemies[content.FindEnemy(_enemyUnits[enemy].DefinitionId)].Temperament == Temperament.Passive;
        }
    }
}
