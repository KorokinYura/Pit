using System.Collections.Generic;
using System.Linq;

namespace Pit.Tests.Performance
{
    /// <summary>Words for what <see cref="Support.SimTestWorld.TickBySystem"/> collected.</summary>
    internal readonly struct SystemTimes
    {
        /// <summary>The ten systems that took the most, in milliseconds a tick.</summary>
        public string Slowest(IDictionary<string, double> msBySystem, int ticks)
        {
            const int shown = 10;
            return string.Join(", ", msBySystem.OrderByDescending(entry => entry.Value).Take(shown)
                .Select(entry => $"{entry.Key.Split('.').Last()} {entry.Value / ticks:F3}"));
        }
    }
}
