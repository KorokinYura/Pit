using Pit.Presentation.Roster;
using Pit.Sim.AI;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Unity.Entities;

namespace Pit.Presentation.Stats
{
    /// <summary>
    /// Reads one character's stats for a window, as long as that is open: read-only, with no allocation. A character
    /// that is gone keeps its last snapshot.
    /// </summary>
    public sealed class StatsReader
    {
        private readonly EntityManager _entityManager;
        private readonly RosterReader _roster;
        private readonly EntityQuery _rules;
        private readonly EntityQuery _statRules;
        private readonly Entity _character;

        /// <param name="rules">Of <see cref="DecisionRules"/>.</param>
        /// <param name="statRules">Of <see cref="StatRules"/>.</param>
        public StatsReader(World world, RosterReader roster, EntityQuery rules, EntityQuery statRules, Entity character)
        {
            _entityManager = world.EntityManager;
            _roster = roster;
            _rules = rules;
            _statRules = statRules;
            _character = character;
        }

        /// <summary>Its version changes only with what is in it.</summary>
        public ObservableData<StatsSnapshot> Snapshot { get; } = new ObservableData<StatsSnapshot>(default);

        /// <summary>Call after <see cref="RosterReader.Read"/> of the same frame.</summary>
        public void Read()
        {
            if (!_entityManager.HasComponent<FinalStats>(_character)
                || !_entityManager.HasComponent<CharacterStats>(_character)
                || !_entityManager.HasComponent<HeldWeapons>(_character)
                || !_entityManager.HasBuffer<StatModifier>(_character)
                || !_entityManager.HasComponent<HealThreshold>(_character)
                || !_entityManager.HasComponent<ManaThreshold>(_character)
                || !_entityManager.HasComponent<SearchRadius>(_character)
                || !_entityManager.HasComponent<BasicAttackUse>(_character)
                || !_entityManager.HasComponent<AutoAttack>(_character)
                || !_rules.TryGetSingleton<DecisionRules>(out var rules)
                || !_statRules.TryGetSingleton<StatRules>(out var statRules)
                || !_roster.Snapshot.Value.TryFindCharacter(_character, out var character))
            {
                return;
            }

            var next = new StatsSnapshot(
                character,
                ReadStats(statRules),
                _entityManager.GetComponentData<HealThreshold>(_character).Percent,
                _entityManager.GetComponentData<ManaThreshold>(_character).Percent,
                _entityManager.GetComponentData<SearchRadius>(_character).Value,
                rules.MinSearchRadius,
                rules.MaxSearchRadius,
                _entityManager.GetComponentData<BasicAttackUse>(_character).IsHeldBack,
                _entityManager.GetComponentData<AutoAttack>(_character).IsOn);
            if (!next.Equals(Snapshot.Value))
            {
                Snapshot.Set(next);
            }
        }

        private ShownStats ReadStats(in StatRules rules)
        {
            var final = _entityManager.GetComponentData<FinalStats>(_character).Value;
            final.AttackSpeed = rules.CalculateBasicAttackSpeed(final.AttackSpeed, _entityManager.GetComponentData<HeldWeapons>(_character));
            var classStats = _entityManager.GetComponentData<CharacterStats>(_character).Value;
            return new ShownStats(final, rules.CalculateCharacterStats(classStats, _entityManager.GetBuffer<StatModifier>(_character, true)));
        }
    }
}
