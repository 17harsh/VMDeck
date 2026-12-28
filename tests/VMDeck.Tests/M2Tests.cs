using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using VMDeck.Services;
using VMDeck.ViewModels;

namespace VMDeck.Tests
{
    internal sealed class FakeVmrun : IVmrun
    {
        internal readonly HashSet<string> Running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal Task<HashSet<string>> NextList;
        internal TaskCompletionSource<string> Starting;
        internal int Starts;
        internal bool IgnoreStop;
        internal Exception StartError;

        public Task<HashSet<string>> ListAsync()
        {
            var result = NextList;
            NextList = null;
            return result ?? Task.FromResult(new HashSet<string>(Running, Running.Comparer));
        }

        public Task<string> StartAsync(string path)
        {
            Starts++;
            Running.Add(path);
            if (StartError != null)
                return Task.FromException<string>(StartError);
            return Starting.Task;
        }

        public Task<string> ShutdownAsync(string path)
        {
            if (!IgnoreStop)
                Running.Remove(path);
            return Task.FromResult("");
        }
    }

    internal static class M2Tests
    {
        internal static void Run()
        {
            var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var file = Path.Combine(folder, "settings.json");
                var path = Path.Combine(folder, "test.vmx");
                File.WriteAllLines(path, new[] { "memsize = \"2048\"", "numvcpus = \"2\"", "guestOS = \"ubuntu-64\"" });
                var config = VmConfiguration.Read(path);
                Check(config.Hardware.Contains("2 vCPU") && config.Hardware.Contains("MiB"));
                Check(config.Os == "Ubuntu (64-bit)" && config.AllocatedMiB == 2048);
                Check(VmConfiguration.Read(Path.Combine(folder, "missing.vmx")) == null);
                string warning;
                var settings = Settings.Load(file, out warning);
                Check(warning == null && settings.Vms.Count == 0);
                var vm = SavedVm.Create("Test", path);
                vm.SshAlias = "linux-test";
                settings.Vms.Add(vm);
                settings.Selected = path;
                settings.ShowLocations = true;
                settings.Compact = true;
                settings.Dark = true;
                settings.Topmost = true;
                settings.Save(file);
                vm.Name = "Renamed";
                settings.Save(file);
                var loaded = Settings.Load(file, out warning);
                Check(loaded.Selected == path && loaded.Vms[0].Name == "Renamed");
                Check(loaded.Vms[0].SshAlias == "linux-test");
                vm.SshAlias = null;
                Check(loaded.ShowLocations && loaded.Compact && loaded.Dark && loaded.Topmost);
                settings.Vms.Add(new SavedVm { Name = "Duplicate", Path = path.ToUpperInvariant() });
                settings.Save(file);
                Check(Settings.Load(file, out warning).Vms.Count == 0 && warning != null);
                File.WriteAllText(file, "{bad");
                Check(Settings.Load(file, out warning).Vms.Count == 0 && warning != null);
                CheckPower(vm).GetAwaiter().GetResult();
                CheckMessages(vm).GetAwaiter().GetResult();
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static async Task CheckPower(SavedVm vm)
        {
            var runner = new FakeVmrun();
            var first = new VmEntry(vm);
            var secondPath = Path.Combine(Path.GetDirectoryName(vm.Path), "second.vmx");
            File.WriteAllText(secondPath, "");
            var second = new VmEntry(SavedVm.Create("Second", secondPath));
            var entries = new[] { first, second };
            await VmEntry.RefreshAsync(runner, entries);
            Check(first.CanStart && second.CanStart);
            Check(first.Cpu == "—" && first.Ram == "—");

            var stale = new TaskCompletionSource<HashSet<string>>();
            runner.NextList = stale.Task;
            var refresh = VmEntry.RefreshAsync(runner, entries);
            runner.Starting = new TaskCompletionSource<string>();
            var start = Power(first, runner, true);
            Check(first.Status == "Starting" && !first.CanEdit && !first.CanShutdown);
            await Power(first, runner, true);
            Check(runner.Starts == 1);
            runner.Starting.SetResult("");
            await start;
            stale.SetResult(new HashSet<string>());
            await refresh;
            Check(first.CanShutdown && first.Message == null && second.CanStart);
            Check(first.Cpu == "Unavailable" && first.Ram == "Unavailable");

            runner.IgnoreStop = true;
            await Power(first, runner, false);
            Check(first.CanShutdown && first.Message.Contains("Timed out"));
            runner.IgnoreStop = false;
            await Power(first, runner, false);
            Check(first.CanStart && first.Status == "Stopped" && first.Message == null);
            runner.Running.Add(vm.Path);
            await Power(first, runner, true);
            Check(first.CanShutdown && runner.Starts == 1);
            runner.NextList = Task.FromException<HashSet<string>>(new IOException("Failed list"));
            await VmEntry.RefreshAsync(runner, entries);
            Check(first.Status == "Unknown" && !first.CanStart && !first.CanShutdown);
            runner.Running.Clear();
            await VmEntry.RefreshAsync(runner, entries);
            Check(first.CanStart && first.Message == null);
        }

        private static async Task CheckMessages(SavedVm saved)
        {
            var now = new DateTime(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc);
            var vm = new VmEntry(saved, utcNow: () => now);
            var runner = new FakeVmrun { IgnoreStop = true };
            runner.Running.Add(saved.Path);
            await VmEntry.RefreshAsync(runner, new[] { vm });
            await Power(vm, runner, false);
            Check(vm.Message.Contains("Timed out"));
            now = now.AddSeconds(4);
            await VmEntry.RefreshAsync(runner, new[] { vm });
            Check(vm.Message.Contains("Timed out"));
            now = now.AddSeconds(4);
            await VmEntry.RefreshAsync(runner, new[] { vm });
            Check(vm.IsRunning && vm.Message == null);

            await Power(vm, runner, false);
            Check(vm.Message != null);
            runner.Running.Clear();
            await VmEntry.RefreshAsync(runner, new[] { vm });
            Check(vm.Status == "Stopped" && vm.Message == null);

            runner.NextList = Task.FromException<HashSet<string>>(new IOException("Connection lost"));
            await VmEntry.RefreshAsync(runner, new[] { vm });
            Check(vm.Status == "Unknown" && vm.Message.Contains("Connection lost"));
            now = now.AddMinutes(1);
            runner.NextList = Task.FromException<HashSet<string>>(new IOException("Still unavailable"));
            await VmEntry.RefreshAsync(runner, new[] { vm });
            Check(vm.Status == "Unknown" && vm.Message.Contains("Still unavailable"));
            await VmEntry.RefreshAsync(runner, new[] { vm });
            Check(vm.Status == "Stopped" && vm.Message == null);

            // A command can report an error after the VM has already reached its target state.
            runner.StartError = new TimeoutException("Command timed out after starting");
            await Power(vm, runner, true);
            Check(vm.IsRunning && vm.Message == null);
        }

        private static Task Power(VmEntry vm, FakeVmrun runner, bool start)
        {
            return vm.PowerAsync(runner, start, CancellationToken.None, TimeSpan.Zero, TimeSpan.Zero);
        }

        private static void Check(bool passed)
        {
            if (!passed)
                throw new Exception("M2 test failed.");
        }
    }
}
