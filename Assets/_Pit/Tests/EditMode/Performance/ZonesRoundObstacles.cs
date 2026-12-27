using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// The big field's heaviest tick by design. In the tick of the walkers' long searches 14 rats across the stream and 14 bandits inside
    /// the camp's wall (<see cref="WalledCamp"/>) search the way round to a group in melee, which goes for them too; 8 archers across the pond and 8 inside the
    /// wall, which set out a tick before, look for stands, and so do the characters with bows across the pond; and one of the watched group
    /// is ordered at a rat in a closed room by the stream, whose search for a stand no way bounds. The archers behind the wall have none and spend the
    /// tick's cells. Every round everyone is put back and forgets everything.
    /// </summary>
    public sealed class ZonesRoundObstacles
    {
        /// <summary>Two walk orders of the walkers (BigFieldRun.OrderIntervalTicks); the first is the one everything falls on.</summary>
        public const int RoundTicks = 100;
        /// <summary>So many ticks before the next round everyone is put back, the groups out of sight.</summary>
        private const int LeadTicks = 3;
        public const int MeleeCount = 14;
        private const int ArcherCount = 8;
        private const int GroupSize = 4;
        private const float SearchDistance = 12f;
        private const string FieldKey = "field";
        private const string Rat = "rat";
        private const string Bandit = "bandit";
        private const string Archer = "bandit_archer";
        private const string Bow = "short_bow";
        private readonly int2 _hidden = new int2(120, 120);

        private readonly SimTestWorld _sim;
        private readonly Entity _attacker;
        private readonly Entity _roomRat;
        private readonly Side[] _sides;
        private readonly int2[] _hiddenCells;
        private readonly int2 _attackersCell;
        private readonly List<int> _idleEnemies = new List<int>();
        private int _tick;

        /// <param name="groups">Four groups on autobattle, one after another, at the stream, the pond and twice at the wall.</param>
        /// <param name="attacker">One of the watched group, on manual control.</param>
        /// <param name="room">The middle of a closed room (ClosedRoom).</param>
        public ZonesRoundObstacles(SimTestWorld sim, Entity[] groups, Entity attacker, int2 room)
        {
            _sim = sim;
            _attacker = attacker;
            var location = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(FieldKey));
            var grid = new NavGridView(sim.GetSingleton<ContentDatabase>().Blob, location.ContentIndex, float2.zero);
            var hidden = Around(grid, _hidden, groups.Length + 1);
            _hiddenCells = hidden.Take(groups.Length).ToArray();
            _attackersCell = hidden.Last();
            Assert.That(grid.AreConnected(room, _attackersCell), Is.False, "precondition: no way leads into the room");
            _roomRat = SpawnAlone(room);
            _sides = new[]
            {
                new Side(ZoneEnemies(Rat, new int2(25, 39), MeleeCount), Around(grid, new int2(25, 39), MeleeCount), groups.Take(GroupSize).ToArray(), Around(grid, new int2(28, 43), GroupSize), false),
                new Side(SpawnArchers(), Around(grid, new int2(5, 61), ArcherCount), groups.Skip(GroupSize).Take(GroupSize).ToArray(), Around(grid, new int2(4, 51), GroupSize), true),
                new Side(ZoneEnemies(Bandit, new int2(188, 173), MeleeCount), Around(grid, new int2(188, 173), MeleeCount), groups.Skip(2 * GroupSize).Take(GroupSize).ToArray(), Around(grid, new int2(191, 173), GroupSize), false),
                new Side(SpawnArchers(), Around(grid, new int2(188, 182), ArcherCount), groups.Skip(3 * GroupSize).ToArray(), Around(grid, new int2(191, 182), GroupSize), true),
            };
            var reset = new UnitReset(sim);
            foreach (var side in _sides)
            {
                for (int i = 0; i < side.Enemies.Length; i++)
                {
                    reset.Settle(side.Enemies[i], Middle(side.EnemyCells[i]));
                }
            }

            int bow = default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand);
            // Those at the wall have none: their searches would spend the characters' cells of the tick before the order's turn.
            foreach (var shooter in _sides[1].Party.Append(attacker))
            {
                sim.Equip(shooter, Bow, bow);
            }

            foreach (var member in groups)
            {
                sim.EntityManager.SetComponentData(member, new SearchRadius { Value = SearchDistance });
            }
        }

        /// <summary>How many of the enemies on all sides went after nobody, in each counted tick.</summary>
        public IReadOnlyList<int> IdleEnemies => _idleEnemies;

        /// <summary>Whether a counted tick is the one everything falls on, when the counting began with a round.</summary>
        public bool IsWave(int tick) => tick % RoundTicks == 0;

        /// <summary>Before a tick, and before the walkers' orders of that tick.</summary>
        public void Step()
        {
            int roundTick = _tick % RoundTicks;
            int step = (roundTick + LeadTicks) % RoundTicks;
            if (step == 0)
            {
                PutBackAll(_sides.SelectMany(side => side.Party).ToArray(), _hiddenCells);
            }

            foreach (var side in _sides.Where(side => step <= side.SetOutStep))
            {
                PutBackAll(side.Enemies, side.EnemyCells);
                if (step == side.SetOutStep)
                {
                    PutBackAll(side.Party, side.PartyCells);
                    continue;
                }

                for (int i = 0; i < side.Enemies.Length; i++)
                {
                    _sim.EntityManager.SetComponentData(side.Enemies[i], default(LastAttacker));
                    if (step == side.SetOutStep - 1)
                    {
                        // They go after whoever hit them in the next tick.
                        _sim.RequestDamage(side.Enemies[i], 1, source: side.Party[i % side.Party.Length]);
                    }
                }
            }

            if (roundTick == 0)
            {
                PutBackAll(new[] { _attacker }, new[] { _attackersCell });
                _sim.Queue(new ManualAttackRequest { Character = _attacker, Target = _roomRat });
            }

            _tick++;
        }

        /// <summary>Call it after every tick, first after one that isn't counted.</summary>
        public void Look(bool isCounted)
        {
            if (isCounted)
            {
                _idleEnemies.Add(_sides.Sum(side => side.Enemies.Count(enemy => _sim.EntityManager.GetComponentData<EnemyTarget>(enemy).Value == Entity.Null)));
            }
        }

        /// <summary>The cells nearest by the way walked to this one, itself the first.</summary>
        private int2[] Around(NavGridView grid, int2 middle, int count)
        {
            Assert.That(grid.IsWalkable(middle), Is.True, $"precondition: {middle} is walkable");
            var cells = new List<int2> { middle };
            for (int i = 0; i < cells.Count && cells.Count < count; i++)
            {
                foreach (var step in new[] { new int2(0, 1), new int2(0, -1), new int2(-1, 0), new int2(1, 0) })
                {
                    if (grid.IsWalkable(cells[i] + step) && !cells.Contains(cells[i] + step))
                    {
                        cells.Add(cells[i] + step);
                    }
                }
            }

            return cells.Take(count).ToArray();
        }

        /// <summary>Those of this kind that live nearest to a place.</summary>
        private Entity[] ZoneEnemies(string key, int2 near, int count)
        {
            using var query = _sim.EntityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<PersistentId>(), ComponentType.ReadOnly<HomePosition>() },
                None = new[] { ComponentType.ReadOnly<Dead>() },
            });
            using var enemies = query.ToEntityArray(Allocator.Temp);
            var found = enemies.ToArray()
                .Where(enemy => _sim.EntityManager.GetComponentData<EnemyUnit>(enemy).DefinitionId == new ContentId(key))
                .OrderBy(enemy => math.distance(_sim.LocalPosition(enemy), near))
                .ThenBy(enemy => _sim.EntityManager.GetComponentData<PersistentId>(enemy).Value)
                .Take(count)
                .ToArray();
            Assert.That(found, Has.Length.EqualTo(count), $"precondition: enough of {key} live in the field");
            return found;
        }

        /// <summary>More than the camp ships with.</summary>
        private Entity[] SpawnArchers() => Enumerable.Range(0, ArcherCount).Select(_ => _sim.SpawnEnemy(Archer, FieldKey, Middle(_hidden))).ToArray();

        private Entity SpawnAlone(int2 cell)
        {
            var rat = _sim.SpawnEnemy(Rat, FieldKey, Middle(cell));
            // The enemies' decisions leave out a unit without it.
            _sim.EntityManager.RemoveComponent<HomePosition>(rat);
            return rat;
        }

        private void PutBackAll(Entity[] units, int2[] cells)
        {
            var reset = new UnitReset(_sim);
            for (int i = 0; i < units.Length; i++)
            {
                reset.PutBack(units[i], Middle(cells[i]));
            }
        }

        private float2 Middle(int2 cell) => (float2)cell + 0.5f;

        /// <summary>The enemies on one side of something and the group on the other.</summary>
        private readonly struct Side
        {
            public Side(Entity[] enemies, int2[] enemyCells, Entity[] party, int2[] partyCells, bool areArchers)
            {
                Enemies = enemies;
                EnemyCells = enemyCells;
                Party = party;
                PartyCells = partyCells;
                SetOutStep = areArchers ? LeadTicks - 1 : LeadTicks;
            }

            public Entity[] Enemies { get; }

            public int2[] EnemyCells { get; }

            public Entity[] Party { get; }

            public int2[] PartyCells { get; }

            /// <summary>
            /// So many ticks after it was put back everyone sets out: into the round's first tick, or, for archers, the one before, so that
            /// they look for a stand in the first.
            /// </summary>
            public int SetOutStep { get; }
        }
    }
}
