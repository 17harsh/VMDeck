using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace VMDeck.Services
{
    internal sealed class MetricPoint
    {
        internal double? Cpu;
        internal double? RamMiB;
        internal double? TotalMiB;
        internal TimeSpan? Uptime;
        internal double? RamPercent => TotalMiB > 0 ? RamMiB / TotalMiB * 100 : null;

        internal string RamText => RamPercent.HasValue
            ? $"{RamMiB / 1024:F1} / {TotalMiB / 1024:F1} GB ({RamPercent:F0}%)"
            : null;
    }

    internal sealed class MetricHistory
    {
        private readonly Queue<MetricPoint> points = new Queue<MetricPoint>();
        private ProcessSample previous;
        private ProcessSample identity;
        internal IEnumerable<MetricPoint> Points => points;

        internal MetricPoint Add(ProcessSample sample, int processors)
        {
            var point = new MetricPoint();
            if (sample != null)
            {
                if (identity != null && (sample.Id != identity.Id || sample.StartedUtc != identity.StartedUtc))
                {
                    points.Clear();
                    previous = null;
                }

                identity = sample;
                point.RamMiB = sample.WorkingSet / 1048576.0;
                point.Uptime = sample.Uptime;
                if (previous != null && sample.Timestamp > previous.Timestamp)
                {
                    double seconds = (sample.Timestamp - previous.Timestamp) / (double)Stopwatch.Frequency;
                    double cpu = (sample.ProcessorTime - previous.ProcessorTime).TotalSeconds / seconds / processors * 100;
                    if (cpu >= 0 && cpu <= 100)
                        point.Cpu = cpu;
                }
            }
            previous = sample;
            Append(point);
            return point;
        }

        internal MetricPoint[] Snapshot() => points.ToArray();

        internal void Clear() => points.Clear();

        internal void Append(MetricPoint point)
        {
            points.Enqueue(point);
            if (points.Count > 60)
                points.Dequeue();
        }
    }
}
