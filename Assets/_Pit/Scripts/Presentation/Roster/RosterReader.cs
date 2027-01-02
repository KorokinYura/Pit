using System;
using System.Collections.Generic;
using Pit.Commands;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Roster
{
    /// <summary>
    /// Reads the groups and the pool for every window that lists them: read-only, with no allocation once warm. It is asked
    /// every frame and walks only on a new tick, the first time and after the save's load (<see cref="LoadStatus"/>, which may
    /// leave the tick number as it was): nothing else changes what it reads. While a baked singleton is missing it keeps the
    /// last snapshot and any walk due stays owed until it is back; its return alone makes none due. A group in a location
    /// is in combat while a living enemy targets a living member, and for
    /// <see cref="PresentationConfig.InCombatSeconds"/> of simulation time after the last tick one did. A member is attacked for
    /// <see cref="PresentationConfig.AttackedSeconds"/> after its <see cref="LastBlow"/>, whoever is watched.
    /// </summary>
    public sealed class RosterReader
    {
        private readonly EntityManager _entityManager;
        private readonly ContentAssetIndex _assets;
        private readonly TickClock _clock;
        private readonly PresentationConfig _look;
        private readonly EntityQuery _groups;
        private readonly EntityQuery _characters;
        private readonly EntityQuery _enemies;
        private readonly EntityQuery _config;
        private readonly EntityQuery _limit;
        private readonly EntityQuery _leveling;
        private readonly EntityQuery _wallet;
        private readonly CharacterHealth _health;
        private readonly CharacterMana _mana;
        private readonly LoadStatus _load;
        // The newest tick's targets, so a character many enemies target is looked at once.
        private readonly HashSet<Entity> _targets = new HashSet<Entity>();
        // The tick each group in a location was last targeted at.
        private readonly Dictionary<Entity, uint> _targetedAt = new Dictionary<Entity, uint>();
        // A walk is owed: the first one, and a new tick or the load since the last one (a missing singleton keeps it owed).
        private bool _isWalkDue = true;
        private bool _hasSeenLoad;
        // Filled at every walk; changes places with the shown one when it differs.
        private RosterSnapshot _next = new RosterSnapshot();

        public RosterReader(World world, ContentAssetIndex assets, TickClock clock, PresentationConfig look, CharacterHealth health, CharacterMana mana, LoadStatus load)
        {
            _entityManager = world.EntityManager;
            _assets = assets;
            _clock = clock;
            _look = look;
            _health = health;
            _mana = mana;
            _load = load;
            // Owned by the world and disposed with it.
            _groups = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<Group>(),
                ComponentType.ReadOnly<GroupMemberEntry>(),
                ComponentType.ReadOnly<GroupName>(),
                ComponentType.ReadOnly<GroupTactics>(),
                ComponentType.ReadOnly<PersistentId>());
            _characters = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<Character>(),
                ComponentType.ReadOnly<GroupMember>(),
                ComponentType.ReadOnly<PersistentId>());
            _enemies = _entityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<EnemyTarget>() },
                // Enableable: None matches it disabled.
                None = new[] { ComponentType.ReadOnly<Dead>() },
            });
            _config = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
            _limit = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ActiveCharacterLimit>());
            _leveling = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<LevelingRules>());
            _wallet = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<PlayerWallet>());
        }

        public ObservableData<RosterSnapshot> Snapshot { get; } = new ObservableData<RosterSnapshot>(new RosterSnapshot());

        /// <summary>
        /// The newest <see cref="Read"/> walked the world, so what the simulation changed may be new; for a reader that runs
        /// after it in the frame and skips the same frames.
        /// </summary>
        public bool HasWalked { get; private set; }

        /// <summary>Call after <see cref="TickClock.Observe"/> of the same frame.</summary>
        public void Read()
        {
            HasWalked = false;
            _isWalkDue |= _clock.IsNewTick || _load.IsDone != _hasSeenLoad;
            if (!_isWalkDue
                || !_config.TryGetSingleton<SimConfig>(out var config)
                || !_limit.TryGetSingleton<ActiveCharacterLimit>(out var limit)
                || !_leveling.TryGetSingleton<LevelingRules>(out var leveling))
            {
                return;
            }

            HasWalked = true;
            _isWalkDue = false;
            _hasSeenLoad = _load.IsDone;
            if (_clock.IsNewTick)
            {
                FindTargeted();
            }

            _next.Clear();
            _next.ActiveLimit = limit.Value;
            var wallet = _wallet.TryGetSingleton<PlayerWallet>(out var found) ? found : default;
            _next.Gold = wallet.Gold;
            _next.FreeHires = wallet.FreeHires;
            _next.HiredCount = wallet.HiredCount;
            _next.CharacterLimit = config.CharacterLimit;
            ReadGroups(config, leveling);
            ReadPool(config, leveling);
            if (_next.IsSameAs(Snapshot.Value))
            {
                return;
            }

            var previous = Snapshot.Value;
            Snapshot.Set(_next);
            _next = previous;
        }

        private void FindTargeted()
        {
            _targets.Clear();
            using var targets = _enemies.ToComponentDataArray<EnemyTarget>(Allocator.Temp);
            foreach (var target in targets)
            {
                if (target.Value != Entity.Null && _targets.Add(target.Value) && IsLivingCharacter(target.Value))
                {
                    _targetedAt[_entityManager.GetComponentData<GroupMember>(target.Value).Group] = _clock.Tick;
                }
            }
        }

        private bool IsLivingCharacter(Entity character)
        {
            return _entityManager.HasComponent<GroupMember>(character)
                && _entityManager.HasComponent<Dead>(character)
                && !_entityManager.IsComponentEnabled<Dead>(character);
        }

        private void ReadGroups(in SimConfig config, in LevelingRules leveling)
        {
            using var rows = InIdOrder(_groups);
            foreach (var row in rows)
            {
                var group = row.Entity;
                var location = _entityManager.GetComponentData<Group>(group).Location;
                bool isOut = _entityManager.HasComponent<Location>(location);
                var locationId = isOut ? _entityManager.GetComponentData<Location>(location).DefinitionId : default;
                if (!isOut)
                {
                    // Nothing is kept of a group that may be disbanded here.
                    _targetedAt.Remove(group);
                }

                // On every boss location and no other.
                bool isInBossLocation = _entityManager.HasComponent<BossRun>(location);
                int firstMember = _next.Members.Count;
                bool canRejoin = false;
                var members = _entityManager.GetBuffer<GroupMemberEntry>(group, true);
                var leader = LeaderOf(members, isOut);
                for (int i = 0; i < members.Length; i++)
                {
                    var member = members[i].Character;
                    _next.AddMember(ReadCharacter(member, _entityManager.GetComponentData<PersistentId>(member).Value, member == leader, config, leveling));
                    canRejoin |= isOut && !isInBossLocation && _health.IsFallen(member) && _entityManager.GetComponentData<Fallen>(member).IsPastRejoinDelay(_clock.Tick, config.RejoinDelayTicks);
                }

                _next.AddGroup(new RosterGroup(
                    group,
                    row.Id,
                    _entityManager.GetComponentData<GroupName>(group).Value,
                    locationId,
                    isOut ? _assets.LocationName(locationId) : "",
                    isInBossLocation,
                    IsInCombat(group, config.TicksPerSecond),
                    _entityManager.GetComponentData<GroupTactics>(group).Mode,
                    canRejoin,
                    firstMember,
                    members.Length));
            }
        }

        private void ReadPool(in SimConfig config, in LevelingRules leveling)
        {
            using var rows = InIdOrder(_characters);
            foreach (var row in rows)
            {
                if (_entityManager.GetComponentData<GroupMember>(row.Entity).Group == Entity.Null)
                {
                    _next.AddToPool(ReadCharacter(row.Entity, row.Id, false, config, leveling));
                }
            }
        }

        /// <summary>
        /// As the simulation picks it in a location: a group's units are all in its location, so that one needs no check
        /// here. In the hub nobody is a unit, and the first one that isn't fallen leads (a loaded group brings its dead back).
        /// </summary>
        private Entity LeaderOf(DynamicBuffer<GroupMemberEntry> members, bool isOut)
        {
            var choice = new LeaderChoice();
            for (int i = 0; i < members.Length && !choice.IsSettled; i++)
            {
                var character = members[i].Character;
                choice.Take(character, isOut ? IsLivingCharacter(character) : !_health.IsFallen(character), isOut && _entityManager.IsComponentEnabled<Rejoining>(character));
            }

            return choice.Leader;
        }

        private RosterCharacter ReadCharacter(Entity entity, ulong id, bool isLeader, in SimConfig config, in LevelingRules leveling)
        {
            var character = _entityManager.GetComponentData<Character>(entity);
            var (health, maxHealth, isFallen) = _health.Read(entity);
            var (mana, maxMana) = _mana.Read(entity);
            int firstEffect = _next.Effects.Count;
            int effectCount = ReadEffects(entity, config.TicksPerSecond);
            return new RosterCharacter(
                entity,
                id,
                _entityManager.GetComponentData<CharacterName>(entity).Value,
                character.ClassId,
                _assets.ClassName(character.ClassId),
                character.Level,
                character.Xp,
                leveling.CalculateXpToNextLevel(character.Level),
                health,
                maxHealth,
                _health.IsFull(entity),
                mana,
                maxMana,
                isFallen,
                isLeader,
                _entityManager.GetComponentData<Control>(entity).Mode == ControlMode.Manual,
                IsAttacked(entity, config.TicksPerSecond),
                firstEffect,
                effectCount);
        }

        /// <summary>Adds the character's effects to the snapshot and counts them; only a unit in a location has any.</summary>
        private int ReadEffects(Entity character, int ticksPerSecond)
        {
            if (!_entityManager.HasBuffer<ActiveEffect>(character))
            {
                return 0;
            }

            var effects = _entityManager.GetBuffer<ActiveEffect>(character, true);
            foreach (var effect in effects)
            {
                bool isEndless = effect.RemainingTicks == ActiveEffect.Endless;
                int secondsLeft = isEndless ? 0 : (effect.RemainingTicks + ticksPerSecond - 1) / ticksPerSecond;
                _next.AddEffect(new RosterEffect(effect.EffectId, _assets.IsDebuff(effect.EffectId), secondsLeft, effect.PowerPercent, default(ShownPoints).Amount(effect.HitDamage), isEndless));
            }

            return effects.Length;
        }

        private bool IsInCombat(Entity group, int ticksPerSecond)
        {
            return _targetedAt.TryGetValue(group, out uint tick) && IsWithin(tick, _look.InCombatSeconds, ticksPerSecond);
        }

        private bool IsAttacked(Entity character, int ticksPerSecond)
        {
            if (!IsLivingCharacter(character))
            {
                return false;
            }

            uint tick = _entityManager.GetComponentData<LastBlow>(character).Tick;
            return tick != 0 && IsWithin(tick, _look.AttackedSeconds, ticksPerSecond);
        }

        /// <summary>Whether no more than this simulation time has passed since the tick.</summary>
        private bool IsWithin(uint tick, float seconds, int ticksPerSecond)
        {
            return _clock.Tick - tick <= (int)math.round(seconds * ticksPerSecond);
        }

        /// <summary>The query's entities by PersistentId; the caller disposes the array.</summary>
        private NativeArray<Row> InIdOrder(EntityQuery query)
        {
            using var entities = query.ToEntityArray(Allocator.Temp);
            using var ids = query.ToComponentDataArray<PersistentId>(Allocator.Temp);
            var rows = new NativeArray<Row>(entities.Length, Allocator.Temp);
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = new Row(entities[i], ids[i].Value);
            }

            rows.Sort();
            return rows;
        }

        private readonly struct Row : IComparable<Row>
        {
            public readonly Entity Entity;
            public readonly ulong Id;

            public Row(Entity entity, ulong id)
            {
                Entity = entity;
                Id = id;
            }

            public int CompareTo(Row other)
            {
                return Id.CompareTo(other.Id);
            }
        }
    }
}
