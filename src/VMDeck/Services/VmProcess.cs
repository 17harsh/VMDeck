using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace VMDeck.Services
{
    internal sealed class ProcessSample
    {
        internal int Id;
        internal DateTime StartedUtc;
        internal long Timestamp;
        internal TimeSpan ProcessorTime;
        internal long WorkingSet;
        internal TimeSpan Uptime;
    }

    internal static class VmProcess
    {
        private static readonly Regex Header = new Regex(
            @"^(?<time>\S+) -INFO vmware-vmx\.exe (?<pid>[1-9]\d*) \[.*?\] Log for VMware Workstation pid=\k<pid>\b");
        private static readonly Regex Config = new Regex(
            @"^\S+ -INFO vmware-vmx\.exe (?<pid>\d+) \[.*?\] Config file: (?<path>.+)$");

        internal static bool TryIdentify(TextReader log, string path, out int id, out DateTime loggedUtc)
        {
            id = 0;
            loggedUtc = default(DateTime);
            bool matched = false;
            for (int i = 0; i < 256; i++)
            {
                var line = log.ReadLine();
                if (line == null)
                    break;

                if (line.Contains("Log for VMware Workstation pid="))
                {
                    var header = Header.Match(line);
                    if (id != 0 || !header.Success || !int.TryParse(header.Groups["pid"].Value, out id) ||
                        !DateTime.TryParseExact(header.Groups["time"].Value, "yyyy-MM-dd'T'HH:mm:ss.fff'Z'",
                            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                            out loggedUtc))
                        return false;
                }

                var config = Config.Match(line);
                if (config.Success)
                {
                    if (id == 0 || config.Groups["pid"].Value != id.ToString(CultureInfo.InvariantCulture) ||
                        !string.Equals(config.Groups["path"].Value, path, StringComparison.OrdinalIgnoreCase))
                        return false;
                    matched = true;
                }
            }
            return matched;
        }

        internal static bool Matches(string name, DateTime startedUtc, DateTime loggedUtc)
        {
            var delay = loggedUtc - startedUtc;
            return string.Equals(name, "vmware-vmx", StringComparison.OrdinalIgnoreCase) &&
                delay >= TimeSpan.Zero && delay <= TimeSpan.FromSeconds(30);
        }

        internal static ProcessSample Read(string path)
        {
            try
            {
                var file = Path.Combine(Path.GetDirectoryName(path), "vmware.log");
                var created = File.GetCreationTimeUtc(file);
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream, new UTF8Encoding(false, true)))
                {
                    int id;
                    DateTime loggedUtc;
                    if (!TryIdentify(reader, path, out id, out loggedUtc))
                        return null;

                    using (var process = Process.GetProcessById(id))
                    {
                        var started = process.StartTime.ToUniversalTime();
                        if (!Matches(process.ProcessName, started, loggedUtc))
                            return null;

                        var sample = new ProcessSample
                        {
                            Id = id,
                            StartedUtc = started,
                            ProcessorTime = process.TotalProcessorTime,
                            Timestamp = Stopwatch.GetTimestamp(),
                            WorkingSet = process.WorkingSet64,
                            Uptime = DateTime.UtcNow - started
                        };
                        // HasExited requires additional access on some VMware installations.
                        process.Refresh();
                        if (process.StartTime.ToUniversalTime() != started ||
                            !string.Equals(process.ProcessName, "vmware-vmx", StringComparison.OrdinalIgnoreCase) ||
                            sample.Uptime < TimeSpan.Zero ||
                            File.GetCreationTimeUtc(file) != created || stream.Length < stream.Position)
                            return null;

                        return sample;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is SecurityException || ex is ArgumentException || ex is InvalidOperationException ||
                ex is System.ComponentModel.Win32Exception || ex is NotSupportedException)
            {
                return null;
            }
        }
    }
}
