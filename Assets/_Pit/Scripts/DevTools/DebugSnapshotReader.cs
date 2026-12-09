using System;
using System.Collections.Generic;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Unity.Collections;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>
    /// Reads what the debug panel shows from the world, on the main thread between ticks, with read-only queries only;
    /// reading never changes the simulation.
    /// </summary>
    public sealed class DebugSnapshotReader
    {
        private const string PoolPlace = "pool";
        private const string HubPlace = "hub";
        private const string LockedSuffix = " (locked)";
        private const string DeadSuffix = " (dead)";
        private const string Unknown = "?";

        private readonly EntityManager _entityManager;
        private readonly ContentKeys _keys;
        private readonly DevToolsConfig _config;
        private readonly EntityQuery _clock;
        private readonly EntityQuery _wallet;
        private readonly EntityQuery _limit;
        private readonly EntityQuery _leveling;
        private readonly EntityQuery _decisions;
        private readonly EntityQuery _observed;
        private readonly EntityQuery _content;
        private readonly EntityQuery _characters;
        private readonly EntityQuery _groups;
        private readonly EntityQuery _rejectionEvents;
        private readonly List<string> _rejections = new List<string>();
        private uint _collectedTick;
        private bool _hasCollected;

        public DebugSnapshotReader(World world, ContentKeys keys, DevToolsConfig config)
        {
            _entityManager = world.EntityManager;
            _keys = keys;
            _config = config;
            // Owned by the world and disposed with it.
            _clock = Query(ComponentType.ReadOnly<SimClock>());
            _wallet = Query(ComponentType.ReadOnly<PlayerWallet>());
            _limit = Query(ComponentType.ReadOnly<ActiveCharacterLimit>());
            _leveling = Query(ComponentType.ReadOnly<LevelingRules>());
            _decisions = Query(ComponentType.ReadOnly<DecisionRules>());
            _observed = Query(ComponentType.ReadOnly<ObservedGroup>());
            _content = Query(ComponentType.ReadOnly<ContentDatabase>());
            _characters = Query(
                ComponentType.ReadOnly<Character>(),
                ComponentType.ReadOnly<CharacterName>(),
                ComponentType.ReadOnly<GroupMember>(),
                ComponentType.ReadOnly<Control>(),
                ComponentType.ReadOnly<SearchRadius>(),
                ComponentType.ReadOnly<Appearance>(),
                ComponentType.ReadOnly<PersistentId>(),
                ComponentType.ReadOnly<InventorySlot>());
            _groups = Query(
                ComponentType.ReadOnly<Group>(),
                ComponentType.ReadOnly<GroupMemberEntry>(),
                ComponentType.ReadOnly<PersistentId>());
            _rejectionEvents = Query(ComponentType.ReadOnly<CommandRejectedEvent>());
        }

        /// <summary>
        /// Call every frame. Once per new tick it keeps that tick's rejections; they live one tick, so a frame that ran
        /// several ticks sees only the last one's.
        /// </summary>
        public void CollectRejections()
        {
            if (!_clock.TryGetSingleton<SimClock>(out var clock) || (_hasCollected && clock.Tick == _collectedTick))
            {
                return;
            }

            _hasCollected = true;
            _collectedTick = clock.Tick;
            using var events = _rejectionEvents.ToComponentDataArray<CommandRejectedEvent>(Allocator.Temp);
            foreach (var rejection in events)
            {
                _rejections.Add(rejection.Reason.ToString());
            }

            int excess = _rejections.Count - Math.Max(0, _config.RejectionCount);
            if (excess > 0)
            {
                _rejections.RemoveRange(0, excess);
            }
        }

        /// <summary>The world's current simulation tick; false before the clock exists.</summary>
        public bool TryReadTick(out uint tick)
        {
            bool hasClock = _clock.TryGetSingleton<SimClock>(out var clock);
            tick = clock.Tick;
            return hasClock;
        }

        public DebugSnapshot Read()
        {
            _clock.TryGetSingleton<SimClock>(out var clock);
            _wallet.TryGetSingleton<PlayerWallet>(out var wallet);
            _limit.TryGetSingleton<ActiveCharacterLimit>(out var limit);
            _observed.TryGetSingleton<ObservedGroup>(out var observed);
            bool hasDecisions = _decisions.TryGetSingleton<DecisionRules>(out var decisions);
            var rejections = new List<string>(_rejections);
            rejections.Reverse();
            return new DebugSnapshot(clock.Tick, wallet.Gold, limit.Value, hasDecisions, decisions.MinSearchRadius, decisions.MaxSearchRadius, ReadCharacters(), ReadGroups(observed.Group), ReadLocationKeys(), ReadClassKeys(), ReadAppearanceKeys(), rejections);
        }

        private List<CharacterRow> ReadCharacters()
        {
            bool hasLeveling = _leveling.TryGetSingleton<LevelingRules>(out var leveling);
            using var entities = _characters.ToEntityArray(Allocator.Temp);
            var rows = new List<CharacterRow>(entities.Length);
            foreach (int i in SortedByPersistentId(_characters, entities.Length))
            {
                var entity = entities[i];
                var character = _entityManager.GetComponentData<Character>(entity);
                var group = _entityManager.GetComponentData<GroupMember>(entity).Group;
                bool isDead = IsDead(entity);
                int health = 0;
                int maxHealth = 0;
                // Only a unit in a location has health.
                if (_entityManager.HasComponent<Health>(entity))
                {
                    health = _entityManager.GetComponentData<Health>(entity).Current;
                    maxHealth = _entityManager.GetComponentData<FinalStats>(entity).Value.MaxHp;
                }

                var look = _entityManager.GetComponentData<Appearance>(entity);

                rows.Add(new CharacterRow(
                    entity,
                    _entityManager.GetComponentData<CharacterName>(entity).Value.ToString(),
                    _keys.Of(character.ClassId),
                    character.Level,
                    character.Xp,
                    hasLeveling ? leveling.CalculateXpToNextLevel(character.Level) : 0,
                    health,
                    maxHealth,
                    group,
                    group == Entity.Null ? PoolPlace : PlaceOf(group),
                    isDead,
                    _entityManager.GetComponentData<Control>(entity).Mode,
                    _entityManager.GetComponentData<SearchRadius>(entity).Value,
                    look,
                    _keys.Of(look.Hair),
                    look.Beard.IsNone ? CharacterView.NoBeard : _keys.Of(look.Beard),
                    _keys.Of(look.Skin),
                    ReadInventory(entity)));
            }

            return rows;
        }

        private List<string> ReadInventory(Entity character)
        {
            var slots = _entityManager.GetBuffer<InventorySlot>(character, true);
            var stacks = new List<string>();
            foreach (var slot in slots)
            {
                if (slot.IsEmpty)
                {
                    continue;
                }

                string stack = $"{_keys.Of(slot.ItemId)} ×{slot.Count}";
                stacks.Add(slot.IsLocked ? stack + LockedSuffix : stack);
            }

            return stacks;
        }

        private List<GroupRow> ReadGroups(Entity watched)
        {
            using var entities = _groups.ToEntityArray(Allocator.Temp);
            var rows = new List<GroupRow>(entities.Length);
            foreach (int i in SortedByPersistentId(_groups, entities.Length))
            {
                var entity = entities[i];
                var members = _entityManager.GetBuffer<GroupMemberEntry>(entity, true);
                var names = new List<string>(members.Length);
                bool hasDead = false;
                foreach (var member in members)
                {
                    string name = _entityManager.HasComponent<CharacterName>(member.Character)
                        ? _entityManager.GetComponentData<CharacterName>(member.Character).Value.ToString()
                        : Unknown;
                    bool isDead = IsDead(member.Character);
                    hasDead |= isDead;
                    names.Add(isDead ? name + DeadSuffix : name);
                }

                bool isInLocation = _entityManager.GetComponentData<Group>(entity).Location != Entity.Null;
                var mode = _entityManager.HasComponent<GroupTactics>(entity) ? _entityManager.GetComponentData<GroupTactics>(entity).Mode : GroupTargetMode.Defend;
                rows.Add(new GroupRow(entity, names, PlaceOf(entity), isInLocation, hasDead, entity == watched, mode));
            }

            return rows;
        }

        /// <summary>Fallen: dead in its group's location, its body lying there.</summary>
        private bool IsDead(Entity character)
        {
            return _entityManager.HasComponent<Fallen>(character) && _entityManager.IsComponentEnabled<Fallen>(character);
        }

        /// <summary>"hub" or the key of the group's location.</summary>
        private string PlaceOf(Entity group)
        {
            if (!_entityManager.HasComponent<Group>(group))
            {
                return Unknown;
            }

            var location = _entityManager.GetComponentData<Group>(group).Location;
            if (location == Entity.Null)
            {
                return HubPlace;
            }

            return _entityManager.HasComponent<Location>(location)
                ? _keys.Of(_entityManager.GetComponentData<Location>(location).DefinitionId)
                : Unknown;
        }

        private List<string> ReadLocationKeys()
        {
            var keys = new List<string>();
            if (!_content.TryGetSingleton<ContentDatabase>(out var database))
            {
                return keys;
            }

            ref var blob = ref database.Blob.Value;
            for (int i = 0; i < blob.LocationOrder.Length; i++)
            {
                ref var location = ref blob.Locations[blob.LocationOrder[i]];
                if (!location.IsHub)
                {
                    keys.Add(location.Key.ToString());
                }
            }

            return keys;
        }

        private List<string> ReadClassKeys()
        {
            var keys = new List<string>();
            if (!_content.TryGetSingleton<ContentDatabase>(out var database))
            {
                return keys;
            }

            ref var blob = ref database.Blob.Value;
            AddClassKeys(ref blob, keys, starters: true);
            AddClassKeys(ref blob, keys, starters: false);
            return keys;
        }

        private AppearanceKeys ReadAppearanceKeys()
        {
            var hairstyles = new List<string>();
            var beards = new List<string> { CharacterView.NoBeard };
            var skinTones = new List<string>();
            if (_content.TryGetSingleton<ContentDatabase>(out var database))
            {
                ref var options = ref database.Blob.Value.Appearance;
                AddOptionKeys(ref options.Hairstyles, hairstyles);
                AddOptionKeys(ref options.Beards, beards);
                AddOptionKeys(ref options.SkinTones, skinTones);
            }

            return new AppearanceKeys(hairstyles, beards, skinTones);
        }

        private void AddOptionKeys(ref BlobArray<AppearanceOptionBlob> options, List<string> keys)
        {
            for (int i = 0; i < options.Length; i++)
            {
                keys.Add(options[i].Key.ToString());
            }
        }

        private void AddClassKeys(ref ContentBlob blob, List<string> keys, bool starters)
        {
            for (int i = 0; i < blob.Classes.Length; i++)
            {
                if (blob.Classes[i].IsStarter == starters)
                {
                    keys.Add(blob.Classes[i].Key.ToString());
                }
            }
        }

        /// <summary>Indices into the query's entity array in PersistentId order.</summary>
        private int[] SortedByPersistentId(EntityQuery query, int count)
        {
            using var ids = query.ToComponentDataArray<PersistentId>(Allocator.Temp);
            var order = new int[count];
            var keys = new ulong[count];
            for (int i = 0; i < count; i++)
            {
                order[i] = i;
                keys[i] = ids[i].Value;
            }

            Array.Sort(keys, order);
            return order;
        }

        private EntityQuery Query(params ComponentType[] components)
        {
            return _entityManager.CreateEntityQuery(components);
        }
    }
}
