using System;
using System.Collections.Generic;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace Pit.Presentation.Village
{
    /// <summary>
    /// Draws the hub's walkers in the hub view only: one for each living character in the hub (the pool and the groups
    /// waiting there, from the roster's read; a fallen member of a loaded group is not drawn) and one for each of the hub's
    /// villagers (<see cref="ContentAssetIndex.HubVillagers"/>). A walker stands at a walk spot for a random
    /// <see cref="VillageConfig.IdleSecondsMin"/> to <see cref="VillageConfig.IdleSecondsMax"/>, then walks to a random
    /// linked spot (<see cref="WalkSpots"/>) at <see cref="VillageConfig.WalkSpeed"/>, playing the walk clip and facing its
    /// way (the units' <see cref="UnitAnimator"/>; a villager passes its own index where a unit passes its entity index),
    /// on the presentation's own random from <see cref="VillageConfig.Seed"/>, never the simulation's. Walkers don't
    /// collide and are never saved. When the game starts (the first hub view once the save is loaded: the save session
    /// holds the commands, <see cref="CommandHold"/>, until it is) they stand at random spots (different ones while there
    /// are free ones); a character that comes to the hub later (recalled, hired, a fallen member raised) appears at the
    /// spot nearest the entry and walks off; one that leaves it disappears; members of a group disbanded in the hub keep
    /// their places.
    /// Outside the hub view it reads nothing and its walkers keep their places and views, hidden (they don't move), so
    /// coming back restyles nothing. A character's walker is styled as its unit in a location is
    /// (<see cref="UnitStyler.StyleCharacter"/>) and restyled only when its chunk's equipment or appearance changed and
    /// its own items or look differ from those it was styled with, or when the helmet setting changed
    /// (<see cref="UnitStyler.ShowsHelmets"/>); a villager's once (<see cref="UnitStyler.StyleVillager"/>).
    /// An idle walker writes no position and no look (its idle clip still plays). Views come from a pool of its own (with
    /// their health bars hidden) and go through the <see cref="ViewDestroyer"/>; nothing is created per frame once every
    /// walker has a view. Reads the world only (the roster's snapshot, one read-only query of the characters' looks and the
    /// baked hub's walkable cells once per drawn map). Call after <see cref="MapView.Sync"/> and <see cref="RosterReader.Read"/>.
    /// </summary>
    public sealed class HubWalkers : IDisposable
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly MapView _map;
        private readonly RosterReader _roster;
        private readonly IsoProjection _projection;
        private readonly UnitViewFactory _factory;
        private readonly UnitStyler _styler;
        private readonly UnitAnimator _animator;
        private readonly ContentAssetIndex _assets;
        private readonly VillageConfig _config;
        private readonly ViewPool<UnitView> _pool;
        private readonly WalkSpots _spots = new WalkSpots();
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.HubWalkers.Sync");
        private readonly ProfilerMarker _spotsMarker = new ProfilerMarker("Pit.WalkSpots.Build");
        private readonly EntityQuery _characters;
        private readonly EntityQuery _content;
        private readonly EntityQuery _hold;
        private readonly List<Walker> _walkers = new List<Walker>();
        private readonly Dictionary<Entity, Walker> _byCharacter = new Dictionary<Entity, Walker>();
        // The characters the roster's last read put in the hub that have no walker yet, in its order.
        private readonly List<Entity> _arrivals = new List<Entity>();
        // The roster's living characters in the hub, as its last read lists them.
        private readonly List<RosterCharacter> _living = new List<RosterCharacter>();
        private Random _random;
        // The baked hub's walkable cells, row by row; read once per drawn map.
        private bool[] _walkable = Array.Empty<bool>();
        // Which spots a walker took at the start, so they start apart.
        private bool[] _taken = Array.Empty<bool>();
        private LocationMap? _spotsMap;
        private bool _isStarted;
        private bool _isShown;
        private float _lastNow;
        private uint _rosterVersion;
        // The world's system version at the last look check: a chunk whose equipment or appearance changed after it has a newer one.
        private uint _lastLookVersion;
        // The helmet setting the characters' walkers were styled under.
        private bool _showsHelmets;

        public HubWalkers(World world, WatchedLocation watched, MapView map, RosterReader roster, IsoProjection projection, UnitViewFactory factory, UnitStyler styler, UnitAnimator animator, ContentAssetIndex assets, PresentationConfig config, ViewDestroyer destroyer)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _map = map;
            _roster = roster;
            _projection = projection;
            _factory = factory;
            _styler = styler;
            _animator = animator;
            _assets = assets;
            _config = config.Village;
            _pool = new ViewPool<UnitView>(() => CreateView(factory), destroyer);
            // Owned by the world and disposed with it.
            _characters = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<Character>(),
                ComponentType.ReadOnly<GroupMember>(),
                ComponentType.ReadOnly<EquipmentSlot>());
            _content = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _hold = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandHold>());
            _random = new Random(CheckConfig());
        }

        /// <summary>The drawn walkers: the hub's characters in the roster's order, then the villagers.</summary>
        public IReadOnlyList<Walker> Walkers => _walkers;

        /// <summary>Whether the walkers are drawn (the hub view, after its first sync).</summary>
        public bool IsShown => _isShown;

        /// <summary>The drawn hub map's walk spots.</summary>
        public WalkSpots Spots => _spots;

        /// <summary>How many times a character's walker was restyled after its first styling, for tests.</summary>
        public int Restyles { get; private set; }

        /// <summary>How many walker positions were written, for tests.</summary>
        public int PositionWrites { get; private set; }

        /// <summary>Call after <see cref="MapView.Sync"/> and <see cref="RosterReader.Read"/> of the same frame, with its scaled seconds.</summary>
        public void Sync(float now)
        {
            if (!_watched.IsHub)
            {
                Hide();
                return;
            }

            // The old picture is still up: without the map there are no spots, and the walkers would forget theirs.
            if (_map.IsAwaited)
            {
                return;
            }

            // The simulation's first tick watches the hub view before the save is loaded: the walkers start only once the
            // load is done (the save session releases the commands it held), so the loaded characters start at random spots.
            if (!_isStarted && !_hold.IsEmpty)
            {
                return;
            }

            using var marker = _syncMarker.Auto();

            // Time spent away doesn't count: the walkers stood still while hidden.
            float deltaTime = _isShown ? math.max(0f, now - _lastNow) : 0f;
            _lastNow = now;
            Show();
            ReadSpots();
            bool isStart = !_isStarted;
            ReadCharacters();
            Restyle();
            var axes = _projection.Axes();
            for (int i = 0; i < _walkers.Count; i++)
            {
                Step(_walkers[i], deltaTime, now, axes);
            }

            for (int i = 0; i < _arrivals.Count; i++)
            {
                AddCharacter(_arrivals[i], isStart, now, axes);
            }

            _arrivals.Clear();
            if (isStart)
            {
                AddVillagers(now, axes);
                _isStarted = true;
            }

            for (int i = 0; i < _walkers.Count; i++)
            {
                _animator.Animate(_walkers[i].View, now);
            }
        }

        /// <summary>Destroys every walker's view, drawn or pooled; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _walkers.Clear();
            _byCharacter.Clear();
            _pool.Dispose();
        }

        private UnitView CreateView(UnitViewFactory factory)
        {
            var view = factory.Create();
            // Scenery: its health bar stays hidden, as the factory makes it.
            view.Root.name = "Walker";
            return view;
        }

        /// <summary>The seed, with an error for a config the walkers can't use as it is.</summary>
        private uint CheckConfig()
        {
            if (_config.IdleSecondsMax < _config.IdleSecondsMin)
            {
                Debug.LogError($"VillageConfig.IdleSecondsMax ({_config.IdleSecondsMax}) must be at least IdleSecondsMin ({_config.IdleSecondsMin}); walkers stand IdleSecondsMin.");
            }

            if (_config.Seed == 0)
            {
                Debug.LogError("VillageConfig.Seed must not be 0; the walkers use 1.");
                return 1;
            }

            return _config.Seed;
        }

        private void Hide()
        {
            if (!_isShown)
            {
                return;
            }

            foreach (var walker in _walkers)
            {
                walker.View.Root.SetActive(false);
            }

            _isShown = false;
        }

        private void Show()
        {
            if (_isShown)
            {
                return;
            }

            foreach (var walker in _walkers)
            {
                walker.View.Root.SetActive(true);
            }

            _isShown = true;
        }

        /// <summary>Reads the drawn hub map's walk spots once per drawn map, over the baked hub's walkable cells.</summary>
        private void ReadSpots()
        {
            var map = _map.Instance;
            if (ReferenceEquals(map, _spotsMap))
            {
                return;
            }

            _spotsMap = map;
            using var marker = _spotsMarker.Auto();
            _spots.Clear();
            if (map != null && map.Zones != null && _content.TryGetSingleton<ContentDatabase>(out var content))
            {
                ref var hub = ref content.Blob.Value.Locations[_watched.ContentIndex];
                int cells = hub.Size.x * hub.Size.y;
                if (_walkable.Length < cells)
                {
                    _walkable = new bool[cells];
                }

                for (int i = 0; i < cells; i++)
                {
                    _walkable[i] = hub.Walkable[i];
                }

                _spots.Build(map.Zones, _walkable, hub.Size, _config.LinkCells);
            }

            // A map drawn again is the same village; walkers whose spots it lacks go to the nearest one it has.
            foreach (var walker in _walkers)
            {
                if (walker.Spot >= _spots.Count || walker.Target >= _spots.Count)
                {
                    walker.Spot = _spots.Nearest(walker.Position);
                    walker.Target = -1;
                }
            }
        }

        /// <summary>
        /// Marks the walkers of the characters the roster puts in the hub, drops the others' walkers and lists the
        /// newcomers; read only when the roster's snapshot changed (and at the start).
        /// </summary>
        private void ReadCharacters()
        {
            var snapshot = _roster.Snapshot;
            if (_isStarted && snapshot.Version == _rosterVersion)
            {
                return;
            }

            _rosterVersion = snapshot.Version;
            foreach (var walker in _walkers)
            {
                walker.IsPresent = walker.IsVillager;
            }

            snapshot.Value.LivingInHub(_living);
            for (int i = 0; i < _living.Count; i++)
            {
                Mark(_living[i].Character);
            }

            for (int i = _walkers.Count - 1; i >= 0; i--)
            {
                var walker = _walkers[i];
                if (!walker.IsPresent)
                {
                    _byCharacter.Remove(walker.Character);
                    _walkers.RemoveAt(i);
                    // Whoever takes the view next starts ashore, as from any pool of units.
                    _factory.ResetReaction(walker.View);
                    _pool.Release(walker.View);
                }
            }
        }

        private void Mark(Entity character)
        {
            if (_byCharacter.TryGetValue(character, out var walker))
            {
                walker.IsPresent = true;
            }
            else
            {
                _arrivals.Add(character);
            }
        }

        /// <summary>
        /// Restyles the walkers of characters whose items or look differ from those they were styled with, looking only in
        /// the chunks whose equipment or appearance changed since the last check; all of them when the helmet setting changed.
        /// </summary>
        private void Restyle()
        {
            uint lastVersion = _lastLookVersion;
            _lastLookVersion = _entityManager.GlobalSystemVersion;
            bool isHelmetSwitched = _showsHelmets != _styler.ShowsHelmets;
            _showsHelmets = _styler.ShowsHelmets;
            if (_byCharacter.Count == 0)
            {
                return;
            }

            // Read-only access on the main thread after the simulation: finish any job still writing what is read.
            _characters.CompleteDependency();
            _entityManager.CompleteDependencyBeforeRO<Appearance>();
            var entityHandle = _entityManager.GetEntityTypeHandle();
            var characterHandle = _entityManager.GetComponentTypeHandle<Character>(true);
            var equipmentHandle = _entityManager.GetBufferTypeHandle<EquipmentSlot>(true);
            var appearanceHandle = _entityManager.GetComponentTypeHandle<Appearance>(true);
            using var chunks = _characters.ToArchetypeChunkArray(Allocator.Temp);
            foreach (var chunk in chunks)
            {
                bool hasAppearance = chunk.Has(ref appearanceHandle);
                // Whole-chunk granularity: true when any system wrote (or could write) them since the last check.
                if (!isHelmetSwitched && !chunk.DidChange(ref equipmentHandle, lastVersion) && !(hasAppearance && chunk.DidChange(ref appearanceHandle, lastVersion)))
                {
                    continue;
                }

                var entities = chunk.GetNativeArray(entityHandle);
                var characters = chunk.GetNativeArray(ref characterHandle);
                var equipment = chunk.GetBufferAccessorRO(ref equipmentHandle);
                var appearances = hasAppearance ? chunk.GetNativeArray(ref appearanceHandle) : default;
                for (int i = 0; i < chunk.Count; i++)
                {
                    if (!_byCharacter.TryGetValue(entities[i], out var walker))
                    {
                        continue;
                    }

                    var worn = equipment[i];
                    if (!isHelmetSwitched && IsStyledAs(walker, worn, hasAppearance, hasAppearance ? appearances[i] : default))
                    {
                        continue;
                    }

                    StyleCharacter(walker, characters[i].ClassId, hasAppearance ? appearances[i] : null, worn);
                    Restyles++;
                }
            }
        }

        private bool IsStyledAs(Walker walker, DynamicBuffer<EquipmentSlot> worn, bool hasAppearance, Appearance appearance)
        {
            if (walker.HasLook != hasAppearance || (hasAppearance && !walker.Look.Equals(appearance)) || walker.Worn.Length != worn.Length)
            {
                return false;
            }

            for (int i = 0; i < worn.Length; i++)
            {
                if (walker.Worn[i] != worn[i].ItemId)
                {
                    return false;
                }
            }

            return true;
        }

        private void StyleCharacter(Walker walker, ContentId classId, Appearance? appearance, DynamicBuffer<EquipmentSlot> worn)
        {
            _styler.StyleCharacter(walker.View, classId, appearance, worn);
            walker.HasLook = appearance != null;
            walker.Look = appearance ?? default;
            // A character without an equipment buffer (not created) wears nothing.
            int slots = worn.IsCreated ? worn.Length : 0;
            if (walker.Worn.Length != slots)
            {
                walker.Worn = new ContentId[slots];
            }

            for (int i = 0; i < slots; i++)
            {
                walker.Worn[i] = worn[i].ItemId;
            }
        }

        /// <summary>
        /// A character's walker: at the start at a random spot, standing a random time; later at the spot nearest the entry,
        /// about to walk off.
        /// </summary>
        private void AddCharacter(Entity character, bool isStart, float now, ViewAxes axes)
        {
            var walker = new Walker(character, null, character.Index, _pool.Get());
            bool hasAppearance = _entityManager.HasComponent<Appearance>(character);
            var worn = _entityManager.HasBuffer<EquipmentSlot>(character) ? _entityManager.GetBuffer<EquipmentSlot>(character, true) : default;
            StyleCharacter(walker, _entityManager.GetComponentData<Character>(character).ClassId, hasAppearance ? _entityManager.GetComponentData<Appearance>(character) : null, worn);
            Begin(walker, isStart, now, axes);
            _walkers.Add(walker);
            _byCharacter.Add(character, walker);
        }

        /// <summary>The hub's villagers, once, at the start: each at a random spot.</summary>
        private void AddVillagers(float now, ViewAxes axes)
        {
            var villagers = _assets.HubVillagers;
            for (int i = 0; i < villagers.Count; i++)
            {
                var walker = new Walker(Entity.Null, villagers[i], i, _pool.Get());
                _styler.StyleVillager(walker.View, villagers[i]);
                walker.IsPresent = true;
                Begin(walker, isStart: true, now, axes);
                _walkers.Add(walker);
            }
        }

        private void Begin(Walker walker, bool isStart, float now, ViewAxes axes)
        {
            walker.Spot = isStart ? FreeSpot() : _spots.Nearest(_watched.Entry);
            walker.Target = -1;
            walker.Position = walker.Spot >= 0 ? _spots.CenterOf(walker.Spot) : _watched.Entry;
            walker.IdleLeft = isStart ? RollIdle() : 0f;
            _animator.Begin(walker.View, walker.Index, Facing.Right, now);
            Place(walker, isNew: true, axes);
        }

        /// <summary>A random spot no walker took at the start; any random spot once all are taken; -1 without spots.</summary>
        private int FreeSpot()
        {
            int count = _spots.Count;
            if (count == 0)
            {
                return -1;
            }

            if (_taken.Length < count)
            {
                _taken = new bool[count];
            }

            int spot = _random.NextInt(count);
            for (int probe = 0; probe < count; probe++)
            {
                int candidate = (spot + probe) % count;
                if (!_taken[candidate])
                {
                    _taken[candidate] = true;
                    return candidate;
                }
            }

            return spot;
        }

        /// <summary>
        /// Stands until its idle time runs out, then turns to a random linked spot and plays the walk clip (it moves from the
        /// next frame); walks there at the walk speed and stands again on arrival. Without spots it stands at the entry.
        /// </summary>
        private void Step(Walker walker, float deltaTime, float now, ViewAxes axes)
        {
            if (walker.Spot < 0)
            {
                return;
            }

            var view = walker.View;
            if (walker.Target < 0)
            {
                walker.IdleLeft -= deltaTime;
                if (walker.IdleLeft > 0f)
                {
                    return;
                }

                int links = _spots.LinkCount(walker.Spot);
                if (links == 0)
                {
                    walker.IdleLeft = RollIdle();
                    return;
                }

                walker.Target = _spots.LinkOf(walker.Spot, _random.NextInt(links));
                _animator.Move(view, axes.ToView(_spots.CenterOf(walker.Target) - walker.Position), axes.ScreenTile, now);
                return;
            }

            var target = _spots.CenterOf(walker.Target);
            float distance = math.distance(walker.Position, target);
            float step = _config.WalkSpeed * deltaTime;
            if (step >= distance)
            {
                walker.Position = target;
                walker.Spot = walker.Target;
                walker.Target = -1;
                walker.IdleLeft = RollIdle();
                _animator.Move(view, Vector2.zero, axes.ScreenTile, now);
            }
            else
            {
                walker.Position += (target - walker.Position) * (step / distance);
            }

            Place(walker, isNew: false, axes);
        }

        /// <summary>Writes the walker's drawn position when it changed (or for a new view).</summary>
        private void Place(Walker walker, bool isNew, ViewAxes axes)
        {
            var view = walker.View;
            var viewPosition = axes.PlaceOf(walker.Position);
            if (!isNew && viewPosition.Equals(view.Position))
            {
                return;
            }

            view.Root.transform.localPosition = viewPosition;
            view.Position = viewPosition;
            PositionWrites++;
        }

        private float RollIdle()
        {
            float min = _config.IdleSecondsMin;
            return _random.NextFloat(min, math.max(min, _config.IdleSecondsMax));
        }
    }
}
