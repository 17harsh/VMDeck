using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace VMDeck.Services
{
    internal sealed class VmConfiguration
    {
        private static readonly Regex Setting = new Regex(
            @"^\s*(memsize|numvcpus)\s*=\s*""([0-9]+)""\s*$", RegexOptions.IgnoreCase);

        private static readonly Regex Guest = new Regex(
            @"^\s*guestOS\s*=\s*""([a-z0-9-]+)""\s*$", RegexOptions.IgnoreCase);

        private static string GuestLabel(string id)
        {
            if (id == null)
                return null;

            var suffix = id.EndsWith("-64", StringComparison.Ordinal) ? " (64-bit)" : "";
            if (suffix.Length != 0)
                id = id.Substring(0, id.Length - 3);

            switch (id)
            {
                case "ubuntu": return "Ubuntu" + suffix;
                case "windows9": return "Windows 10" + suffix;
                case "windows11": return "Windows 11" + suffix;
                case "windows8": return "Windows 8" + suffix;
                case "windows7": return "Windows 7" + suffix;
                case "fedora": return "Fedora" + suffix;
                case "centos": return "CentOS" + suffix;
                case "otherlinux": return "Linux" + suffix;
            }

            var debian = Regex.Match(id, @"^debian(\d*)$");
            if (debian.Success)
                return ("Debian " + debian.Groups[1].Value).TrimEnd() + suffix;

            return id;
        }

        internal int? AllocatedMiB { get; private set; }
        internal string Os { get; private set; }
        internal string Hardware { get; private set; }

        internal static VmConfiguration Read(string path)
        {
            var values = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            string guest = null;
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        var match = Setting.Match(line);
                        var os = Guest.Match(line);
                        if (os.Success)
                            guest = os.Groups[1].Value.ToLowerInvariant();
                        int value;
                        if (match.Success && int.TryParse(match.Groups[2].Value, out value) && value > 0)
                        {
                            var key = match.Groups[1].Value;
                            values[key] = values.ContainsKey(key) ? 0 : value;
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is System.Security.SecurityException)
            {
                return null;
            }

            var labels = new List<string>();
            int memory, cpus;
            if (values.TryGetValue("memsize", out memory) && memory > 0)
                labels.Add($"Allocated {memory:N0} MiB");
            if (values.TryGetValue("numvcpus", out cpus) && cpus > 0)
                labels.Add($"{cpus} vCPU");
            return new VmConfiguration
            {
                Os = GuestLabel(guest),
                Hardware = string.Join("  ·  ", labels),
                AllocatedMiB = memory > 0 ? (int?)memory : null
            };
        }
    }
}
