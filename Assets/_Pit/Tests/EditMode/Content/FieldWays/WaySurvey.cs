using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Tests.Support;
using Unity.Mathematics;

namespace Pit.Tests.Content.FieldWays
{
    /// <summary>How much longer than the straight line the ways past each kind of obstacle on the shipped field are.</summary>
    public sealed class WaySurvey
    {
        private readonly float[] _bands = { 0f, 3f, 5.6f, 8f, 12.6f };
        private readonly ShippedFieldStage _stage;

        public WaySurvey(ShippedFieldStage stage)
        {
            _stage = stage;
        }

        /// <summary>For each kind the ways of so many pairs within the default search distance with nothing else between them.</summary>
        public Dictionary<ObstacleKind, List<FieldWay>> MeasureKinds(FieldSample sample, int count)
        {
            const float least = 2f;
            float most = _stage.BetweenMiddles(ShippedFieldStage.Rat, _stage.Rules.DefaultSearchRadius);
            return new[] { ObstacleKind.LoneTree, ObstacleKind.Trees, ObstacleKind.Fence, ObstacleKind.Water }
                .ToDictionary(kind => kind, kind => _stage.Measure(sample.Across(_stage.Obstacles.CellsOf(kind), least, most, count, pair => _stage.Obstacles.Between(pair) == kind)));
        }

        /// <summary>A line for each kind and range of distances.</summary>
        public void Print(Dictionary<ObstacleKind, List<FieldWay>> kinds)
        {
            int detour = _stage.Rules.DetourPercent;
            foreach (var (kind, ways) in kinds)
            {
                TestContext.WriteLine($"{kind}: {ways.Count} pairs, {ways.Count(way => !way.IsWhole)} without a whole path");
                for (int band = 1; band < _bands.Length; band++)
                {
                    var shares = ways.Where(way => way.Pair.Distance > _bands[band - 1] && way.Pair.Distance <= _bands[band]).OrderBy(way => way.DetourPercent).ToList();
                    if (shares.Count > 0)
                    {
                        TestContext.WriteLine($"  {_bands[band - 1]:F1} to {_bands[band]:F1} apart, {shares.Count} pairs: longer by {shares[shares.Count / 2].DetourPercent:F1} % (median), {shares[shares.Count * 95 / 100].DetourPercent:F1} % (95 of 100), at most {shares[shares.Count - 1].DetourPercent:F1} % ({shares[shares.Count - 1]}); over {detour} %: {shares.Count(way => way.DetourPercent > detour)}");
                    }
                }
            }
        }
    }
}
