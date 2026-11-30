using System;
using System.Collections.Generic;
using Pit.Core.Characters;
using Pit.Core.AI;
using Pit.Core.Combat;
using Pit.Core.Content;
using Pit.Core.Effects;
using Pit.Core.Grid;
using Pit.Core.Sim;
using Pit.Core.Stats;
using Pit.Core.Units;

namespace Pit.Core.World
{
    public sealed class Location
    {
        private readonly LocationDef _def;
        private readonly ContentDb _db;
        private readonly SimRandom _rng;
        private readonly Func<int> _nextUnitId;
        private readonly List<Unit> _units = new List<Unit>();
        private readonly List<GroundItem> _groundItems = new List<GroundItem>();
        private readonly List<SpawnPoint> _spawns = new List<SpawnPoint>();
        private readonly Pathfinder _paths;
        /// <summary>Living units per tile, trusted only while <see cref="_occupancyLive"/> (the built-in AI phase of a
        /// tick). Units that die mid-phase stay counted, so a non-zero count is confirmed by a scan.</summary>
        private readonly int[] _occupancy;
        private bool _occupancyLive;
        private int _nextGroundItemId = 1;

        public Location(LocationDef def, ContentDb db, SimRandom rng, Func<int> nextUnitId)
        {
            _def = def;
            _db = db;
            _rng = rng;
            _nextUnitId = nextUnitId;
            Map = new GridMap(def.Width, def.Height);
            foreach (var b in def.Blocked) Map.SetBlocked(b, true);
            foreach (var s in def.Spawns) _spawns.Add(new SpawnPoint(s));
            _paths = new Pathfinder(Map);
            _occupancy = new int[def.Width * def.Height];
        }

        public string Id => _def.Id;
        public ContentDb Db => _db;
        internal SimRandom Rng => _rng;
        public GridMap Map { get; }
        public IReadOnlyList<Unit> Units => _units;
        public IReadOnlyList<GroundItem> GroundItems => _groundItems;
        public IReadOnlyList<SpawnPoint> Spawns => _spawns;

        /// <summary>Optional override of the default AI dispatch, called per living unit in ascending Id order with the current tick.</summary>
        internal Action<Unit, int>? Think { get; set; }

        public Unit AddCharacter(Character c, int groupId, int tick)
        {
            var pos = FindFreeTileNear(_def.Entry);
            var u = new Unit
            {
                Id = _nextUnitId(),
                Team = Team.Players,
                Character = c,
                GroupId = groupId,
                Pos = pos,
                Home = _def.Entry,
            };
            RecomputeStats(u);
            u.Hp = u.Stats.Get(StatType.MaxHp);
            InsertUnit(u);
            return u;
        }

        public void RemoveUnit(int unitId)
        {
            int idx = _units.FindIndex(u => u.Id == unitId);
            if (idx >= 0) _units.RemoveAt(idx);
            foreach (var s in _spawns)
                if (s.AliveUnitId == unitId) s.AliveUnitId = null;
        }

        public void RecomputeStats(Unit u)
        {
            var mods = new List<StatModifier>(EffectSystem.Modifiers(u, _db));
            if (u.Character != null)
                u.Stats = Leveling.ComputeStats(_db.Class(u.Character.ClassId), u.Character.Level, mods);
            else if (u.Enemy != null)
                u.Stats = StatBlock.Compute(u.Enemy.Stats, mods);
            int max = u.Stats.Get(StatType.MaxHp);
            if (u.Hp > max) u.Hp = max;
        }

        public GroundItem PlaceGroundItem(string itemId, int count, GridPos pos, int tick)
        {
            var g = new GroundItem
            {
                Id = _nextGroundItemId++,
                ItemId = itemId,
                Count = count,
                Pos = pos,
                DespawnAtTick = tick + SimConstants.GroundItemDespawnTicks,
            };
            _groundItems.Add(g);
            return g;
        }

        public void DropLoot(EnemyDef e, GridPos pos, int tick)
        {
            if (e.LootTableId == null) return;
            foreach (var entry in _db.Loot(e.LootTableId).Entries)
            {
                if (!_rng.RollPermille(entry.ChancePermille)) continue;
                int count = _rng.NextInt(entry.Min, entry.Max + 1);
                PlaceGroundItem(entry.ItemId, count, pos, tick);
            }
        }

        /// <summary>
        /// In range of the goal, or (for range 0) next to a goal tile that another living unit stands on:
        /// units never share a tile, so that is as close as the unit can get.
        /// </summary>
        public bool HasArrived(Unit u, GridPos goal, int range)
        {
            int d = u.Pos.DistanceTo(goal);
            if (d <= range) return true;
            return range == 0 && d == 1 && IsOccupiedByOther(goal, u);
        }

        /// <summary>One step toward the goal. True when moving, waiting for the move timer or arrived; false when unreachable.</summary>
        public bool TryStep(Unit u, GridPos goal, int range, int tick)
        {
            if (HasArrived(u, goal, range)) return true;
            if (tick < u.NextMoveTick) return true;
            var path = _paths.FindPath(u.Pos, goal, range, p => IsOccupiedByOther(p, u));
            if (path == null || path.Count == 0) return false;
            if (IsOccupiedByOther(path[0], u)) return true; // never stack; only an occupied goal can get here
            if (_occupancyLive)
            {
                AdjustOccupancy(u.Pos, -1);
                AdjustOccupancy(path[0], +1);
            }
            u.Pos = path[0];
            u.NextMoveTick = tick + CombatRules.MoveIntervalTicks(u.Stats.Get(StatType.MoveSpeed));
            return true;
        }

        public void Tick(int tick, Func<Unit, bool> isManual, List<SimEvent> events)
        {
            // (1) spawns
            foreach (var sp in _spawns)
            {
                if (tick < sp.RespawnAtTick) continue;
                if (sp.AliveUnitId is int alive && _units.Exists(u => u.Id == alive)) continue;
                SpawnEnemy(sp);
            }

            // (2) effects and stats
            foreach (var u in _units.ToArray())
            {
                EffectSystem.Tick(u, _db, tick);
                RecomputeStats(u);
            }

            // (3) AI / commands. The built-in AI moves units only through TryStep, which keeps the occupancy grid
            // current; an override might not, so it gets the plain scan.
            if (Think == null) RebuildOccupancy();
            try
            {
                foreach (var u in _units.ToArray())
                {
                    if (u.IsDead) continue;
                    if (Think != null) Think(u, tick);
                    else if (u.Enemy != null) EnemyAI.Think(u, this, tick);
                    else if (u.Character != null)
                    {
                        if (isManual(u)) CharacterAI.ThinkManual(u, this, tick);
                        else CharacterAI.ThinkAuto(u, this, tick);
                    }
                }
            }
            finally
            {
                _occupancyLive = false;
            }
            PickUpLoot();

            // (4) deaths
            foreach (var u in _units.ToArray())
            {
                if (!u.IsDead) continue;
                events.Add(new UnitKilled(u.Id, u.LastDamagedBy, u.Enemy?.Id, u.Character?.Id, u.Pos));
                var spawn = _spawns.Find(sp => sp.AliveUnitId == u.Id);
                RemoveUnit(u.Id);
                if (u.Enemy != null)
                {
                    DropLoot(u.Enemy, u.Pos, tick);
                    if (spawn != null) spawn.RespawnAtTick = tick + spawn.Def.RespawnTicks;
                }
            }

            // (5) ground item despawn
            _groundItems.RemoveAll(g => g.DespawnAtTick <= tick);
        }

        private void PickUpLoot()
        {
            if (_groundItems.Count == 0) return;
            foreach (var u in _units)
            {
                if (u.IsDead || u.Character == null) continue;
                foreach (var g in _groundItems)
                {
                    if (g.Count <= 0 || g.Pos != u.Pos) continue;
                    g.Count -= u.Character.Inventory.TryAdd(_db.Item(g.ItemId), g.Count);
                }
            }
            _groundItems.RemoveAll(g => g.Count <= 0);
        }

        private void SpawnEnemy(SpawnPoint sp)
        {
            var def = _db.Enemy(sp.Def.EnemyId);
            var u = new Unit
            {
                Id = _nextUnitId(),
                Team = Team.Enemies,
                Enemy = def,
                Pos = FindFreeTileNear(sp.Def.Pos),
                Home = sp.Def.Pos,
            };
            RecomputeStats(u);
            u.Hp = u.Stats.Get(StatType.MaxHp);
            InsertUnit(u);
            sp.AliveUnitId = u.Id;
        }

        private void InsertUnit(Unit u)
        {
            int i = _units.Count;
            while (i > 0 && _units[i - 1].Id > u.Id) i--;
            _units.Insert(i, u);
        }

        /// <summary>
        /// Floods from the unit over walkable tiles free of other living units; ask the returned pathfinder's
        /// CanReach until the next flood.
        /// </summary>
        internal Pathfinder FloodFrom(Unit u)
        {
            _paths.Flood(u.Pos, p => IsOccupiedByOther(p, u));
            return _paths;
        }

        public bool IsOccupiedByOther(GridPos p, Unit self)
        {
            if (_occupancyLive && Map.InBounds(p) && _occupancy[p.Y * Map.Width + p.X] == 0) return false;
            foreach (var o in _units)
                if (o != self && !o.IsDead && o.Pos == p) return true;
            return false;
        }

        private void RebuildOccupancy()
        {
            Array.Clear(_occupancy, 0, _occupancy.Length);
            foreach (var o in _units)
                if (!o.IsDead) AdjustOccupancy(o.Pos, +1);
            _occupancyLive = true;
        }

        private void AdjustOccupancy(GridPos p, int delta)
        {
            if (Map.InBounds(p)) _occupancy[p.Y * Map.Width + p.X] += delta;
        }

        private bool IsFree(GridPos p)
        {
            if (!Map.IsWalkable(p)) return false;
            foreach (var o in _units)
                if (!o.IsDead && o.Pos == p) return false;
            return true;
        }

        /// <summary>Chebyshev rings around center; each ring is walked clockwise starting from its north edge.</summary>
        private GridPos FindFreeTileNear(GridPos center)
        {
            int maxR = Math.Max(Map.Width, Map.Height);
            for (int r = 0; r <= maxR; r++)
            {
                if (r == 0)
                {
                    if (IsFree(center)) return center;
                    continue;
                }
                for (int x = -r; x <= r; x++) { var p = new GridPos(center.X + x, center.Y - r); if (IsFree(p)) return p; }
                for (int y = -r + 1; y <= r; y++) { var p = new GridPos(center.X + r, center.Y + y); if (IsFree(p)) return p; }
                for (int x = r - 1; x >= -r; x--) { var p = new GridPos(center.X + x, center.Y + r); if (IsFree(p)) return p; }
                for (int y = r - 1; y > -r; y--) { var p = new GridPos(center.X - r, center.Y + y); if (IsFree(p)) return p; }
            }
            throw new InvalidOperationException("No free tile in location '" + Id + "'");
        }
    }
}
