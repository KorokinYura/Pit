using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Pit.ForeignLoad
{
    /// <summary>
    /// Reads the load of a 64-bit Windows. The processes come from one system call, which also tells the times of those an
    /// ordinary user may not open and costs far less than the performance counters; the graphics card's use from the counter
    /// behind the Task Manager's column, by its English name, since the names follow the language of Windows.
    /// </summary>
    public sealed class WindowsLoad : ILoadReader
    {
        private const int SystemProcessInformation = 5;
        private const uint InfoLengthMismatch = 0xC0000004;
        private const string GpuCounter = @"\GPU Engine(*)\Utilization Percentage";
        private const uint PdhMoreData = 0x800007D2;
        private const uint PdhFormatDouble = 0x200;
        private const int MostGpuSize = 1 << 26;
        // A PDH_FMT_COUNTERVALUE_ITEM_W: the name's address, the status, the value.
        private const int CounterItemSize = 24;
        private const int CounterStatusOffset = 8;
        private const int CounterValueOffset = 16;

        // Of SYSTEM_PROCESS_INFORMATION.
        private const int CreateTimeOffset = 32;
        private const int UserTimeOffset = 40;
        private const int KernelTimeOffset = 48;
        private const int NameLengthOffset = 56;
        private const int NameOffset = 64;
        private const int IdOffset = 80;
        private const int ParentIdOffset = 88;

        // pid_1234_luid_0x00000000_0x0000E3A1_phys_0_eng_3_engtype_3D
        private static readonly Regex InstanceName = new Regex(@"^pid_(\d+)_(.+)$", RegexOptions.CultureInvariant);

        private readonly IntPtr _gpuQuery;
        private readonly IntPtr _gpuCounter;
        private readonly bool _hasGpu;
        private IntPtr _processes;
        private int _processesSize = 1 << 20;
        private IntPtr _gpu;
        private int _gpuSize = 1 << 18;

        public WindowsLoad()
        {
            if (IntPtr.Size != 8)
            {
                throw new PlatformNotSupportedException("The foreign load is read only in a 64-bit PowerShell.");
            }

            _processes = Marshal.AllocHGlobal(_processesSize);
            _gpu = Marshal.AllocHGlobal(_gpuSize);
            _hasGpu = PdhOpenQuery(null, IntPtr.Zero, out _gpuQuery) == 0
                && PdhAddEnglishCounter(_gpuQuery, GpuCounter, IntPtr.Zero, out _gpuCounter) == 0;
        }

        public LoadReading Read()
        {
            var reading = new LoadReading { Time = DateTime.UtcNow, Processes = ReadProcesses() };
            long idle;
            long kernel;
            long user;
            if (!GetSystemTimes(out idle, out kernel, out user))
            {
                throw new Win32Exception();
            }

            // The slow one, last: the times above are compared with each other.
            reading.IdleTicks = idle;
            reading.Gpu = _hasGpu ? ReadGpu() : null;
            return reading;
        }

        public void Dispose()
        {
            Marshal.FreeHGlobal(_processes);
            Marshal.FreeHGlobal(_gpu);
            if (_gpuQuery != IntPtr.Zero)
            {
                PdhCloseQuery(_gpuQuery);
            }
        }

        private List<ProcessTime> ReadProcesses()
        {
            int needed;
            uint status = NtQuerySystemInformation(SystemProcessInformation, _processes, _processesSize, out needed);
            while (status == InfoLengthMismatch)
            {
                _processesSize = Math.Max(needed, _processesSize) * 2;
                Marshal.FreeHGlobal(_processes);
                _processes = Marshal.AllocHGlobal(_processesSize);
                status = NtQuerySystemInformation(SystemProcessInformation, _processes, _processesSize, out needed);
            }

            if (status != 0)
            {
                throw new InvalidOperationException("NtQuerySystemInformation returned 0x" + status.ToString("X8"));
            }

            var processes = new List<ProcessTime>();
            var entry = _processes;
            while (true)
            {
                int id = (int)Marshal.ReadInt64(entry, IdOffset);
                // 0 is the idle process, whose time is no work.
                if (id != 0)
                {
                    processes.Add(new ProcessTime
                    {
                        Id = id,
                        ParentId = (int)Marshal.ReadInt64(entry, ParentIdOffset),
                        Name = ReadName(entry),
                        CreateTicks = Marshal.ReadInt64(entry, CreateTimeOffset),
                        CpuTicks = Marshal.ReadInt64(entry, UserTimeOffset) + Marshal.ReadInt64(entry, KernelTimeOffset),
                    });
                }

                int next = Marshal.ReadInt32(entry);
                if (next == 0)
                {
                    return processes;
                }

                entry = IntPtr.Add(entry, next);
            }
        }

        private string ReadName(IntPtr entry)
        {
            var name = Marshal.ReadIntPtr(entry, NameOffset);
            return name == IntPtr.Zero ? "unnamed" : Marshal.PtrToStringUni(name, Marshal.ReadInt16(entry, NameLengthOffset) / 2);
        }

        /// <summary>Null as long as the counter has no values: it needs two readings.</summary>
        private List<GpuUse> ReadGpu()
        {
            if (PdhCollectQueryData(_gpuQuery) != 0)
            {
                return null;
            }

            int count;
            int size = _gpuSize;
            uint status = PdhGetFormattedCounterArray(_gpuCounter, PdhFormatDouble, ref size, out count, _gpu);
            // The size it returns is no use for a new buffer, says its page.
            while (status == PdhMoreData && _gpuSize < MostGpuSize)
            {
                _gpuSize *= 2;
                Marshal.FreeHGlobal(_gpu);
                _gpu = Marshal.AllocHGlobal(_gpuSize);
                size = _gpuSize;
                status = PdhGetFormattedCounterArray(_gpuCounter, PdhFormatDouble, ref size, out count, _gpu);
            }

            if (status != 0)
            {
                return null;
            }

            var uses = new List<GpuUse>();
            for (int i = 0; i < count; i++)
            {
                var item = IntPtr.Add(_gpu, i * CounterItemSize);
                double percent = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, CounterValueOffset));
                // 0 and 1 are the statuses of a valid value.
                if ((uint)Marshal.ReadInt32(item, CounterStatusOffset) > 1 || percent <= 0)
                {
                    continue;
                }

                var instance = InstanceName.Match(Marshal.PtrToStringUni(Marshal.ReadIntPtr(item)));
                if (instance.Success)
                {
                    int id = int.Parse(instance.Groups[1].Value, CultureInfo.InvariantCulture);
                    uses.Add(new GpuUse { ProcessId = id, Engine = instance.Groups[2].Value, Percent = percent });
                }
            }

            return uses;
        }

        [DllImport("ntdll.dll")]
        private static extern uint NtQuerySystemInformation(int kind, IntPtr buffer, int size, out int needed);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhOpenQueryW")]
        private static extern uint PdhOpenQuery(string source, IntPtr userData, out IntPtr query);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhAddEnglishCounterW")]
        private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);

        [DllImport("pdh.dll")]
        private static extern uint PdhCollectQueryData(IntPtr query);

        [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")]
        private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref int size, out int count, IntPtr items);

        [DllImport("pdh.dll")]
        private static extern uint PdhCloseQuery(IntPtr query);
    }
}
