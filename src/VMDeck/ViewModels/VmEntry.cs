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
        private readonly MetricHistory history = new MetricHistory();
        private MetricPoint latest;
        private double? allocatedMiB;
        private readonly Func<DateTime> utcNow;
        private DateTime? messageExpiresUtc;
        private bool? messageTarget;

        private readonly MetricHistory guestHistory = new MetricHistory();
        private CancellationTokenSource guestSession;
        private MetricPoint guestPoint;
        private readonly Func<string, IProgress<MetricPoint>, CancellationToken, Task> monitorGuest;

        public string SshAlias { get; private set; }
        public bool GuestEnabled => SshAlias != null;
        public bool ShowGuestMetrics => GuestEnabled && IsRunning;
        public string GuestCpu => guestPoint?.Cpu == null ? MissingMetric : $"{guestPoint.Cpu:F1}%";
        public string GuestRam => guestPoint?.RamText ?? MissingMetric;
        public double GuestRamPercent => guestPoint?.RamPercent ?? 0;
        public MetricPoint[] GuestSamples => Status == "Running" ? guestHistory.Snapshot() : null;
        public string GuestMessage { get; private set; }
        public bool CanRetryGuest => ShowGuestMetrics && GuestMessage != null;

        internal void RetryGuest()
        {
            if (!CanRetryGuest)
                return;
            StopGuest();
            UpdateGuest();
            Notify();
        }

        internal void SetSshAlias(string alias)
        {
            StopGuest();
            SshAlias = alias;
            UpdateGuest();
            Notify();
        }

        internal void StopGuest()
        {
            if (guestSession != null)
            {
                guestSession.Cancel();
                guestSession = null;
            }
            guestPoint = null;
            guestHistory.Clear();
            GuestMessage = null;
        }

        private void UpdateGuest()
        {
            if (!GuestEnabled || Status != "Running")
            {
                StopGuest();
                return;
            }
            if (guestSession != null)
                return;

            var session = new CancellationTokenSource();
            guestSession = session;
            var alias = SshAlias;
            var readings = new Progress<MetricPoint>(point =>
            {
                if (guestSession != session || Status != "Running")
                    return;
                guestPoint = point;
                guestHistory.Append(point ?? new MetricPoint());
                GuestMessage = point == null ? "Guest connection unavailable" : null;
                Notify();
            });
            Task.Run(async () =>
            {
                using (session)
                    await monitorGuest(alias, readings, session.Token);
            });
        }


        public MetricPoint[] Samples => Status == "Running" ? history.Snapshot() : null;
        public string Cpu => latest?.Cpu == null ? MissingMetric : $"{latest.Cpu:F1}%";
        public string Ram => latest?.RamText ??
            (latest?.RamMiB == null ? MissingMetric : $"{latest.RamMiB:N0} MiB");
        public double RamPercent => latest?.RamPercent ?? 0;
        public string Os { get; private set; }
        private string MissingMetric => Status == "Running" ? "Unavailable" : "—";
        public string Configuration { get; private set; }
        public string Uptime
        {
            get
            {
                if (latest?.Uptime == null)
                    return null;

                var elapsed = latest.Uptime.Value;
                var days = elapsed.Days > 0 ? $"{elapsed.Days}d " : "";
                return $"Uptime estimate · {days}{elapsed:hh\\:mm\\:ss}";
            }
        }

        internal async Task LoadConfigurationAsync(CancellationToken closing)
        {
            var text = await Task.Run(() => VmConfiguration.Read(Path));
            if (!closing.IsCancellationRequested)
            {
                Os = text?.Os;
                Configuration = text?.Hardware;
                allocatedMiB = text?.AllocatedMiB;
                if (latest != null)
                    latest.TotalMiB = allocatedMiB;
                Notify();
            }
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
            latest.TotalMiB = allocatedMiB;
            Notify();
        }

        public string Name { get; private set; }
        public string Path { get; }
        public string Status { get; private set; } = "Unknown";
        public string Message { get; private set; }
        public bool CanStart => !busy && Status == "Stopped";
        public bool IsRunning => Status == "Running";
        public bool CanShutdown => !busy && IsRunning;
        public bool CanEdit => !busy;

        public event PropertyChangedEventHandler PropertyChanged;

        internal VmEntry(SavedVm vm,
            Func<string, IProgress<MetricPoint>, CancellationToken, Task> monitorGuest = null,
            Func<DateTime> utcNow = null)
        {
            this.utcNow = utcNow ?? (() => DateTime.UtcNow);
            this.monitorGuest = monitorGuest ?? GuestSsh.MonitorAsync;
            Name = vm.Name;
            Path = vm.Path;
            SshAlias = vm.SshAlias;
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

        private void Update(HashSet<string> running, string message, bool transient = false, bool? target = null)
        {
            var previous = Status;
            Status = running == null ? "Unknown" : running.Contains(Path) ? "Running" : "Stopped";
            if (previous == "Running" && Status != "Running")
            {
                revision++;
                latest = history.Add(null, Environment.ProcessorCount);
            }
            Message = message;
            messageExpiresUtc = transient && message != null ? utcNow().AddSeconds(8) : (DateTime?)null;
            messageTarget = transient ? target : null;
            UpdateGuest();
            Notify();
        }

        internal static async Task<bool> RefreshAsync(IVmrun runner, IEnumerable<VmEntry> entries)
        {
            var pending = new Dictionary<VmEntry, int>();
            foreach (var entry in entries)
            {
                if (!entry.busy)
                    pending.Add(entry, entry.revision);
            }

            if (pending.Count == 0)
                return true;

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
                {
                    // Retain a recent command error only while its requested state is still unmet.
                    var pendingMessage = running != null && entry.messageExpiresUtc > entry.utcNow() &&
                        running.Contains(entry.Path) != entry.messageTarget ? entry.Message : null;
                    var expiry = entry.messageExpiresUtc;
                    var target = entry.messageTarget;
                    entry.Update(running, error ?? pendingMessage);
                    if (pendingMessage != null && error == null)
                    {
                        entry.messageExpiresUtc = expiry;
                        entry.messageTarget = target;
                    }
                }
            }
            return running != null;
        }

        internal async Task PowerAsync(IVmrun runner, bool start, CancellationToken closing,
            TimeSpan timeout, TimeSpan interval)
        {
            if (start ? !CanStart : !CanShutdown)
                return;

            busy = true;
            StopGuest();
            if (Status == "Running")
                latest = history.Add(null, Environment.ProcessorCount);
            revision++;
            Status = start ? "Starting" : "Shutting down";
            Message = null;
            messageExpiresUtc = null;
            messageTarget = null;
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
                    Update(running, null);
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
                        Update(running, null);
                        return;
                    }

                    if (clock.Elapsed >= timeout)
                    {
                        Update(running, error ?? "Timed out waiting for the requested state.", true, start);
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
