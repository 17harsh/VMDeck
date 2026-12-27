using System;
using System.Globalization;
using System.IO;

namespace VMDeck.Services
{
    internal sealed class GuestMetrics
    {
        private ulong[] previous;

        internal MetricPoint Read(string cpu, string total, string available)
        {
            var fields = cpu.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length < 9 || fields[0] != "cpu")
                throw new InvalidDataException("Invalid guest CPU counters.");

            var counters = new ulong[8];
            for (int i = 0; i < counters.Length; i++)
            {
                if (!ulong.TryParse(fields[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out counters[i]))
                    throw new InvalidDataException("Invalid guest CPU counters.");
            }

            var capacity = Memory(total, "MemTotal:");
            var free = Memory(available, "MemAvailable:");
            if (capacity == 0 || free > capacity)
                throw new InvalidDataException("Invalid guest RAM counters.");

            var point = new MetricPoint { TotalMiB = capacity / 1024.0, RamMiB = (capacity - free) / 1024.0 };
            if (previous != null)
            {
                // user and nice already include guest time. Count idle and I/O wait as idle.
                double elapsed = 0, busy = 0;
                for (int i = 0; i < counters.Length; i++)
                {
                    if (counters[i] < previous[i])
                    {
                        elapsed = 0;
                        break;
                    }
                    var delta = counters[i] - previous[i];
                    elapsed += delta;
                    if (i != 3 && i != 4)
                        busy += delta;
                }
                if (elapsed > 0)
                    point.Cpu = busy / elapsed * 100;
            }
            previous = counters;
            return point;
        }

        private static ulong Memory(string line, string key)
        {
            var fields = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            ulong value;
            if (fields.Length != 3 || fields[0] != key || fields[2] != "kB" ||
                !ulong.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out value))
                throw new InvalidDataException("Invalid guest memory data.");

            return value;
        }
    }
}
