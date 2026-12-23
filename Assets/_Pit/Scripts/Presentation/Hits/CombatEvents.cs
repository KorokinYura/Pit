using System.Collections.Generic;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Presentation.Hits
{
    /// <summary>
    /// The newest tick's hits, landed areas, heals, mana restores and rises (dead members that start to get up) in the watched
    /// location, read once for everything that shows them.
    /// They are there on the frame that first sees the tick and gone on the next; in the hub view there are none. An event
    /// lives one tick, so of a frame that ran several ticks only the last one's are seen. The lists are reused: walk them by
    /// index (a foreach over the interface allocates) and keep none of them past the frame. Reads the world only through
    /// read-only queries.
    /// </summary>
    public sealed class CombatEvents
    {
        private readonly WatchedLocation _watched;
        private readonly TickClock _clock;
        private readonly EntityQuery _hitQuery;
        private readonly EntityQuery _areaQuery;
        private readonly EntityQuery _healQuery;
        private readonly EntityQuery _manaQuery;
        private readonly EntityQuery _riseQuery;
        private readonly List<HitEvent> _hits = new List<HitEvent>();
        private readonly List<AreaHitEvent> _areas = new List<AreaHitEvent>();
        private readonly List<HealEvent> _heals = new List<HealEvent>();
        private readonly List<ManaEvent> _restores = new List<ManaEvent>();
        private readonly List<RiseEvent> _rises = new List<RiseEvent>();

        public CombatEvents(World world, WatchedLocation watched, TickClock clock)
        {
            _watched = watched;
            _clock = clock;
            // Owned by the world and disposed with it.
            _hitQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<HitEvent>());
            _areaQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<AreaHitEvent>());
            _healQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<HealEvent>());
            _manaQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ManaEvent>());
            _riseQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<RiseEvent>());
        }

        /// <summary>The hits, damage over time included (<see cref="HitEvent.IsOverTime"/>).</summary>
        public IReadOnlyList<HitEvent> Hits => _hits;

        /// <summary>The areas that landed, those that hurt nobody included; what one dealt is among <see cref="Hits"/>.</summary>
        public IReadOnlyList<AreaHitEvent> Areas => _areas;

        /// <summary>The heals, regeneration included (<see cref="HealEvent.IsRegeneration"/>).</summary>
        public IReadOnlyList<HealEvent> Heals => _heals;

        /// <summary>The mana that came back, regeneration included (<see cref="ManaEvent.IsRegeneration"/>).</summary>
        public IReadOnlyList<ManaEvent> Restores => _restores;

        /// <summary>The dead members that start to get up.</summary>
        public IReadOnlyList<RiseEvent> Rises => _rises;

        /// <summary>Every frame, after the watched location and the tick clock and before what shows the events.</summary>
        public void Sync()
        {
            _hits.Clear();
            _areas.Clear();
            _heals.Clear();
            _restores.Clear();
            _rises.Clear();
            if (!_watched.IsLocation || !_clock.IsNewTick)
            {
                return;
            }

            // Most ticks have no event: then nothing is copied.
            if (!_hitQuery.IsEmptyIgnoreFilter)
            {
                ReadHits();
            }

            if (!_areaQuery.IsEmptyIgnoreFilter)
            {
                ReadAreas();
            }

            if (!_healQuery.IsEmptyIgnoreFilter)
            {
                ReadHeals();
            }

            if (!_manaQuery.IsEmptyIgnoreFilter)
            {
                ReadRestores();
            }

            if (!_riseQuery.IsEmptyIgnoreFilter)
            {
                ReadRises();
            }
        }

        private void ReadHits()
        {
            using var hits = _hitQuery.ToComponentDataArray<HitEvent>(Allocator.Temp);
            foreach (var hit in hits)
            {
                if (hit.LocationIndex == _watched.Index)
                {
                    _hits.Add(hit);
                }
            }
        }

        private void ReadAreas()
        {
            using var areas = _areaQuery.ToComponentDataArray<AreaHitEvent>(Allocator.Temp);
            foreach (var area in areas)
            {
                if (area.LocationIndex == _watched.Index)
                {
                    _areas.Add(area);
                }
            }
        }

        private void ReadHeals()
        {
            using var heals = _healQuery.ToComponentDataArray<HealEvent>(Allocator.Temp);
            foreach (var heal in heals)
            {
                if (heal.LocationIndex == _watched.Index)
                {
                    _heals.Add(heal);
                }
            }
        }

        private void ReadRestores()
        {
            using var restores = _manaQuery.ToComponentDataArray<ManaEvent>(Allocator.Temp);
            foreach (var restore in restores)
            {
                if (restore.LocationIndex == _watched.Index)
                {
                    _restores.Add(restore);
                }
            }
        }

        private void ReadRises()
        {
            using var rises = _riseQuery.ToComponentDataArray<RiseEvent>(Allocator.Temp);
            foreach (var rise in rises)
            {
                if (rise.LocationIndex == _watched.Index)
                {
                    _rises.Add(rise);
                }
            }
        }
    }
}
