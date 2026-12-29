using System;
using System.Diagnostics;
using System.Threading;

namespace Pit.ForeignLoad
{
    public interface ILoadReader : IDisposable
    {
        LoadReading Read();
    }

    /// <summary>Reads the load once a period on a thread of its own, while the script waits for Unity.</summary>
    public sealed class LoadSampler
    {
        private readonly ILoadReader _reader;
        private readonly int _periodMs;
        private readonly ManualResetEvent _stop = new ManualResetEvent(false);
        private readonly Thread _thread;
        private volatile string _error;
        private int _readings;
        private double _readMs;

        public LoadSampler(ILoadReader reader, int scriptId, int processors, int periodMs)
        {
            _reader = reader;
            _periodMs = periodMs;
            Record = new LoadRecord(scriptId, processors);
            _thread = new Thread(Run) { IsBackground = true, Name = "Foreign load" };
        }

        /// <summary>To be read once stopped.</summary>
        public LoadRecord Record { get; private set; }

        /// <summary>Why it ended early; null when it did not.</summary>
        public string Error
        {
            get { return _error; }
        }

        /// <summary>What one reading took on average.</summary>
        public double ReadMs
        {
            get { return _readings > 0 ? _readMs / _readings : 0; }
        }

        public void Start()
        {
            _thread.Start();
        }

        public void Stop()
        {
            _stop.Set();
            _thread.Join();
        }

        private void Run()
        {
            // An exception that leaves a thread ends the whole script.
            try
            {
                using (_reader)
                {
                    int waitMs;
                    do
                    {
                        long start = Stopwatch.GetTimestamp();
                        Record.Add(_reader.Read());
                        double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                        _readMs += ms;
                        _readings++;
                        waitMs = Math.Max(0, _periodMs - (int)ms);
                    }
                    while (!_stop.WaitOne(waitMs));

                    // The time since the last reading, up to the stop.
                    Record.Add(_reader.Read());
                }
            }
            catch (Exception exception)
            {
                _error = exception.Message;
            }
        }
    }
}
