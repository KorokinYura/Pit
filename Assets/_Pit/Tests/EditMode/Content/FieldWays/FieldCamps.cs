using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Content;
using Unity.Mathematics;

namespace Pit.Tests.Content.FieldWays
{
    /// <summary>The shipped field's spawn zones as places, and which of them a way passes.</summary>
    public sealed class FieldCamps
    {
        private const string ArcherSuffix = "_archer";
        private const float LookStep = 0.5f;

        public FieldCamps(IReadOnlyList<SpawnZoneDefinition> zones)
        {
            // Archers belong to the nearest camp of their kind.
            var cells = zones.Where(zone => !zone.Enemy.EndsWith(ArcherSuffix)).Select(zone => (Kind: zone.Enemy, Cells: zone.Cells.ToList())).ToList();
            foreach (var archers in zones.Where(zone => zone.Enemy.EndsWith(ArcherSuffix)))
            {
                string kind = archers.Enemy.Replace(ArcherSuffix, string.Empty);
                cells.Where(camp => camp.Kind == kind).OrderBy(camp => new FieldCamp(kind, camp.Cells).DistanceTo(archers.Cells[0])).First().Cells.AddRange(archers.Cells);
            }

            All = cells.Select(camp => new FieldCamp(camp.Kind, camp.Cells.Distinct().ToList())).ToList();
        }

        public IReadOnlyList<FieldCamp> All { get; }

        /// <summary>The place whose cell this is; null outside of all.</summary>
        public FieldCamp? At(int2 cell) => All.FirstOrDefault(camp => camp.Cells.Contains(cell));

        /// <summary>The camps other than the target's own that the way comes within that distance of, and how near.</summary>
        public List<(FieldCamp Camp, float Distance)> Passed(FieldWay way, float within)
        {
            var own = At(way.Pair.To);
            return All.Where(camp => camp != own)
                .Select(camp => (Camp: camp, Distance: Nearest(way, camp)))
                .Where(passed => passed.Distance <= within)
                .ToList();
        }

        private float Nearest(FieldWay way, FieldCamp camp)
        {
            float nearest = float.MaxValue;
            for (int i = 1; i < way.Points.Length; i++)
            {
                float length = math.distance(way.Points[i - 1], way.Points[i]);
                for (float along = 0f; along < length; along += LookStep)
                {
                    nearest = math.min(nearest, camp.DistanceTo(math.lerp(way.Points[i - 1], way.Points[i], along / length)));
                }
            }

            return math.min(nearest, camp.DistanceTo(way.Points[way.Points.Length - 1]));
        }
    }
}
