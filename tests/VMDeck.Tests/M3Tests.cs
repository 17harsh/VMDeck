using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using VMDeck.Services;

namespace VMDeck.Tests
{
    internal static class M3Tests
    {
        private const string Path = @"C:\Test VMs\Test.vmx";
        private const string Header = "2026-12-27T08:40:24.428Z -INFO vmware-vmx.exe 123 [ws@4413 threadName=\"vmx\"] Log for VMware Workstation pid=123 version=25.0.1";
        private const string Config = "2026-12-27T08:40:24.647Z -INFO vmware-vmx.exe 123 [ws@4413 threadName=\"vmx\"] Config file: " + Path;

        internal static void Run()
        {
            int id;
            DateTime logged;
            using (var log = new StringReader(Header + "\r\n" + Config))
                Check(VmProcess.TryIdentify(log, Path.ToUpperInvariant(), out id, out logged));

            Check(id == 123 && logged.Kind == DateTimeKind.Utc);
            Check(VmProcess.Matches("vmware-vmx", logged.AddSeconds(-1), logged));
            Check(!VmProcess.Matches("other", logged, logged));
            Check(!VmProcess.Matches("vmware-vmx", logged.AddSeconds(1), logged));
            Check(!VmProcess.Matches("vmware-vmx", logged.AddMinutes(-1), logged));
            Reject(Header);
            Reject(Config);
            Reject(Header + "\n" + Header + "\n" + Config);
            Reject(Header + "\n" + Config.Replace("123", "456"));
            Reject(Header + "\n" + Config.Replace("Test.vmx", "Other.vmx"));
            Reject(Header + "\n" + Config + "\n" + Config.Replace("Test.vmx", "Other.vmx"));
            Reject(Header.Replace("pid=123", "pid=456") + "\n" + Config);
            Check(VmProcess.Read(System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                Guid.NewGuid().ToString("N"), "missing.vmx")) == null);

            var memory = new MetricPoint { RamMiB = 1024, TotalMiB = 8192 };
            Check(memory.RamPercent == 12.5 && new MetricPoint().RamPercent == null);
            memory.TotalMiB = 2048;
            Check(memory.RamPercent == 50);
            var host = new HostMetrics();
            var initial = host.Read().Single();
            Check(initial.Cpu == null && initial.TotalMiB > 0 && initial.RamMiB >= 0 &&
                initial.RamMiB <= initial.TotalMiB);
            var history = new MetricHistory();
            var other = new MetricHistory();
            var first = history.Add(Sample(1, 1), 4);
            Check(first.Cpu == null && first.RamMiB == 64 && first.Uptime == TimeSpan.FromSeconds(1));
            Check(history.Add(Sample(3, 2), 4).Cpu == 12.5);
            Check(history.Add(null, 4).RamMiB == null);
            Check(history.Add(Sample(5, 3), 4).Cpu == null);
            Check(history.Add(Sample(6, 2), 4).Cpu == null);
            Check(history.Add(Sample(7, 12), 4).Cpu == null);
            Check(other.Add(Sample(2, 1), 4).Cpu == null);
            Check(history.Add(Sample(8, 1, 2), 4).Cpu == null && history.Points.Count() == 1);
            var reused = Sample(9, 2, 2);
            reused.StartedUtc = reused.StartedUtc.AddMinutes(1);
            Check(history.Add(reused, 4).Cpu == null && history.Points.Count() == 1);
            for (int i = 0; i < 65; i++)
                history.Add(Sample(i, i), 4);

            Check(history.Points.Count() == 60 && history.Points.First().Uptime == TimeSpan.FromSeconds(5));
            Check(other.Points.Count() == 1);
        }

        private static ProcessSample Sample(int seconds, int cpu, int id = 1)
        {
            return new ProcessSample
            {
                Id = id,
                StartedUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Timestamp = seconds * Stopwatch.Frequency,
                ProcessorTime = TimeSpan.FromSeconds(cpu),
                WorkingSet = 64 * 1048576,
                Uptime = TimeSpan.FromSeconds(seconds)
            };
        }

        private static void Reject(string text)
        {
            int id;
            DateTime logged;
            using (var log = new StringReader(text))
                Check(!VmProcess.TryIdentify(log, Path, out id, out logged));
        }

        private static void Check(bool passed)
        {
            if (!passed)
                throw new Exception("M3 test failed.");
        }
    }
}
