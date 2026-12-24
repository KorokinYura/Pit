using System;
using System.Collections.Generic;
using System.Linq;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The markers of the drawing that a player with graphics jobs does on its worker threads, which the render thread's time
    /// leaves out. The profiler sums a marker over all threads, and one marker can lie inside another, so these are amounts of
    /// work: neither parts of the frame's time nor to be added up.
    /// </summary>
    public sealed class DrawingWork
    {
        private readonly string[] _markers = { "RenderLoop.DrawSRPBatcher", "RenderLoop.Draw", "ExecuteRenderQueueJob" };

        /// <summary>The markers' averages over the tick frames and over the others, for the printout.</summary>
        /// <param name="isTickFrame">Per measured frame, whether the simulation ticked in it.</param>
        /// <param name="markerMs">A measured frame's time of a marker; null when the profiler has no such marker.</param>
        public string Summary(IReadOnlyList<bool> isTickFrame, Func<int, string, double?> markerMs)
        {
            return $"drawing on the worker threads (each marker summed over all threads, not frame time; one can lie in another, so don't add them up): tick frames {Averages(isTickFrame, true, markerMs)}; other frames {Averages(isTickFrame, false, markerMs)}";
        }

        private string Averages(IReadOnlyList<bool> isTickFrame, bool isTick, Func<int, string, double?> markerMs)
        {
            var frames = Enumerable.Range(0, isTickFrame.Count).Where(frame => isTickFrame[frame] == isTick).ToList();
            return string.Join(", ", _markers.Select(marker =>
            {
                var readings = new MarkerReadings(frames.Select(frame => markerMs(frame, marker)));
                return readings.Known.Count > 0 ? FormattableString.Invariant($"{marker} {readings.Average:F2} ms ({readings.Known.Count} of {frames.Count} frames)") : $"{marker} none";
            }));
        }
    }
}
