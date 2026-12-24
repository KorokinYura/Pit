using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// A full rat zone of the shipped field provoked from across the stream: every round its rats are put back on their shore and
    /// all hit in the same tick by four on the other one (on manual control, standing still), so that all of them search the way
    /// round at once, crowd over the bridge and arrive.
    /// </summary>
    public sealed class ZoneRoundTheStream
    {
        /// <summary>The longest of the ways takes about 90 ticks.</summary>
        private const int RoundTicks = 110;
        /// <summary>Between the centers of two units at the ends of a bow's reach.</summary>
        private const float BowReach = 6.6f;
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

        private readonly SimTestWorld _sim;
        private readonly Entity[] _shooters;
        private readonly Entity[] _rats;
        private readonly List<int> _walking = new List<int>();
        // Those that got to the far shore, at the end of each round.
        private readonly List<int> _arrived = new List<int>();
        // How many ticks into its round each counted tick was: 0 is the one that puts everyone back, 1 the one of the hits.
        private readonly List<int> _roundTicks = new List<int>();
        private int _tick;

        /// <param name="shooters">The members of the watched group, one for each cell of the far shore.</param>
        public ZoneRoundTheStream(SimTestWorld sim, Entity[] shooters)
        {
            _sim = sim;
            _shooters = shooters;
            var location = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(FieldKey));
            var grid = new NavGridView(sim.GetSingleton<ContentDatabase>().Blob, location.ContentIndex, location.Origin);
            foreach (var cell in _shore)
            {
                Assert.That(math.distance(cell, _farShore[0]), Is.LessThanOrEqualTo(BowReach), $"precondition: {cell} is in reach of the far shore");
                Assert.That(grid.IsDeepWaterBetween(grid.ToWorld(cell), grid.ToWorld(_farShore[0])), Is.True, $"precondition: the stream lies between {cell} and the far shore");
            }

            Assert.That(_shore.Concat(_farShore).All(cell => grid.IsWalkable(cell)), Is.True, "precondition: both shores are walkable there");
            _rats = RatsOfTheZone();
            Assert.That(_rats, Has.Length.EqualTo(_shore.Length), "precondition: a cell for each rat of the full zone");
        }

        /// <summary>The rats on their way to one of the shooters, summed over the counted ticks.</summary>
        public int Walking => _walking.Sum();

        /// <summary>The fewest rats that had got to the shooters when a counted round ended.</summary>
        public int FewestArrived => _arrived.Min();

        public int RatCount => _rats.Length;

        /// <summary>Before a tick: at the start of a round everyone is put on its place, in the next tick all rats are hit.</summary>
        public void Step()
        {
            int roundTick = _tick % RoundTicks;
            for (int i = 0; roundTick == 0 && i < _shooters.Length; i++)
            {
                _sim.Teleport(_shooters[i], Middle(_farShore[i]));
            }

            for (int i = 0; i < _rats.Length; i++)
            {
                if (roundTick == 0)
                {
                    _sim.Teleport(_rats[i], Middle(_shore[i]));
                    _sim.EntityManager.SetComponentData(_rats[i], new Health { Current = SturdyHp });
                }
                else if (roundTick == 1)
                {
                    _sim.RequestDamage(_rats[i], 1, source: _shooters[i % _shooters.Length]);
                }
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

        /// <summary>The tick in which the rats of the first whole counted round are hit, and the two after: they search in one of them.</summary>
        public string DescribeWave(double[] tickMs, IReadOnlyList<PathSearchCounts> searches)
        {
            int hit = _roundTicks.IndexOf(1);
            return string.Join("; ", Enumerable.Range(hit, 3).Select(tick => $"T+{tick - hit} {tickMs[tick]:F3} ms, {searches[tick].Searches} requests closing {searches[tick].ClosedCells} cells"));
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
