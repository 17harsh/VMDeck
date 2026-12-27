using System;
using System.Runtime.InteropServices;

namespace VMDeck.Services
{
    internal sealed class HostMetrics
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            internal uint Length, Load;
            internal ulong Total, Available, TotalPage, AvailablePage, TotalVirtual, AvailableVirtual, Extended;
        }

        [DllImport("kernel32.dll")]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        [DllImport("kernel32.dll")]
        private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

        private ulong previousIdle;
        private ulong previousTotal;
        private readonly MetricHistory history = new MetricHistory();

        internal MetricPoint[] Read()
        {
            var point = new MetricPoint();
            ulong idle, kernel, user;
            if (GetSystemTimes(out idle, out kernel, out user))
            {
                // Windows includes idle time in kernel time.
                ulong total = kernel + user;
                if (previousTotal != 0 && total > previousTotal && idle >= previousIdle &&
                    idle - previousIdle <= total - previousTotal)
                    point.Cpu = 100 * (1 - (idle - previousIdle) / (double)(total - previousTotal));

                previousIdle = idle;
                previousTotal = total;
            }
            else
                previousTotal = 0;

            var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            if (GlobalMemoryStatusEx(ref memory) && memory.Total > 0 && memory.Available <= memory.Total)
            {
                point.TotalMiB = memory.Total / 1048576.0;
                point.RamMiB = (memory.Total - memory.Available) / 1048576.0;
            }

            history.Append(point);
            return history.Snapshot();
        }
    }
}
