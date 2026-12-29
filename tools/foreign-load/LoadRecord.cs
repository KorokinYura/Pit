using System;
using System.Collections.Generic;

namespace Pit.ForeignLoad
{
    /// <summary>A stretch of time, in UTC.</summary>
    public struct Stretch
    {
        public readonly DateTime From;
        public readonly DateTime To;

        public Stretch(DateTime from, DateTime to)
        {
            From = from;
            To = to;
        }
    }

    /// <summary>What the foreign processes of one name took, in percent of all processors and of a graphics card's engine.</summary>
    public sealed class Culprit
    {
        public string Name;
        public double Cpu;
        public double Gpu;
    }

    /// <summary>The foreign load between two readings.</summary>
    public sealed class LoadSample
    {
        public Stretch Time;
        public double Cpu;
        /// <summary>Not a number when the PC has no counter for it.</summary>
        public double Gpu;
        public List<Culprit> Culprits;
    }

    /// <summary>The foreign load over some measured time, in percent; not a number where it is unknown.</summary>
    public sealed class LoadSummary
    {
        /// <summary>How much of the time was read.</summary>
        public double Seconds;
        public double CpuAverage = double.NaN;
        public double CpuPeak = double.NaN;
        public double GpuAverage = double.NaN;
        public double GpuPeak = double.NaN;
        /// <summary>The heaviest names, three at most, the heaviest first.</summary>
        public List<Culprit> Culprits = new List<Culprit>();

        public bool IsKnown
        {
            get { return Seconds > 0; }
        }
    }

    /// <summary>
    /// The load that foreign processes put on the PC: all but the script and whatever it started, directly or not. So another
    /// Unity, of an open editor or of another clone, is foreign. The processors' part is all that was not idle less the own
    /// processes' time, so it also holds what no process of a reading shows (<see cref="Unattributed"/>).
    /// </summary>
    public sealed class LoadRecord
    {
        /// <summary>The culprit for interrupts and for processes that came and went between two readings.</summary>
        public const string Unattributed = "unattributed";

        private const int MostCulprits = 3;

        private readonly int _script;
        private readonly int _processors;
        private readonly List<LoadSample> _samples = new List<LoadSample>();
        // The creation time by the id, of all ever seen: a child may outlive its parent.
        private readonly Dictionary<int, long> _own = new Dictionary<int, long>();
        private LoadReading _last;

        public LoadRecord(int scriptId, int processors)
        {
            _script = scriptId;
            _processors = processors;
        }

        public List<LoadSample> Samples
        {
            get { return _samples; }
        }

        public void Add(LoadReading reading)
        {
            FindOwn(reading.Processes);
            if (_last != null && reading.Time > _last.Time)
            {
                _samples.Add(Compare(_last, reading));
            }

            _last = reading;
        }

        /// <summary>The load over the stretches; a sample counts by the part of it that lies in them.</summary>
        public LoadSummary Over(IEnumerable<Stretch> stretches)
        {
            var apart = Merge(stretches);
            var summary = new LoadSummary();
            var culprits = new Dictionary<string, Culprit>();
            double cpu = 0;
            double gpu = 0;
            double gpuSeconds = 0;
            foreach (var sample in _samples)
            {
                double seconds = 0;
                foreach (var stretch in apart)
                {
                    seconds += Overlap(sample.Time, stretch);
                }

                if (seconds <= 0)
                {
                    continue;
                }

                summary.Seconds += seconds;
                cpu += sample.Cpu * seconds;
                summary.CpuPeak = Larger(summary.CpuPeak, sample.Cpu);
                if (!double.IsNaN(sample.Gpu))
                {
                    gpuSeconds += seconds;
                    gpu += sample.Gpu * seconds;
                    summary.GpuPeak = Larger(summary.GpuPeak, sample.Gpu);
                }

                foreach (var culprit in sample.Culprits)
                {
                    var sum = Of(culprits, culprit.Name);
                    sum.Cpu += culprit.Cpu * seconds;
                    sum.Gpu += culprit.Gpu * seconds;
                }
            }

            if (!summary.IsKnown)
            {
                return summary;
            }

            summary.CpuAverage = cpu / summary.Seconds;
            summary.GpuAverage = gpuSeconds > 0 ? gpu / gpuSeconds : double.NaN;
            foreach (var culprit in culprits.Values)
            {
                culprit.Cpu /= summary.Seconds;
                culprit.Gpu = gpuSeconds > 0 ? culprit.Gpu / gpuSeconds : 0;
            }

            summary.Culprits = Heaviest(culprits.Values, MostCulprits);
            return summary;
        }

        /// <summary>The same time in stretches that don't overlap.</summary>
        private List<Stretch> Merge(IEnumerable<Stretch> stretches)
        {
            var sorted = new List<Stretch>(stretches);
            sorted.Sort((left, right) => left.From.CompareTo(right.From));
            var apart = new List<Stretch>();
            foreach (var stretch in sorted)
            {
                int last = apart.Count - 1;
                if (last < 0 || stretch.From > apart[last].To)
                {
                    apart.Add(stretch);
                }
                else if (stretch.To > apart[last].To)
                {
                    apart[last] = new Stretch(apart[last].From, stretch.To);
                }
            }

            return apart;
        }

        private void FindOwn(List<ProcessTime> processes)
        {
            var created = new Dictionary<int, long>();
            foreach (var process in processes)
            {
                created[process.Id] = process.CreateTicks;
            }

            bool isFound = true;
            // A child may stand before its parent.
            while (isFound)
            {
                isFound = false;
                foreach (var process in processes)
                {
                    if (!IsOwn(process) && (process.Id == _script || IsChildOfOwn(process, created)))
                    {
                        _own[process.Id] = process.CreateTicks;
                        isFound = true;
                    }
                }
            }
        }

        private bool IsOwn(ProcessTime process)
        {
            long created;
            return _own.TryGetValue(process.Id, out created) && created == process.CreateTicks;
        }

        private bool IsChildOfOwn(ProcessTime process, Dictionary<int, long> living)
        {
            long created;
            if (!_own.TryGetValue(process.ParentId, out created) || created > process.CreateTicks)
            {
                return false;
            }

            // The id of an own process that ended may be a foreign one's by now.
            long parent;
            return !living.TryGetValue(process.ParentId, out parent) || parent == created;
        }

        private bool IsLiving(ProcessTime process, Dictionary<int, long> living)
        {
            long created;
            return living.TryGetValue(process.Id, out created) && created == process.CreateTicks;
        }

        private LoadSample Compare(LoadReading before, LoadReading after)
        {
            var earlier = new Dictionary<int, ProcessTime>();
            foreach (var process in before.Processes)
            {
                earlier[process.Id] = process;
            }

            double all = (double)(after.Time - before.Time).Ticks * _processors;
            double busy = all - (after.IdleTicks - before.IdleTicks);
            double attributed = 0;
            var living = new Dictionary<int, long>();
            var foreign = new Dictionary<int, string>();
            var culprits = new Dictionary<string, Culprit>();
            foreach (var process in after.Processes)
            {
                living[process.Id] = process.CreateTicks;
                ProcessTime past;
                bool isKnown = earlier.TryGetValue(process.Id, out past) && past.CreateTicks == process.CreateTicks;
                long used = process.CpuTicks - (isKnown ? past.CpuTicks : 0);
                if (IsOwn(process))
                {
                    busy -= used;
                    continue;
                }

                foreign[process.Id] = process.Name;
                if (used > 0)
                {
                    Of(culprits, process.Name).Cpu += used * 100.0 / all;
                    attributed += used;
                }
            }

            // What an own process used last before it ended is unknown, and would pass for foreign.
            bool hasOwnEnded = before.Processes.Exists(process => IsOwn(process) && !IsLiving(process, living));
            if (hasOwnEnded)
            {
                busy = attributed;
            }
            else if (busy > attributed)
            {
                Of(culprits, Unattributed).Cpu = (busy - attributed) * 100.0 / all;
            }

            return new LoadSample
            {
                Time = new Stretch(before.Time, after.Time),
                Cpu = Math.Max(0, busy * 100.0 / all),
                Gpu = AddGpu(after.Gpu, foreign, culprits),
                Culprits = Heaviest(culprits.Values, culprits.Count),
            };
        }

        /// <summary>Adds the graphics card's use to the culprits; returns the foreign share of the engine that has the largest.</summary>
        private double AddGpu(List<GpuUse> uses, Dictionary<int, string> foreign, Dictionary<string, Culprit> culprits)
        {
            if (uses == null)
            {
                return double.NaN;
            }

            var engines = new Dictionary<string, double>();
            var byName = new Dictionary<string, Dictionary<string, double>>();
            foreach (var use in uses)
            {
                string name;
                bool isKnown = foreign.TryGetValue(use.ProcessId, out name);
                if (use.Percent <= 0 || (!isKnown && _own.ContainsKey(use.ProcessId)))
                {
                    continue;
                }

                if (!isKnown)
                {
                    name = "process " + use.ProcessId;
                }

                Dictionary<string, double> own;
                if (!byName.TryGetValue(name, out own))
                {
                    own = new Dictionary<string, double>();
                    byName[name] = own;
                }

                AddTo(engines, use);
                AddTo(own, use);
            }

            foreach (var pair in byName)
            {
                Of(culprits, pair.Key).Gpu = Most(pair.Value);
            }

            return Most(engines);
        }

        private void AddTo(Dictionary<string, double> engines, GpuUse use)
        {
            double sum;
            engines.TryGetValue(use.Engine, out sum);
            engines[use.Engine] = sum + use.Percent;
        }

        private double Most(Dictionary<string, double> engines)
        {
            double most = 0;
            foreach (double percent in engines.Values)
            {
                most = Math.Max(most, percent);
            }

            return most;
        }

        private Culprit Of(Dictionary<string, Culprit> culprits, string name)
        {
            Culprit culprit;
            if (!culprits.TryGetValue(name, out culprit))
            {
                culprit = new Culprit { Name = name };
                culprits[name] = culprit;
            }

            return culprit;
        }

        private List<Culprit> Heaviest(IEnumerable<Culprit> culprits, int most)
        {
            var sorted = new List<Culprit>(culprits);
            sorted.Sort((left, right) => Math.Max(right.Cpu, right.Gpu).CompareTo(Math.Max(left.Cpu, left.Gpu)));
            return sorted.GetRange(0, Math.Min(most, sorted.Count));
        }

        private double Overlap(Stretch sample, Stretch stretch)
        {
            var from = sample.From > stretch.From ? sample.From : stretch.From;
            var to = sample.To < stretch.To ? sample.To : stretch.To;
            return Math.Max(0, (to - from).TotalSeconds);
        }

        private double Larger(double most, double value)
        {
            return double.IsNaN(most) ? value : Math.Max(most, value);
        }
    }
}
