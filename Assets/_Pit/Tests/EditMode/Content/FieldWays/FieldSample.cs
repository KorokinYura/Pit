using System;
using System.Collections.Generic;
using Pit.Sim.Navigation;
using Unity.Mathematics;
using Random = Unity.Mathematics.Random;

namespace Pit.Tests.Content.FieldWays
{
    /// <summary>Pairs of walkable cells of the shipped field, rolled from a fixed seed.</summary>
    public sealed class FieldSample
    {
        private const int MostTriesPerPair = 2000;
        private readonly NavGridView _grid;
        private Random _random;

        public FieldSample(NavGridView grid, uint seed)
        {
            _grid = grid;
            _random = Random.CreateFromIndex(seed);
        }

        /// <summary>
        /// Pairs with one of the obstacles' cells near the straight line between them, that far apart from middle to middle, which
        /// <paramref name="isWanted"/> takes; fewer when so many can't be found.
        /// </summary>
        public List<FieldPair> Across(IReadOnlyList<int2> obstacles, float least, float most, int count, Func<FieldPair, bool> isWanted)
        {
            return Roll(count, () =>
            {
                var over = (float2)obstacles[_random.NextInt(obstacles.Count)] + 0.5f;
                math.sincos(_random.NextFloat(2f * math.PI), out float sin, out float cos);
                float distance = _random.NextFloat(least, most);
                float before = _random.NextFloat(distance);
                var ahead = new float2(cos, sin);
                return new FieldPair((int2)math.floor(over - ahead * before), (int2)math.floor(over + ahead * (distance - before)));
            }, pair => pair.Distance >= least && pair.Distance <= most && isWanted(pair));
        }

        /// <summary>Pairs whose target is on one of these cells and whose start is anywhere within that distance of it.</summary>
        public List<FieldPair> Toward(IReadOnlyList<int2> targets, float most, int count, Func<FieldPair, bool> isWanted)
        {
            int reach = (int)math.ceil(most);
            return Roll(count, () =>
            {
                var to = targets[_random.NextInt(targets.Count)];
                return new FieldPair(to + _random.NextInt2(-reach, reach + 1), to);
            }, pair => pair.Distance <= most && isWanted(pair));
        }

        private List<FieldPair> Roll(int count, Func<FieldPair> roll, Func<FieldPair, bool> isWanted)
        {
            var pairs = new List<FieldPair>();
            for (int tries = 0; pairs.Count < count && tries < count * MostTriesPerPair; tries++)
            {
                var pair = roll();
                if (math.any(pair.From != pair.To) && _grid.IsWalkable(pair.From) && _grid.IsWalkable(pair.To) && isWanted(pair))
                {
                    pairs.Add(pair);
                }
            }

            return pairs;
        }
    }
}
