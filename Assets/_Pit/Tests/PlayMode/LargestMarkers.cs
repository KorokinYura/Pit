using System;
using System.Collections.Generic;
using System.Linq;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The profiler markers that take the most of a tick frame on average, for the printout. Not among them: the graphics
    /// threads' waits for each other (Gfx.WaitFor*), which are no work. Broken readings are left out (<see cref="MarkerReadings"/>).
    /// </summary>
    public sealed class LargestMarkers
    {
        private const int Shown = 25;

        /// <param name="isTickFrame">Per measured frame, whether the simulation ticked in it.</param>
        /// <param name="names">Of the markers recorded.</param>
        /// <param name="markerMs">A measured frame's time of a marker (its index among the names).</param>
        public string Summary(IReadOnlyList<bool> isTickFrame, IReadOnlyList<string> names, Func<int, int, double> markerMs)
        {
            var ticks = Enumerable.Range(0, isTickFrame.Count).Where(frame => isTickFrame[frame]).ToList();
            var others = Enumerable.Range(0, isTickFrame.Count).Where(frame => !isTickFrame[frame]).ToList();
            var largest = Enumerable.Range(0, names.Count).Where(marker => !names[marker].StartsWith("Gfx.WaitFor", StringComparison.Ordinal))
                .Select(marker => (Marker: marker, Tick: Readings(ticks, marker, markerMs))).Where(marker => marker.Tick.Known.Count > 0)
                .OrderByDescending(marker => marker.Tick.Average).Take(Shown)
                .Select(marker => FormattableString.Invariant($"{Label(names[marker.Marker])} {marker.Tick.Average:F2} ms ({Other(Readings(others, marker.Marker, markerMs))}){marker.Tick.Note}"));
            return $"the largest markers of a tick frame, on average, with another frame's average in brackets (one can lie in another, so don't add them up; * on worker threads or summed over all threads): {string.Join(", ", largest)}";
        }

        private MarkerReadings Readings(List<int> frames, int marker, Func<int, int, double> markerMs)
        {
            return new MarkerReadings(frames.Select(frame => (double?)markerMs(frame, marker)));
        }

        private string Other(MarkerReadings readings)
        {
            return readings.Known.Count > 0 ? FormattableString.Invariant($"{readings.Average:F2}{readings.Note}") : $"none{readings.Note}";
        }

        private string Label(string name)
        {
            bool isOnThreads = name.EndsWith("Job", StringComparison.Ordinal) || name.StartsWith("RenderLoop.", StringComparison.Ordinal);
            return isOnThreads ? $"{name}*" : name;
        }
    }
}
