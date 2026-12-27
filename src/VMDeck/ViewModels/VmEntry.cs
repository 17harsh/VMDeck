using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Threading;
using System.Threading.Tasks;
using VMDeck.Services;

namespace VMDeck.ViewModels
{
    internal sealed class VmEntry : INotifyPropertyChanged
    {
        private int revision;
        private bool busy;
        private readonly MetricHistory history = new MetricHistory();
        private MetricPoint latest;

        internal IEnumerable<MetricPoint> History => history.Points;
        public string Metrics
        {
            get
            {
                if (Status != "Running")
                    return null;
                if (latest == null || !latest.RamMiB.HasValue)
                    return "Host metrics unavailable";

                var cpu = latest.Cpu.HasValue ? latest.Cpu.Value.ToString("F1") + "%" : "unavailable";
                return $"Host CPU {cpu}    Host RAM {latest.RamMiB:F0} MiB";
            }
        }

        public string Uptime => latest?.Uptime == null ? null :
            $"Uptime estimate {latest.Uptime.Value:dd\\:hh\\:mm\\:ss} (days:hours:minutes:seconds)";

        private double RamMaximum => Math.Max(1, Math.Ceiling(History.Max(p => p.RamMiB) ?? 0));
        public string RamScale => $"Host RAM · 0–{RamMaximum:F0} MiB";
        public Geometry CpuGraph => Graph(p => p.Cpu, 100);
        public Geometry RamGraph => Graph(p => p.RamMiB, RamMaximum);

        private Geometry Graph(Func<MetricPoint, double?> read, double maximum)
        {
            var graph = new StreamGeometry();
            using (var pencil = graph.Open())
            {
                double x = 299 - (History.Count() - 1) * 5;
                bool connected = false;
                foreach (var sample in History)
                {
                    var value = read(sample);
                    if (value.HasValue)
                    {
                        var point = new Point(x, 39 - 38 * value.Value / maximum);
                        if (!connected)
                        {
                            pencil.BeginFigure(point, false, false);
                            pencil.LineTo(new Point(x - 0.1, point.Y), true, false);
                        }
                        pencil.LineTo(point, true, false);
                    }
                    connected = value.HasValue;
                    x += 5;
                }
            }
            graph.Freeze();
            return graph;
        }

        internal async Task SampleAsync(CancellationToken closing)
        {
            if (busy || Status != "Running" || closing.IsCancellationRequested)
                return;

            int current = revision;
            var sample = await Task.Run(() => VmProcess.Read(Path));
            if (closing.IsCancellationRequested || current != revision || Status != "Running")
                return;

            latest = history.Add(sample, Environment.ProcessorCount);
            Notify();
        }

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

        internal void ResetStatus()
        {
            Update(null, null);
        }

        private void Update(HashSet<string> running, string message)
        {
            var previous = Status;
            Status = running == null ? "Unknown" : running.Contains(Path) ? "Running" : "Stopped";
            if (previous == "Running" && Status != "Running")
            {
                revision++;
                latest = history.Add(null, Environment.ProcessorCount);
            }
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
            if (Status == "Running")
                latest = history.Add(null, Environment.ProcessorCount);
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
