using System;
using System.IO;
using VMDeck.Services;

namespace VMDeck.Tests
{
    internal static class GuestTests
    {
        internal static void Run()
        {
            const string memory = "\nMemTotal: 2097152 kB\nMemAvailable: 1048576 kB\n";
            var parser = new GuestMetrics();
            using (var reader = new StringReader("cpu 100 1 40 200 10 0 0 0 20 0" + memory +
                "cpu 120 1 50 260 20 0 0 0 30 0" + memory +
                "cpu 10 1 2 5 0 0 0 0" + memory))
            {
                var first = GuestSsh.ReadSampleAsync(reader, parser).GetAwaiter().GetResult();
                Check(first.Cpu == null && first.RamMiB == 1024 && first.RamPercent == 50);
                var next = GuestSsh.ReadSampleAsync(reader, parser).GetAwaiter().GetResult();
                Check(next.Cpu == 30);
                Check(GuestSsh.ReadSampleAsync(reader, parser).GetAwaiter().GetResult().Cpu == null);
            }

            Check(GuestSsh.ValidAlias("linux-test"));
            Check(!GuestSsh.ValidAlias("-oProxyCommand=bad") && !GuestSsh.ValidAlias("bad name"));
            var args = GuestSsh.Arguments("linux-test");
            Check(args.Contains("BatchMode=yes") && args.Contains("StrictHostKeyChecking=yes") &&
                args.Contains("PreferredAuthentications=publickey"));
            try
            {
                parser.Read("cpu 1 0 0 0 0 0 0 0", "MemTotal: 1024 kB", "MemAvailable: 2048 kB");
                throw new Exception("Expected invalid RAM counters.");
            }
            catch (InvalidDataException) { }
        }

        private static void Check(bool passed)
        {
            if (!passed)
                throw new Exception("Guest metrics test failed.");
        }
    }
}
