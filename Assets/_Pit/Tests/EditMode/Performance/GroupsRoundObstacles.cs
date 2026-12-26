using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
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
using Unity.Transforms;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// Four groups on autobattle on the shipped field that all set out in one tick after a target they see across something: two over
    /// the pond by its west border, two through the walled bandit camp's east side, each on a way of 40 to 75 tiles that leads out of their
    /// search distance, so that the memory (ChaseMemory) holds the target. In every mode whole groups follow by memory alone in some
    /// ticks, in spread often; in defend and focus it is mostly the leader, and the others mostly walk to it or after its target. The
    /// members' bars are empty, so they do nothing but walk and strike. Every round everyone is put back and forgets everything, the
    /// zones' enemies are sent home, and the groups take the three modes in turn, another one each round. The targets do nothing but
    /// stand, or walk to and fro on their side.
    /// </summary>
    public sealed class GroupsRoundObstacles
    {
        /// <summary>Most of the way round the camp, all of that round the pond.</summary>
        public const int RoundTicks = 200;
        // The ticks of a round in which something is done, before the simulation's.
        private const int HideTick = 0;
        private const int SetOutTick = 1;
        /// <summary>A leg of a target's walk.</summary>
        private const int LegTicks = 30;
        /// <summary>Edge to edge, one a player can set: the targets are nearer, the zones round about are not.</summary>
        private const float SearchDistance = 6f;
        /// <summary>With bows for the groups by the pond, whose targets stand out of a bow's range.</summary>
        private const float ArchersSearchDistance = 12f;
        /// <summary>How near its leader's place a member walks to that keeps to it.</summary>
        private const float ToLeaderDistance = 0.6f;
        private const int SturdyHp = 1_000_000;
        private const int ModeCount = 3;
        private const int GroupsByThePond = 2;
        private const string FieldKey = "field";
        private const string Prey = "rat";
        private readonly int2[] _starts =
        {
            new int2(3, 52), new int2(4, 52), new int2(5, 52), new int2(6, 52), new int2(4, 51), new int2(5, 51), new int2(3, 51), new int2(6, 51),
            new int2(189, 173), new int2(189, 174), new int2(189, 175), new int2(189, 176), new int2(188, 173), new int2(188, 174), new int2(188, 175), new int2(188, 176),
        };
        /// <summary>Where each target stands, and the other end of its walk.</summary>
        private readonly (int2 Place, int2 WalkEnd)[] _targetPlaces;
        private readonly (int2 Place, int2 WalkEnd)[] _placesForMelee =
        {
            (new int2(6, 56), new int2(4, 62)), (new int2(7, 55), new int2(5, 62)), (new int2(191, 174), new int2(191, 181)), (new int2(191, 176), new int2(191, 183)),
        };
        private readonly int2 _hidden = new int2(120, 120);

        private readonly SimTestWorld _sim;
        private readonly Entity[] _groups;
        private readonly Entity[] _members;
        private readonly Entity[] _targets;
        private readonly bool _areTargetsWalking;
        private readonly List<int> _searching = new List<int>();
        private readonly List<int> _byMemory = new List<int>();
        private readonly List<int> _toLeader = new List<int>();
        private readonly List<int> _searchesToLeader = new List<int>();
        // How many ticks into its round each counted tick was.
        private readonly List<int> _roundTicks = new List<int>();
        private readonly int[] _byMemoryInMode = new int[ModeCount];
        private readonly int[] _leadersByMemoryInMode = new int[ModeCount];
        private readonly int[] _mostOfOneGroupInMode = new int[ModeCount];
        private readonly int[] _wholeGroupsInMode = new int[ModeCount];
        private int _tick;
        private int _round;

        /// <param name="members">Those of the first group, then of the second and so on; the first of each leads it.</param>
        /// <param name="haveBows">The targets across the pond begin at the far end of their walk, since the members would shoot at once.</param>
        public GroupsRoundObstacles(SimTestWorld sim, Entity[] groups, Entity[] members, bool areTargetsWalking, bool haveBows)
        {
            _targetPlaces = _placesForMelee.Select((target, i) => haveBows && i < GroupsByThePond ? (target.WalkEnd, target.Place) : target).ToArray();
            _sim = sim;
            _groups = groups;
            _members = members;
            _areTargetsWalking = areTargetsWalking;
            Assert.That(members, Has.Length.EqualTo(_starts.Length), "precondition: a cell for each member");
            var location = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(FieldKey));
            var grid = new NavGridView(sim.GetSingleton<ContentDatabase>().Blob, location.ContentIndex, location.Origin);
            Assert.That(_starts.Concat(_targetPlaces.SelectMany(target => new[] { target.Place, target.WalkEnd })).Append(_hidden).Where(cell => !grid.IsWalkable(cell)), Is.Empty, "precondition: everyone stands on walkable cells");
            for (int i = 0; i < members.Length; i++)
            {
                bool seesFar = haveBows && i / MembersPerGroup < GroupsByThePond;
                sim.EntityManager.SetComponentData(members[i], new SearchRadius { Value = seesFar ? ArchersSearchDistance : SearchDistance });
                // A skill that is ready as the round begins would be used in the tick in which all set out.
                var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(members[i]);
                for (int slot = 0; slot < bar.Length; slot++)
                {
                    bar[slot] = default;
                }
            }

            _targets = _targetPlaces.Select(_ => sim.SpawnEnemy(Prey, FieldKey, Middle(_hidden))).ToArray();
            foreach (var target in _targets)
            {
                // The enemies' decisions leave out a unit without it, so this one goes only where it is sent.
                sim.EntityManager.RemoveComponent<HomePosition>(target);
            }
        }

        public int MemberCount => _members.Length;

        /// <summary>The members that followed by memory alone, summed over the counted ticks, by their group's mode.</summary>
        public IReadOnlyList<int> ByMemoryInMode => _byMemoryInMode;

        /// <summary>How many of those were their group's leader.</summary>
        public IReadOnlyList<int> LeadersByMemoryInMode => _leadersByMemoryInMode;

        /// <summary>Each group in each counted tick in which all its members followed by memory alone, summed by the group's mode.</summary>
        public IReadOnlyList<int> WholeGroupsInMode => _wholeGroupsInMode;

        /// <summary>The most members of one group that followed by memory alone in the same counted tick, by the group's mode.</summary>
        public IReadOnlyList<int> MostOfOneGroupInMode => _mostOfOneGroupInMode;

        /// <summary>The members that searched for a path in each tick in which all groups set out.</summary>
        public IEnumerable<int> SettingOut => Waves.Select(tick => _searching[tick]);

        private IEnumerable<int> Waves => Enumerable.Range(0, _roundTicks.Count).Where(tick => _roundTicks[tick] == SetOutTick);

        /// <summary>Before a tick: at the start of a round everyone is put back with the targets out of sight, then these are shown.</summary>
        public void Step()
        {
            int roundTick = _tick % RoundTicks;
            if (roundTick == HideTick)
            {
                _round = _tick / RoundTicks;
                SendZonesHome();
                for (int i = 0; i < _members.Length; i++)
                {
                    PutBack(_members[i], _starts[i]);
                    _sim.EntityManager.SetComponentData(_members[i], default(DroppedTarget));
                }

                for (int g = 0; g < _groups.Length; g++)
                {
                    _sim.EntityManager.SetComponentData(_groups[g], new GroupTactics { Mode = ModeOf(g) });
                }
            }

            if (roundTick <= SetOutTick)
            {
                for (int i = 0; i < _targets.Length; i++)
                {
                    PutBack(_targets[i], roundTick == SetOutTick ? _targetPlaces[i].Place : _hidden);
                }
            }

            if (_areTargetsWalking && roundTick >= SetOutTick && (roundTick - SetOutTick) % LegTicks == 0)
            {
                bool isOutward = (roundTick - SetOutTick) / LegTicks % 2 == 0;
                for (int i = 0; i < _targets.Length; i++)
                {
                    _sim.OrderMove(_targets[i], Middle(isOutward ? _targetPlaces[i].WalkEnd : _targetPlaces[i].Place));
                }
            }

            _tick++;
        }

        /// <summary>Call it after every tick, first after one that isn't counted.</summary>
        public void Look(MemoryFollowers memory, bool isCounted)
        {
            if (!isCounted)
            {
                return;
            }

            _roundTicks.Add((_tick - 1) % RoundTicks);
            _searching.Add(_members.Count(IsSearching));
            _byMemory.Add(_members.Count(memory.IsFollowing));
            var toLeader = Enumerable.Range(0, _members.Length).Where(IsWalkingToLeader).ToList();
            _toLeader.Add(toLeader.Count);
            _searchesToLeader.Add(toLeader.Count(i => IsSearching(_members[i])));
            for (int g = 0; g < _groups.Length; g++)
            {
                int mode = (int)ModeOf(g);
                int following = _members.Skip(g * MembersPerGroup).Take(MembersPerGroup).Count(memory.IsFollowing);
                _byMemoryInMode[mode] += following;
                _leadersByMemoryInMode[mode] += memory.IsFollowing(_members[g * MembersPerGroup]) ? 1 : 0;
                _wholeGroupsInMode[mode] += following == MembersPerGroup ? 1 : 0;
                _mostOfOneGroupInMode[mode] = math.max(_mostOfOneGroupInMode[mode], following);
            }
        }

        public string Describe()
        {
            return $"members following by memory alone {_byMemory.Average():F2} a tick (most {_byMemory.Max()} of {_members.Length}), in member ticks {string.Join(", ", _byMemoryInMode.Select((count, mode) => $"{(GroupTargetMode)mode} {count} ({_leadersByMemoryInMode[mode]} the leader's, most of one group at once {_mostOfOneGroupInMode[mode]} of {MembersPerGroup}, a whole group in {_wholeGroupsInMode[mode]} group ticks)"))}";
        }

        /// <summary>
        /// What keeping to a leader that walks costs: the tick in which most members searched the way to theirs, and the one with the most
        /// cells of those in which several did.
        /// </summary>
        public string DescribeKeepingToLeader(double[] tickMs, IReadOnlyList<PathSearchCounts> searches)
        {
            var together = Enumerable.Range(0, _searchesToLeader.Count).Where(tick => _searchesToLeader[tick] > 1).ToList();
            var shown = together.OrderByDescending(tick => _searchesToLeader[tick]).ThenByDescending(tick => searches[tick].ClosedCells).Take(1)
                .Concat(together.OrderByDescending(tick => searches[tick].ClosedCells).Take(1))
                .Select(tick => $"tick {tick} ({_roundTicks[tick]} into its round) {_searchesToLeader[tick]} of {searches[tick].Searches} requests, all closing {searches[tick].ClosedCells} cells, most in one {searches[tick].MostClosedCells}, {tickMs[tick]:F3} ms");
            return $"members walking to their leader {_toLeader.Average():F2} a tick (most {_toLeader.Max()}), their path requests {_searchesToLeader.Average():F2} a tick, {_searchesToLeader.Sum()} in all, several in {together.Count} ticks; most at once and most cells: {string.Join("; ", shown)}";
        }

        public string DescribeTick(int tick)
        {
            return $"{_roundTicks[tick]} ticks into its round, {_byMemory[tick]} members following by memory alone, {_searchesToLeader[tick]} searching the way to their leader";
        }

        /// <summary>The counted ticks in which all set out.</summary>
        public string DescribeWaves(double[] tickMs, IReadOnlyList<PathSearchCounts> searches)
        {
            return string.Join("; ", Waves.Select(tick => $"tick {tick} {tickMs[tick]:F3} ms, {_searching[tick]} members searching, {searches[tick].Searches} requests closing {searches[tick].ClosedCells} cells, most in one {searches[tick].MostClosedCells}"));
        }

        private int MembersPerGroup => _members.Length / _groups.Length;

        private GroupTargetMode ModeOf(int group) => (GroupTargetMode)((group + _round) % ModeCount);

        private bool IsSearching(Entity member) => _sim.EntityManager.GetComponentData<PathState>(member).SearchTick == _sim.CurrentTick;

        private bool IsWalkingToLeader(int member)
        {
            var leader = _members[member / MembersPerGroup * MembersPerGroup];
            return _members[member] != leader
                && _sim.EntityManager.IsComponentEnabled<MoveIntent>(_members[member])
                && math.distance(_sim.EntityManager.GetComponentData<MoveIntent>(_members[member]).TargetPosition, _sim.ToWorld(FieldKey, _sim.LocalPosition(leader))) <= ToLeaderDistance;
        }

        /// <summary>The zones' enemies that ran after the members would stand by their first cells, and be nearer than the targets.</summary>
        private void SendZonesHome()
        {
            var entities = _sim.EntityManager;
            using var query = entities.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<HomePosition>());
            using var enemies = query.ToEntityArray(Allocator.Temp);
            foreach (var enemy in enemies)
            {
                entities.SetComponentData(enemy, LocalTransform.FromPosition(new float3(entities.GetComponentData<HomePosition>(enemy).Value, 0f)));
                Stop(enemy);
            }
        }

        /// <summary>On its cell as if it had just come: healthy, on no way, after nobody.</summary>
        private void PutBack(Entity unit, int2 cell)
        {
            _sim.Teleport(unit, Middle(cell));
            _sim.EntityManager.SetComponentData(unit, new Health { Current = SturdyHp });
            Stop(unit);
        }

        /// <summary>On no way, after nobody.</summary>
        private void Stop(Entity unit)
        {
            var entities = _sim.EntityManager;
            entities.SetComponentData(unit, default(ChasedTarget));
            // The rest empty, but with the tick of its last search: PathRequestReasons takes another one for a search.
            entities.SetComponentData(unit, new PathState { SearchTick = entities.GetComponentData<PathState>(unit).SearchTick });
            entities.GetBuffer<PathWaypoint>(unit).Clear();
            entities.SetComponentEnabled<MoveIntent>(unit, false);
            entities.SetComponentEnabled<ActionIntent>(unit, false);
            entities.SetComponentEnabled<Swing>(unit, false);
        }

        private float2 Middle(int2 cell) => (float2)cell + 0.5f;
    }
}
