using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using VMDeck.Services;
using VMDeck.ViewModels;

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
            CheckRetry();
        }

        private static void CheckRetry()
        {
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var path = Path.GetTempFileName();
            VmEntry vm = null;
            try
            {
                var attempts = new System.Collections.Concurrent.ConcurrentQueue<IProgress<MetricPoint>>();
                int canceled = 0;
                vm = new VmEntry(new SavedVm { Name = "Test", Path = path, SshAlias = "test" },
                    (alias, readings, token) =>
                    {
                        var finished = new TaskCompletionSource<bool>();
                        token.Register(() => { Interlocked.Increment(ref canceled); finished.TrySetResult(true); });
                        attempts.Enqueue(readings);
                        readings.Report(null);
                        return finished.Task;
                    });
                Check(!vm.CanRetryGuest);
                var runner = new FakeVmrun();
                runner.Running.Add(path);
                VmEntry.RefreshAsync(runner, new[] { vm }).GetAwaiter().GetResult();
                PumpUntil(() => vm.CanRetryGuest);
                IProgress<MetricPoint> first;
                Check(attempts.TryDequeue(out first));
                Check(vm.GuestMessage == "Guest connection unavailable" && vm.IsRunning);
                vm.RetryGuest();
                Check(!vm.CanRetryGuest && canceled == 1);
                PumpUntil(() => vm.CanRetryGuest);
                IProgress<MetricPoint> second;
                Check(attempts.TryDequeue(out second));
                second.Report(new MetricPoint { Cpu = 25 });
                PumpUntil(() => vm.GuestMessage == null);
                first.Report(null); // Late results from the canceled session must be ignored.
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
                Check(!vm.CanRetryGuest && vm.GuestCpu == "25.0%" && vm.IsRunning);
                runner.Running.Clear();
                VmEntry.RefreshAsync(runner, new[] { vm }).GetAwaiter().GetResult();
                Check(!vm.CanRetryGuest && vm.GuestMessage == null && canceled == 2);
            }
            finally
            {
                vm?.StopGuest();
                File.Delete(path);
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }

        private static void PumpUntil(Func<bool> ready)
        {
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (!ready() && DateTime.UtcNow < deadline)
            {
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
                Thread.Sleep(10);
            }
            Check(ready());
        }

        private static void Check(bool passed)
        {
            if (!passed)
                throw new Exception("Guest metrics test failed.");
        }
    }
}
