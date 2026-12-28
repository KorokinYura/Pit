using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// The east side of the shipped field's bandit camp, walled (<see cref="WalledCamp"/>), between those who want to get at each other: taunters outside (on
    /// manual control), whose taunt reaches over it to the bandits inside, so that their way leads around through a gate; and a
    /// group with one member dead inside and the others outside, who all can raise it and walk there. Every round puts the
    /// bandits and the raisers back on their places, so that the ways stay long.
    /// </summary>
    public sealed class LongWaysRound
    {
        /// <summary>A taunt and a walk while it holds (60 ticks); one of the taunters has it ready in every round.</summary>
        private const int RoundTicks = 75;
        private const int BanditCount = 10;
        private const int BanditsPerRow = 2;
        private const string FieldKey = "field";
        private const string CampEnemy = "bandit";
        private const string Staff = "wooden_staff";
        private const int DeadlyDamage = 10_000_000;

        // The fence is the column x = 190; its cells are checked to be blocked, the others to be free.
        private readonly int2 _fenceLow = new int2(190, 160);
        private readonly int2 _fenceHigh = new int2(190, 188);
        private readonly int2 _campLow = new int2(159, 160);
        private readonly int2 _banditsCell = new int2(188, 178);
        private readonly int2 _tauntersCell = new int2(191, 179);
        private readonly int2 _raisersCell = new int2(194, 170);
        /// <summary>So deep in the camp that nobody raises it from outside the fence, which stops no resurrection.</summary>
        private readonly int2 _bodyCell = new int2(182, 174);

        private readonly SimTestWorld _sim;
        private readonly Entity[] _taunters;
        private readonly Entity[] _group;
        private readonly Entity[] _bandits;
        private readonly TauntCounts _taunts = new TauntCounts();
        private readonly List<int> _walkingRaisers = new List<int>();
        // How many ticks into its round each counted tick was: 0 is the one that puts everyone back, 1 the one that asks for the taunt.
        private readonly List<int> _roundTicks = new List<int>();
        private int _tick;

        /// <param name="taunters">The members of the watched group, on manual control.</param>
        /// <param name="group">A group in the field; its last member dies inside the camp in the first tick.</param>
        public LongWaysRound(SimTestWorld sim, ContentDefinitions content, Entity[] taunters, Entity[] group)
        {
            _sim = sim;
            _taunters = taunters;
            _group = group;
            var field = content.Locations.Find(location => location.Key == FieldKey);
            var blocked = field.BlockedCells.ToHashSet();
            Assert.That(Enumerable.Range(_fenceLow.y, _fenceHigh.y - _fenceLow.y + 1).All(y => blocked.Contains(new int2(_fenceLow.x, y))), Is.True, "precondition: the camp's east fence stands where this case needs it");
            var stood = Enumerable.Range(0, BanditCount).Select(BanditPlace)
                .Concat(Enumerable.Range(0, taunters.Length).Select(i => PlaceOf(_tauntersCell, i)))
                .Concat(Enumerable.Range(0, group.Length - 1).Select(i => PlaceOf(_raisersCell, i)))
                .Append(PlaceOf(_bodyCell, 0))
                .Select(place => (int2)math.floor(place));
            Assert.That(stood.Where(blocked.Contains), Is.Empty, "precondition: both sides of the fence are walkable there");
            _bandits = BanditsInCamp();
            Assert.That(_bandits.Length, Is.EqualTo(BanditCount), "precondition: enough bandits live in the camp");
            var reset = new UnitReset(sim);
            for (int i = 0; i < _bandits.Length; i++)
            {
                reset.Settle(_bandits[i], BanditPlace(i));
            }

            foreach (var taunter in taunters)
            {
                sim.SetKnownLevel(taunter, TauntContent.Taunt, 1);
                sim.PutOnBar(taunter, 0, TauntContent.Taunt);
            }

            float farthest = sim.GetSingleton<DecisionRules>().MaxSearchRadius;
            foreach (var member in group)
            {
                sim.SetKnownLevel(member, ReviveContent.Resurrection, 1);
                sim.Equip(member, Staff, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
                sim.PutOnBar(member, 0, ReviveContent.Resurrection, isLooped: true);
                sim.EntityManager.SetComponentData(member, new SearchRadius { Value = farthest });
            }
        }

        /// <summary>The taunted bandits on their way to their taunter, summed over the counted ticks.</summary>
        public int WalkingTaunted => _taunts.Walking.Sum();

        /// <summary>The members on their way to the body, summed over the counted ticks.</summary>
        public int WalkingRaisers => _walkingRaisers.Sum();

        /// <summary>Before a tick: at the start of a round everyone is put on its place, then one of the taunters taunts.</summary>
        public void Step()
        {
            if (_tick == 0)
            {
                var victim = _group[_group.Length - 1];
                _sim.Teleport(victim, PlaceOf(_bodyCell, 0));
                _sim.RequestDamage(victim, DeadlyDamage);
            }

            if (_tick % RoundTicks == 0)
            {
                Place(_group.Take(_group.Length - 1).ToArray(), _raisersCell);
                Place(_taunters, _tauntersCell);
                for (int i = 0; i < _bandits.Length; i++)
                {
                    _sim.Teleport(_bandits[i], BanditPlace(i));
                    // Else one that no taunt holds any more would go on after the last round's taunter.
                    _sim.EntityManager.SetComponentData(_bandits[i], default(ChasedTarget));
                }
            }

            // A tick later: who is in reach is asked of the places the last tick left.
            if (_tick % RoundTicks == 1)
            {
                var taunter = _taunters[_tick / RoundTicks % _taunters.Length];
                _sim.Queue(new UseSkillBarSlotRequest { Character = taunter, Slot = 0, SkillId = new ContentId(TauntContent.Taunt) });
            }

            _tick++;
        }

        /// <summary>Call it after every tick, first after one that isn't counted.</summary>
        public void Look(bool isCounted)
        {
            _taunts.Look(_sim, isCounted);
            if (isCounted)
            {
                _walkingRaisers.Add(CountWalkingRaisers());
                _roundTicks.Add((_tick - 1) % RoundTicks);
            }
        }

        public string Describe()
        {
            return $"{_taunts.Describe()}; raisers walking to the body {_walkingRaisers.Average():F2} (most {_walkingRaisers.Max()})";
        }

        /// <summary>
        /// The tick of a taunt over the fence and the next. No other round's lands in them, so the long searches in them are
        /// one wave's, beside those of the three raisers and the short ones of the field's fights.
        /// </summary>
        public string DescribeWave(double[] tickMs, IReadOnlyList<PathSearchCounts> searches)
        {
            return _taunts.DescribeWave(tickMs, searches);
        }

        public string DescribeTick(int tick)
        {
            return $"{_roundTicks[tick]} ticks into its round, {_taunts.DescribeTick(tick)}, {_taunts.Walking[tick]} taunted and {_walkingRaisers[tick]} raisers walking";
        }

        private int CountWalkingRaisers()
        {
            var fallen = _sim.EntityManager.GetComponentData<Fallen>(_group[_group.Length - 1]);
            if (fallen.Body == Entity.Null)
            {
                return 0;
            }

            var place = _sim.EntityManager.GetComponentData<LocalTransform>(fallen.Body).Position.xy;
            return _group.Take(_group.Length - 1).Count(member => IsWalkingToRaise(member, place));
        }

        /// <summary>To the body, or to the place it chose to raise it from.</summary>
        private bool IsWalkingToRaise(Entity member, float2 body)
        {
            var target = _sim.EntityManager.GetComponentData<MoveIntent>(member).TargetPosition;
            var chosen = _sim.EntityManager.GetComponentData<ChosenStand>(member);
            return _sim.EntityManager.IsComponentEnabled<MoveIntent>(member)
                && (target.Equals(body) || (chosen.Answer == StandAnswer.Stand && target.Equals(chosen.Place)));
        }

        /// <summary>The first of the bandits that live inside the fence, in the order of their ids.</summary>
        private Entity[] BanditsInCamp()
        {
            var bandit = new ContentId(CampEnemy);
            using var query = _sim.EntityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<PersistentId>(), ComponentType.ReadOnly<LocalTransform>() },
                None = new[] { ComponentType.ReadOnly<Dead>() },
            });
            using var enemies = query.ToEntityArray(Allocator.Temp);
            return enemies.ToArray()
                .Where(enemy => _sim.EntityManager.GetComponentData<EnemyUnit>(enemy).DefinitionId == bandit && IsInCamp(_sim.LocalPosition(enemy)))
                .OrderBy(enemy => _sim.EntityManager.GetComponentData<PersistentId>(enemy).Value)
                .Take(BanditCount)
                .ToArray();
        }

        private bool IsInCamp(float2 place)
        {
            return math.all(place > _campLow) && math.all(place < _fenceHigh);
        }

        /// <summary>Two by two along the inside of the fence, all in the taunt's reach over it.</summary>
        private float2 BanditPlace(int index)
        {
            return (float2)_banditsCell + new float2(0.5f + index % BanditsPerRow, 0.5f + index / BanditsPerRow);
        }

        private void Place(Entity[] units, int2 cell)
        {
            for (int i = 0; i < units.Length; i++)
            {
                _sim.Teleport(units[i], PlaceOf(cell, i));
            }
        }

        /// <summary>One cell each, up along the fence.</summary>
        private float2 PlaceOf(int2 cell, int index)
        {
            return (float2)cell + new float2(0.5f, 0.5f + index);
        }
    }
}
