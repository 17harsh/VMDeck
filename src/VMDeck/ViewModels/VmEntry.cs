using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using VMDeck.Services;

namespace VMDeck.ViewModels
{
    internal sealed class VmEntry : INotifyPropertyChanged
    {
        private int revision;
        private bool busy;

        public string Name { get; private set; }
        public string Path { get; }
        public string Status { get; private set; } = "Unknown";
        public string Message { get; private set; }
        public bool CanStart => !busy && Status == "Stopped";
        public bool CanShutdown => !busy && Status == "Running";
        public bool CanEdit => !busy;

        public event PropertyChangedEventHandler PropertyChanged;

        internal VmEntry(SavedVm vm)
        {
            Name = vm.Name;
            Path = vm.Path;
        }

        internal void Rename(string name)
        {
            Name = name;
            Notify();
        }

        private void Notify()
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        }

        private void Update(HashSet<string> running, string message)
        {
            Status = running == null ? "Unknown" : running.Contains(Path) ? "Running" : "Stopped";
            Message = message;
            Notify();
        }

        internal static async Task RefreshAsync(IVmrun runner, IEnumerable<VmEntry> entries)
        {
            var pending = new Dictionary<VmEntry, int>();
            foreach (var entry in entries)
            {
                if (!entry.busy)
                    pending.Add(entry, entry.revision);
            }

            if (pending.Count == 0)
                return;

            HashSet<string> running = null;
            string error = null;
            try
            {
                running = await runner.ListAsync();
            }
            catch (Exception ex)
            {
                error = "Status unavailable. " + ex.Message;
            }

            foreach (var pair in pending)
            {
                var entry = pair.Key;
                if (entry.revision != pair.Value)
                    continue;

                if (!File.Exists(entry.Path))
                    entry.Update(null, "VM file unavailable. Check its path.");
                else
                    entry.Update(running, error ?? (entry.Status == "Unknown" ? null : entry.Message));
            }
        }

        internal async Task PowerAsync(IVmrun runner, bool start, CancellationToken closing,
            TimeSpan timeout, TimeSpan interval)
        {
            if (start ? !CanStart : !CanShutdown)
                return;

            busy = true;
            revision++;
            Status = start ? "Starting" : "Shutting down";
            Message = null;
            Notify();

            try
            {
                var running = await runner.ListAsync();
                if (closing.IsCancellationRequested)
                    return;

                if (!File.Exists(Path))
                {
                    Update(null, "VM file unavailable. Check its path.");
                    return;
                }

                if (running.Contains(Path) == start)
                {
                    Update(running, "Already in the requested state.");
                    return;
                }

                string error = null;
                try
                {
                    if (start)
                        await runner.StartAsync(Path);
                    else
                        await runner.ShutdownAsync(Path);
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }

                var clock = Stopwatch.StartNew();
                while (!closing.IsCancellationRequested)
                {
                    running = await runner.ListAsync();
                    if (running.Contains(Path) == start)
                    {
                        Update(running, error ?? (start ? "Start confirmed." : "Shutdown confirmed."));
                        return;
                    }

                    if (clock.Elapsed >= timeout)
                    {
                        Update(running, error ?? "Timed out waiting for the requested state.");
                        return;
                    }

                    await Task.Delay(interval, closing);
                }
            }
            catch (Exception ex)
            {
                if (!closing.IsCancellationRequested)
                    Update(null, "Status unavailable. " + ex.Message);
            }
            finally
            {
                busy = false;
                Notify();
            }
        }
    }
}
