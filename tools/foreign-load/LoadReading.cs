using System;
using System.Collections.Generic;

namespace Pit.ForeignLoad
{
    /// <summary>What a process has used of the processors since it started.</summary>
    public struct ProcessTime
    {
        public int Id;
        /// <summary>The process that started it; it may have ended, and its id may be another's by now.</summary>
        public int ParentId;
        public string Name;
        public long CreateTicks;
        public long CpuTicks;
    }

    /// <summary>What a process used of one engine of a graphics card since the reading before.</summary>
    public struct GpuUse
    {
        public int ProcessId;
        public string Engine;
        public double Percent;
    }

    /// <summary>The PC's load at one moment, in ticks of 100 ns.</summary>
    public sealed class LoadReading
    {
        public DateTime Time;
        /// <summary>The time all processors together have idled since the PC started.</summary>
        public long IdleTicks;
        public List<ProcessTime> Processes;
        /// <summary>Null when the PC has no such counter.</summary>
        public List<GpuUse> Gpu;
    }
}
