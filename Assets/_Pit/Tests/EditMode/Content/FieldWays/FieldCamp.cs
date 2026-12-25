using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;

namespace Pit.Tests.Content.FieldWays
{
    /// <summary>The spawn zones of one kind of enemy in one place; bandits and their archers are one kind.</summary>
    public sealed class FieldCamp
    {
        public FieldCamp(string kind, IReadOnlyList<int2> cells)
        {
            Kind = kind;
            Cells = cells;
        }

        public string Kind { get; }

        public IReadOnlyList<int2> Cells { get; }

        /// <summary>To the middle of its nearest cell.</summary>
        public float DistanceTo(float2 point)
        {
            float nearest = float.MaxValue;
            foreach (var cell in Cells)
            {
                nearest = math.min(nearest, math.distancesq(point, (float2)cell + 0.5f));
            }

            return math.sqrt(nearest);
        }

        public override string ToString() => $"the {Kind} camp at ({Cells.Average(cell => cell.x):F0}, {Cells.Average(cell => cell.y):F0})";
    }
}
