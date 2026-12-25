using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// A full rat zone of the shipped field provoked from across the stream by four on manual control. Every round its rats are put
    /// back on their shore and forget everything, with the four out of sight; a tick later all rats are hit; before the next the four
    /// stand on the other shore, so in that tick all rats search the way round, crowd over the bridge and arrive. In a walking
    /// round (<see cref="BeginWalkingRound"/>) one of the four has hit them all and walks up and down its shore.
    /// </summary>
    public sealed class ZoneRoundTheStream
    {
        /// <summary>The longest of the ways takes about 90 ticks.</summary>
        public const int RoundTicks = 110;
        // The ticks of a round in which something is done to them, before the simulation's.
        private const int HideTick = 0;
        private const int HitTick = 1;
        private const int SearchTick = 2;
        /// <summary>A leg up or down the shore takes a little less.</summary>
        private const int LegTicks = 25;
        /// <summary>Farther than any rat notices anyone.</summary>
        private const float OutOfSight = 12f;
        /// <summary>Between two centers: a rat that bites, or stands behind one that does.</summary>
        private const float ArrivedDistance = 2f;
        /// <summary>What a rat has at the start of a round: the shooters strike back, and none may die before the measuring ends.</summary>
        private const int SturdyHp = 10_000;
        private const string FieldKey = "field";
        private const string ZoneEnemy = "rat";

        // The zone's cells lie in this square; its rats are put on the shore's cells.
        private readonly int2 _zoneLow = new int2(20, 31);
        private readonly int2 _zoneEnd = new int2(30, 41);
        private readonly int2[] _shore =
        {
            new int2(26, 40), new int2(25, 39), new int2(24, 38), new int2(25, 40), new int2(25, 38), new int2(26, 39), new int2(24, 39),
            new int2(27, 39), new int2(26, 38), new int2(24, 40), new int2(23, 39), new int2(26, 37), new int2(27, 38), new int2(23, 40),
        };
        private readonly int2[] _farShore = { new int2(28, 43), new int2(28, 44), new int2(29, 43), new int2(29, 44) };
        private readonly int2[] _hidden = { new int2(30, 58), new int2(31, 58), new int2(30, 59), new int2(31, 59) };
        /// <summary>The other end of the walk that starts on the far shore's first cell.</summary>
        private readonly int2 _walkEnd = new int2(25, 48);

        private readonly SimTestWorld _sim;
        private readonly Entity[] _shooters;
        private readonly Entity[] _rats;
        private readonly List<int> _walking = new List<int>();
        // Those that got to the far shore, at the end of each round.
        private readonly List<int> _arrived = new List<int>();
        // How many ticks into its round each counted tick was.
        private readonly List<int> _roundTicks = new List<int>();
        private int _tick;
        private bool _isWalking;

        /// <param name="shooters">The members of the watched group, one for each cell of the far shore.</param>
        public ZoneRoundTheStream(SimTestWorld sim, Entity[] shooters)
        {
            _sim = sim;
            _shooters = shooters;
            var location = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(FieldKey));
            var grid = new NavGridView(sim.GetSingleton<ContentDatabase>().Blob, location.ContentIndex, location.Origin);
            float reach = new LongestShot(sim.GetSingleton<ContentDatabase>().Blob, sim.GetSingleton<CombatRules>()).ReachIn(location.ContentIndex);
            foreach (var cell in _shore)
            {
                Assert.That(math.distance(cell, _farShore[0]), Is.LessThanOrEqualTo(reach), $"precondition: {cell} is in reach of the far shore");
                Assert.That(math.distance(cell, _hidden[0]), Is.GreaterThan(OutOfSight), $"precondition: nobody is seen from {cell}");
                Assert.That(new CellLine().IsBetween(grid, grid.IsLow, grid.ToWorld(cell), grid.ToWorld(_farShore[0])), Is.True, $"precondition: the stream lies between {cell} and the far shore");
            }

            Assert.That(_shore.Concat(_farShore).Concat(_hidden).Append(_walkEnd).All(cell => grid.IsWalkable(cell)), Is.True, "precondition: everyone stands on walkable cells");
            _rats = RatsOfTheZone();
            Assert.That(_rats, Has.Length.EqualTo(_shore.Length), "precondition: a cell for each rat of the full zone");
        }

        /// <summary>The rats on their way to one of the shooters, summed over the counted ticks.</summary>
        public int Walking => _walking.Sum();

        /// <summary>The fewest rats that had got to the shooters when a counted round ended.</summary>
        public int FewestArrived => _arrived.Min();

        public int RatCount => _rats.Length;

        /// <summary>The counted ticks in which all rats search the way round.</summary>
        public IEnumerable<int> Waves => Enumerable.Range(0, _roundTicks.Count).Where(tick => _roundTicks[tick] == SearchTick);

        /// <summary>The next tick begins a round with a walking shooter; what was counted before is forgotten.</summary>
        public void BeginWalkingRound()
        {
            _isWalking = true;
            _tick = 0;
            _walking.Clear();
            _arrived.Clear();
            _roundTicks.Clear();
        }

        /// <summary>Before a tick: at the start of a round everyone is put on its place, then all rats are hit, then the shooters are across.</summary>
        public void Step()
        {
            int roundTick = _tick % RoundTicks;
            if (roundTick == HideTick)
            {
                Place(_shooters, _hidden);
            }

            if (roundTick == SearchTick)
            {
                Place(_isWalking ? _shooters.Take(1).ToArray() : _shooters, _farShore);
            }

            for (int i = 0; roundTick <= SearchTick && i < _rats.Length; i++)
            {
                PutBack(_rats[i], _shore[i], forgetsAttacker: roundTick != SearchTick);
                if (roundTick == HitTick)
                {
                    _sim.RequestDamage(_rats[i], 1, source: _shooters[_isWalking ? 0 : i % _shooters.Length]);
                }
            }

            if (_isWalking && roundTick >= SearchTick && (roundTick - SearchTick) % LegTicks == 0)
            {
                bool isOutward = (roundTick - SearchTick) / LegTicks % 2 == 0;
                var order = _sim.EntityManager.CreateEntity();
                _sim.EntityManager.AddComponentData(order, new ManualMoveRequest { Character = _shooters[0], Position = _sim.ToWorld(FieldKey, Middle(isOutward ? _walkEnd : _farShore[0])) });
            }

            _tick++;
        }

        /// <summary>Call it after every tick, first after one that isn't counted.</summary>
        public void Look(bool isCounted)
        {
            if (!isCounted)
            {
                return;
            }

            int roundTick = (_tick - 1) % RoundTicks;
            _roundTicks.Add(roundTick);
            _walking.Add(_rats.Count(IsOnItsWay));
            if (roundTick == RoundTicks - 1)
            {
                _arrived.Add(_rats.Count(HasArrived));
            }
        }

        public string Describe()
        {
            return $"{_rats.Length} rats, on their way {_walking.Average():F2} (most {_walking.Max()}), across at the end of each round {string.Join("/", _arrived)}";
        }

        public string DescribeTick(int tick)
        {
            return $"{_roundTicks[tick]} ticks into its round, {_walking[tick]} rats on their way";
        }

        /// <summary>The first counted tick in which all rats search, and the two after.</summary>
        public string DescribeWave(double[] tickMs, IReadOnlyList<PathSearchCounts> searches)
        {
            int wave = Waves.First();
            return string.Join("; ", Enumerable.Range(wave, 3).Select(tick => $"T+{tick - wave} {tickMs[tick]:F3} ms, {searches[tick].Searches} requests closing {searches[tick].ClosedCells} cells"));
        }

        /// <summary>A rat on its cell as if it had just come into the world: healthy, on no way, in no fight.</summary>
        private void PutBack(Entity rat, int2 cell, bool forgetsAttacker)
        {
            var entities = _sim.EntityManager;
            _sim.Teleport(rat, Middle(cell));
            entities.SetComponentData(rat, new Health { Current = SturdyHp });
            entities.SetComponentData(rat, default(EnemyTarget));
            entities.SetComponentData(rat, default(ChasedTarget));
            entities.SetComponentData(rat, default(PathState));
            entities.GetBuffer<PathWaypoint>(rat).Clear();
            entities.SetComponentEnabled<MoveIntent>(rat, false);
            entities.SetComponentEnabled<ActionIntent>(rat, false);
            entities.SetComponentEnabled<Swing>(rat, false);
            if (forgetsAttacker)
            {
                entities.SetComponentData(rat, default(LastAttacker));
            }
        }

        private void Place(Entity[] units, int2[] cells)
        {
            for (int i = 0; i < units.Length; i++)
            {
                _sim.Teleport(units[i], Middle(cells[i]));
            }
        }

        private bool IsOnItsWay(Entity rat)
        {
            return _shooters.Contains(_sim.EntityManager.GetComponentData<EnemyTarget>(rat).Value) && _sim.EntityManager.IsComponentEnabled<MoveIntent>(rat);
        }

        private bool HasArrived(Entity rat)
        {
            return _shooters.Any(shooter => math.distance(_sim.LocalPosition(rat), _sim.LocalPosition(shooter)) <= ArrivedDistance);
        }

        /// <summary>The zone's living rats, in the order of their ids.</summary>
        private Entity[] RatsOfTheZone()
        {
            var rat = new ContentId(ZoneEnemy);
            using var query = _sim.EntityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<PersistentId>() },
                None = new[] { ComponentType.ReadOnly<Dead>() },
            });
            using var enemies = query.ToEntityArray(Allocator.Temp);
            return enemies.ToArray()
                .Where(enemy => _sim.EntityManager.GetComponentData<EnemyUnit>(enemy).DefinitionId == rat && IsInZone(_sim.LocalPosition(enemy)))
                .OrderBy(enemy => _sim.EntityManager.GetComponentData<PersistentId>(enemy).Value)
                .ToArray();
        }

        private bool IsInZone(float2 place)
        {
            return math.all(place >= _zoneLow) && math.all(place < _zoneEnd);
        }

        private float2 Middle(int2 cell)
        {
            return (float2)cell + 0.5f;
        }
    }
}
