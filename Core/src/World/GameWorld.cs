using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Pit.Core.Characters;
using Pit.Core.Content;
using Pit.Core.Grid;
using Pit.Core.Sim;
using Pit.Core.Units;

namespace Pit.Core.World
{
    public sealed class GameWorld
    {
        private readonly ContentDb _db;
        private readonly SimRandom _rng;
        private readonly int _maxActive;
        private readonly List<Character> _roster = new List<Character>();
        private readonly List<Group> _groups = new List<Group>();
        private readonly SortedDictionary<string, Location> _locations = new SortedDictionary<string, Location>(StringComparer.Ordinal);
        private readonly Dictionary<int, int> _unitToGroup = new Dictionary<int, int>();
        private readonly List<SimEvent> _lastEvents = new List<SimEvent>();
        private int _nextUnitId;
        private int _nextCharacterId = 1;
        private int _nextGroupId = 1;

        public GameWorld(ContentDb db, ulong seed, int maxActiveCharacters = 4)
        {
            _db = db;
            _rng = new SimRandom(seed);
            _maxActive = maxActiveCharacters;
        }

        public int Tick { get; private set; }
        public long Gold { get; private set; }
        public IReadOnlyList<Character> Roster => _roster;
        public IReadOnlyList<Group> Groups => _groups;
        public int? ObservedGroupId { get; set; }
        public IReadOnlyList<SimEvent> LastTickEvents => _lastEvents;

        public Character Hire(string name, string classId)
        {
            var cls = _db.Class(classId);
            var c = new Character { Id = _nextCharacterId++, Name = name, ClassId = classId };
            int slot = 0;
            c.SkillBar.Set(slot, cls.BasicAttackSkillId);
            c.SkillBar.SetLooped(slot, true);
            slot++;
            foreach (var s in cls.SkillIds)
            {
                if (s == cls.BasicAttackSkillId) continue;
                if (slot >= SkillBar.SlotCount) break;
                c.SkillBar.Set(slot++, s);
            }
            _roster.Add(c);
            return c;
        }

        public Group CreateGroup(IEnumerable<int> characterIds)
        {
            var ids = characterIds.ToList();
            if (ids.Count != ids.Distinct().Count())
                throw new InvalidOperationException("Duplicate character in group");
            foreach (var id in ids)
            {
                if (!_roster.Any(c => c.Id == id))
                    throw new InvalidOperationException("Unknown character " + id);
                if (GroupOf(id) != null)
                    throw new InvalidOperationException("Character " + id + " is already in a group");
            }
            int active = _groups.Sum(g => g.CharacterIds.Count);
            if (active + ids.Count > _maxActive)
                throw new InvalidOperationException("Active character limit exceeded");
            var group = new Group { Id = _nextGroupId++ };
            group.CharacterIds.AddRange(ids);
            _groups.Add(group);
            return group;
        }

        public void Disband(int groupId)
        {
            var g = GetGroup(groupId);
            if (g.LocationId != null)
                throw new InvalidOperationException("Group " + groupId + " is in a location");
            _groups.Remove(g);
            if (ObservedGroupId == groupId) ObservedGroupId = null;
        }

        public void SendGroup(int groupId, string locationId)
        {
            var g = GetGroup(groupId);
            if (g.CharacterIds.Count == 0)
                throw new InvalidOperationException("Group " + groupId + " is empty");
            if (g.LocationId != null)
                throw new InvalidOperationException("Group " + groupId + " is already in a location");
            if (!_locations.TryGetValue(locationId, out var loc))
            {
                loc = new Location(_db.Location(locationId), _db, _rng, () => ++_nextUnitId);
                _locations.Add(locationId, loc);
            }
            foreach (var cid in g.CharacterIds)
            {
                var c = _roster.First(r => r.Id == cid);
                var u = loc.AddCharacter(c, g.Id, Tick);
                _unitToGroup[u.Id] = g.Id;
            }
            g.LocationId = locationId;
        }

        public void RecallGroup(int groupId)
        {
            var g = GetGroup(groupId);
            if (g.LocationId == null) return;
            var loc = _locations[g.LocationId];
            foreach (var u in loc.Units.Where(u => u.GroupId == g.Id && u.Character != null).ToList())
                loc.RemoveUnit(u.Id);
            g.LocationId = null;
        }

        public void IssueMove(int characterId, GridPos target)
        {
            var u = ManualUnit(characterId);
            if (u == null) return;
            u.MoveTarget = target;
            u.TargetUnitId = null;
        }

        public void IssueAttack(int characterId, int targetUnitId)
        {
            var u = ManualUnit(characterId);
            if (u == null) return;
            u.TargetUnitId = targetUnitId;
            u.MoveTarget = null;
        }

        public Location? GetLocation(string id) => _locations.TryGetValue(id, out var l) ? l : null;

        public Unit? FindUnit(int characterId)
        {
            var g = GroupOf(characterId);
            if (g?.LocationId == null) return null;
            return _locations[g.LocationId].Units.FirstOrDefault(u => u.Character?.Id == characterId);
        }

        public void Advance()
        {
            Tick++;
            _lastEvents.Clear();
            var emitted = new List<(Location loc, SimEvent ev)>();
            var buffer = new List<SimEvent>();
            foreach (var loc in _locations.Values)
            {
                buffer.Clear();
                loc.Tick(Tick, IsManual, buffer);
                foreach (var e in buffer) emitted.Add((loc, e));
            }
            foreach (var (loc, ev) in emitted)
            {
                _lastEvents.Add(ev);
                if (ev is UnitKilled k) HandleKill(loc, k);
            }
        }

        public string StateHash()
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("T").Append(Tick.ToString(inv)).Append(" G").Append(Gold.ToString(inv))
              .Append(" R").Append(_rng.State.ToString(inv)).Append('\n');
            foreach (var c in _roster.OrderBy(c => c.Id))
            {
                sb.Append("C").Append(c.Id.ToString(inv)).Append(" L").Append(c.Level.ToString(inv))
                  .Append(" X").Append(c.Xp.ToString(inv)).Append(" I[");
                for (int i = 0; i < c.Inventory.SlotCount; i++)
                {
                    var s = c.Inventory[i];
                    if (s != null) sb.Append(i.ToString(inv)).Append(':').Append(s.ItemId).Append('x').Append(s.Count.ToString(inv)).Append(';');
                }
                sb.Append("]\n");
            }
            foreach (var loc in _locations.Values)
            {
                sb.Append("L ").Append(loc.Id).Append('\n');
                foreach (var u in loc.Units.OrderBy(u => u.Id))
                {
                    sb.Append(" U").Append(u.Id.ToString(inv)).Append(" (").Append(u.Pos.X.ToString(inv)).Append(',')
                      .Append(u.Pos.Y.ToString(inv)).Append(") H").Append(u.Hp.ToString(inv))
                      .Append(" M").Append(u.NextMoveTick.ToString(inv)).Append(" E[");
                    foreach (var e in u.Effects)
                        sb.Append(e.EffectId).Append(':').Append(e.RemainingTicks.ToString(inv)).Append('@').Append(e.SourceUnitId.ToString(inv)).Append(';');
                    sb.Append("] CD[");
                    foreach (var cd in u.ReadyAtTick.OrderBy(kv => kv.Key, StringComparer.Ordinal))
                        sb.Append(cd.Key).Append(':').Append(cd.Value.ToString(inv)).Append(';');
                    sb.Append("]\n");
                }
                foreach (var g in loc.GroundItems.OrderBy(g => g.Id))
                    sb.Append(" G").Append(g.Id.ToString(inv)).Append(' ').Append(g.ItemId).Append('x').Append(g.Count.ToString(inv))
                      .Append(" (").Append(g.Pos.X.ToString(inv)).Append(',').Append(g.Pos.Y.ToString(inv)).Append(")\n");
            }
            return sb.ToString();
        }

        private bool IsManual(Unit u) =>
            u.Character != null && u.Character.Mode == ControlMode.Manual
            && ObservedGroupId != null && u.GroupId == ObservedGroupId;

        private Unit? ManualUnit(int characterId)
        {
            var g = GroupOf(characterId);
            if (g == null || ObservedGroupId != g.Id) return null;
            var u = FindUnit(characterId);
            if (u == null || u.Character == null || u.Character.Mode != ControlMode.Manual) return null;
            return u;
        }

        private Group GetGroup(int groupId) =>
            _groups.FirstOrDefault(g => g.Id == groupId)
            ?? throw new InvalidOperationException("Unknown group " + groupId);

        private Group? GroupOf(int characterId) => _groups.FirstOrDefault(g => g.CharacterIds.Contains(characterId));

        private void HandleKill(Location loc, UnitKilled k)
        {
            if (k.VictimCharacterId is int dead)
            {
                var g = GroupOf(dead);
                if (g != null)
                {
                    g.CharacterIds.Remove(dead);
                    if (g.CharacterIds.Count == 0) g.LocationId = null;
                }
                return;
            }
            if (k.EnemyId == null) return;
            if (!_unitToGroup.TryGetValue(k.KillerUnitId, out var killerGroupId)) return;

            var enemy = _db.Enemy(k.EnemyId);
            Gold += _rng.NextInt(enemy.GoldMin, enemy.GoldMax + 1);

            var recipients = loc.Units
                .Where(u => !u.IsDead && u.Character != null && u.GroupId == killerGroupId)
                .Select(u => u.Character!)
                .OrderBy(c => c.Id)
                .ToList();
            if (recipients.Count == 0) return;
            long share = enemy.XpReward / recipients.Count;
            long rest = enemy.XpReward % recipients.Count;
            for (int i = 0; i < recipients.Count; i++)
                Leveling.AddXp(recipients[i], share + (i == 0 ? rest : 0));
        }
    }
}
