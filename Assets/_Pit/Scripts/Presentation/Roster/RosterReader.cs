using System;
using System.Collections.Generic;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Roster
{
    /// <summary>
    /// Reads the groups and the pool once per frame for every window that lists them: read-only, with no allocation once
    /// warm. While the baked config is missing it keeps the last snapshot. A group in a location is in combat while a
    /// living enemy targets a living member, and for <see cref="PresentationConfig.InCombatSeconds"/> of simulation time
    /// after the last tick one did; the enemies are read only on a new tick.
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
        // The newest tick's targets, so a character many enemies target is looked at once.
        private readonly HashSet<Entity> _targets = new HashSet<Entity>();
        // The tick each group in a location was last targeted at.
        private readonly Dictionary<Entity, uint> _targetedAt = new Dictionary<Entity, uint>();
        // Filled every frame; changes places with the shown one when it differs.
        private RosterSnapshot _next = new RosterSnapshot();

        public RosterReader(World world, ContentAssetIndex assets, TickClock clock, PresentationConfig look)
        {
            _entityManager = world.EntityManager;
            _assets = assets;
            _clock = clock;
            _look = look;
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
        }

        public ObservableData<RosterSnapshot> Snapshot { get; } = new ObservableData<RosterSnapshot>(new RosterSnapshot());

        /// <summary>Call after <see cref="TickClock.Observe"/> of the same frame.</summary>
        public void Read()
        {
            if (!_config.TryGetSingleton<SimConfig>(out var config) || !_limit.TryGetSingleton<ActiveCharacterLimit>(out var limit))
            {
                return;
            }

            if (_clock.IsNewTick)
            {
                FindTargeted();
            }

            _next.Clear();
            _next.ActiveLimit = limit.Value;
            ReadGroups(config);
            ReadPool();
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
                if (target.Value != Entity.Null && _targets.Add(target.Value) && IsLivingMember(target.Value))
                {
                    _targetedAt[_entityManager.GetComponentData<GroupMember>(target.Value).Group] = _clock.Tick;
                }
            }
        }

        private bool IsLivingMember(Entity character)
        {
            return _entityManager.HasComponent<GroupMember>(character)
                && _entityManager.HasComponent<Dead>(character)
                && !_entityManager.IsComponentEnabled<Dead>(character);
        }

        private void ReadGroups(in SimConfig config)
        {
            using var rows = InIdOrder(_groups);
            foreach (var row in rows)
            {
                var group = row.Entity;
                var location = _entityManager.GetComponentData<Group>(group).Location;
                bool isOut = _entityManager.HasComponent<Location>(location);
                var locationId = isOut ? _entityManager.GetComponentData<Location>(location).DefinitionId : default;
                int firstMember = _next.Members.Count;
                bool canRejoin = false;
                var members = _entityManager.GetBuffer<GroupMemberEntry>(group, true);
                for (int i = 0; i < members.Length; i++)
                {
                    var member = members[i].Character;
                    _next.Members.Add(ReadCharacter(member, _entityManager.GetComponentData<PersistentId>(member).Value));
                    canRejoin |= isOut && IsFallen(member) && _entityManager.GetComponentData<Fallen>(member).IsPastRejoinDelay(_clock.Tick, config.RejoinDelayTicks);
                }

                _next.Groups.Add(new RosterGroup(
                    group,
                    row.Id,
                    _entityManager.GetComponentData<GroupName>(group).Value,
                    locationId,
                    isOut ? _assets.LocationName(locationId) : "",
                    IsInCombat(group, isOut, config.TicksPerSecond),
                    _entityManager.GetComponentData<GroupTactics>(group).Mode,
                    canRejoin,
                    firstMember,
                    members.Length));
            }
        }

        private void ReadPool()
        {
            using var rows = InIdOrder(_characters);
            foreach (var row in rows)
            {
                if (_entityManager.GetComponentData<GroupMember>(row.Entity).Group == Entity.Null)
                {
                    _next.Pool.Add(ReadCharacter(row.Entity, row.Id));
                }
            }
        }

        private RosterCharacter ReadCharacter(Entity entity, ulong id)
        {
            var character = _entityManager.GetComponentData<Character>(entity);
            int maxHealth = _entityManager.GetComponentData<FinalStats>(entity).Value.MaxHp;
            bool isDead = IsFallen(entity);
            int health = isDead ? 0 : maxHealth;
            if (_entityManager.HasComponent<Health>(entity))
            {
                health = _entityManager.GetComponentData<Health>(entity).Current;
            }

            return new RosterCharacter(
                entity,
                id,
                _entityManager.GetComponentData<CharacterName>(entity).Value,
                _assets.ClassName(character.ClassId),
                character.Level,
                health,
                maxHealth,
                isDead,
                _entityManager.GetComponentData<Control>(entity).Mode);
        }

        private bool IsFallen(Entity character)
        {
            return _entityManager.IsComponentEnabled<Fallen>(character);
        }

        private bool IsInCombat(Entity group, bool isOut, int ticksPerSecond)
        {
            if (!isOut)
            {
                // Nobody fights in the hub, and nothing is kept of a group that may be disbanded there.
                _targetedAt.Remove(group);
                return false;
            }

            int holdTicks = (int)math.round(_look.InCombatSeconds * ticksPerSecond);
            return _targetedAt.TryGetValue(group, out uint tick) && _clock.Tick - tick <= holdTicks;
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
