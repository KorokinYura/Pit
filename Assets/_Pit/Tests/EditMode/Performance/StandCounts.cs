using System.Collections.Generic;
using System.Linq;
using Pit.Sim.AI;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// What the searches for a stand (Stands) of the characters and of the enemies cost in each tick, and how long units waited for their
    /// turn: the ticks in a row in which one was due to be asked for and the cells of its system's tick were spent.
    /// </summary>
    public sealed class StandCounts
    {
        private readonly Dictionary<Entity, int> _waits = new Dictionary<Entity, int>();

        /// <summary>The characters' searches in each counted tick.</summary>
        public List<StandSearchCounts> Characters { get; } = new List<StandSearchCounts>();

        /// <summary>The enemies'.</summary>
        public List<StandSearchCounts> Enemies { get; } = new List<StandSearchCounts>();

        /// <summary>The characters that waited after each counted tick, and the enemies.</summary>
        public List<int2> Waiting { get; } = new List<int2>();

        /// <summary>The most ticks in a row a character waited, and an enemy, in the counted ticks.</summary>
        public int2 LongestWait { get; private set; }

        /// <summary>Units walking after the counted ticks with this answer, summed over them.</summary>
        public Dictionary<StandAnswer, int> Answers { get; } = new Dictionary<StandAnswer, int>();

        /// <summary>Call it after every tick, first after one that isn't counted.</summary>
        public void Look(SimTestWorld sim, bool isCounted)
        {
            var characters = sim.CharacterStandSearches();
            var enemies = sim.EnemyStandSearches();
            var waiting = LookAtWaits(sim, CostOf(characters), CostOf(enemies), isCounted);
            if (isCounted)
            {
                Characters.Add(characters);
                Enemies.Add(enemies);
                Waiting.Add(waiting);
            }
        }

        public int CostOf(in StandSearchCounts counts) => counts.ClosedCells + counts.Rays;

        public string Describe()
        {
            return $"searches for a stand, characters {Describe(Characters)}, longest wait for a turn {LongestWait.x} ticks (most waiting at once {Waiting.Max(tick => tick.x)}); "
                + $"enemies {Describe(Enemies)}, longest wait {LongestWait.y} ticks (most waiting at once {Waiting.Max(tick => tick.y)}); "
                + $"walking units by answer, unit ticks: {string.Join(", ", Answers.OrderBy(answer => answer.Key).Select(answer => $"{answer.Key} {answer.Value}"))}";
        }

        public string DescribeTick(int tick)
        {
            return $"characters {Characters[tick].Searches} searches for a stand, {Characters[tick].ClosedCells} cells and {Characters[tick].Rays} rays, enemies {Enemies[tick].Searches}, {Enemies[tick].ClosedCells} and {Enemies[tick].Rays}";
        }

        private string Describe(List<StandSearchCounts> ticks)
        {
            return $"{ticks.Sum(tick => tick.Searches)} in all, a tick {ticks.Average(tick => tick.Searches):F2} (most {ticks.Max(tick => tick.Searches)}), cells {ticks.Average(tick => tick.ClosedCells):F0} (most {ticks.Max(tick => tick.ClosedCells)}), rays {ticks.Average(tick => tick.Rays):F0} (most {ticks.Max(tick => tick.Rays)}), both together at most {ticks.Max(tick => CostOf(tick))}, told a turn from a bend {ticks.Sum(tick => tick.Bends)} times";
        }

        private int2 LookAtWaits(SimTestWorld sim, int characterCost, int enemyCost, bool isCounted)
        {
            int cells = sim.GetSingleton<DecisionRules>().StandCellsPerTick;
            var isSpent = new bool2(characterCost >= cells, enemyCost >= cells);
            var waiting = int2.zero;
            using var query = sim.EntityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<ChosenStand>(), ComponentType.ReadOnly<LocalTransform>(), ComponentType.ReadOnly<MoveIntent>() },
                None = new[] { ComponentType.ReadOnly<Dead>() },
            });
            using var walkers = query.ToEntityArray(Allocator.Temp);
            var last = new Dictionary<Entity, int>(_waits);
            _waits.Clear();
            foreach (var walker in walkers)
            {
                var chosen = sim.EntityManager.GetComponentData<ChosenStand>(walker);
                if (isCounted)
                {
                    Answers[chosen.Answer] = Answers.GetValueOrDefault(chosen.Answer) + 1;
                }

                int side = sim.EntityManager.HasComponent<EnemyUnit>(walker) ? 1 : 0;
                if (!isSpent[side] || !IsDue(sim, walker, chosen))
                {
                    continue;
                }

                int wait = last.GetValueOrDefault(walker) + 1;
                _waits[walker] = wait;
                waiting[side]++;
                if (isCounted)
                {
                    var longest = LongestWait;
                    longest[side] = math.max(longest[side], wait);
                    LongestWait = longest;
                }
            }

            return waiting;
        }

        /// <summary>
        /// Whoever was served, or had no question, has a later tick to ask in; one without a stand asks only on a long way, and not while
        /// it may not turn (Stands.MayTurn). Read after the tick, so one whose way was planned in it counts a tick early.
        /// </summary>
        private bool IsDue(SimTestWorld sim, Entity walker, in ChosenStand chosen)
        {
            uint tick = sim.CurrentTick;
            if (chosen.AskAgainTick > tick)
            {
                return false;
            }

            if (chosen.Answer == StandAnswer.Stand)
            {
                return true;
            }

            bool mayTurn = chosen.Turns == 0 || tick - chosen.SeenTick >= (long)sim.GetSingleton<MovementRules>().RepathIntervalTicks << math.min(chosen.Turns, 20);
            return mayTurn && IsOnLongWay(sim, walker);
        }

        private bool IsOnLongWay(SimTestWorld sim, Entity walker)
        {
            var path = sim.EntityManager.GetComponentData<PathState>(walker);
            var waypoints = sim.EntityManager.GetBuffer<PathWaypoint>(walker, true);
            if (path.PathFailed || path.IsPartial)
            {
                return true;
            }

            if (waypoints.Length < 2)
            {
                return false;
            }

            var position = sim.EntityManager.GetComponentData<LocalTransform>(walker).Position.xy;
            float straight = math.distance(position, waypoints[waypoints.Length - 1].Position);
            return default(PathLength).From(position, waypoints) > straight * (1f + sim.GetSingleton<DecisionRules>().DetourPercent / 100f);
        }
    }
}
