using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

[assembly: InternalsVisibleTo("VMDeck.Tests")]

namespace VMDeck.Services
{
    internal interface IVmrun
    {
        Task<HashSet<string>> ListAsync();
        Task<string> StartAsync(string path);
        Task<string> ShutdownAsync(string path);
    }

    public sealed class Vmrun : IVmrun
    {
        private readonly string executable;
        internal string Executable => executable;

        public Vmrun(string configuredPath = null)
        {
            if (!string.IsNullOrWhiteSpace(configuredPath))
            {
                if (!Path.IsPathRooted(configuredPath) ||
                    !string.Equals(Path.GetFileName(configuredPath), "vmrun.exe", StringComparison.OrdinalIgnoreCase) ||
                    !File.Exists(configuredPath))
                {
                    throw new FileNotFoundException("Select an existing vmrun.exe using its full path.");
                }

                executable = Path.GetFullPath(configuredPath);
                return;
            }

            foreach (var folder in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
            {
                var candidate = Path.Combine(Environment.GetFolderPath(folder), @"VMware\VMware Workstation\vmrun.exe");
                if (File.Exists(candidate))
                {
                    executable = candidate;
                    return;
                }
            }

            throw new FileNotFoundException("VMware Workstation was not found. Select vmrun.exe.");
        }

        public async Task<HashSet<string>> ListAsync()
        {
            var result = await RunAsync(executable, "-T ws list", TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            return ParseList(result);
        }

        public Task<string> StartAsync(string path)
        {
            return PowerAsync("start", path, "nogui");
        }

        public Task<string> ShutdownAsync(string path)
        {
            return PowerAsync("stop", path, "soft");
        }

        private async Task<string> PowerAsync(string command, string path, string option)
        {
            var arguments = "-T ws " + command + " " + Quote(path) + " " + option;
            return await RunAsync(executable, arguments, TimeSpan.FromSeconds(30)).ConfigureAwait(false);
        }

        internal static string Quote(string path)
        {
            // A validated .vmx path cannot contain quotes or end in a backslash.
            return "\"" + Normalize(path) + "\"";
        }

        internal static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || path.Length < 4 ||
                !(path.StartsWith(@"\\", StringComparison.Ordinal) || path.Substring(1, 2) == @":\") ||
                !path.EndsWith(".vmx", StringComparison.OrdinalIgnoreCase) ||
                path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || path.IndexOfAny(new[] { '*', '?' }) >= 0)
            {
                throw new InvalidDataException("Expected an absolute .vmx path.");
            }

            return Path.GetFullPath(path);
        }

        internal static HashSet<string> ParseList(string output)
        {
            const string prefix = "Total running VMs: ";
            using (var reader = new StringReader(output))
            {
                var header = reader.ReadLine();
                int count;
                if (header == null || !header.StartsWith(prefix, StringComparison.Ordinal) ||
                    !int.TryParse(header.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out count))
                {
                    throw new InvalidDataException("Invalid vmrun list header.");
                }

                var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (!paths.Add(Normalize(line)))
                        throw new InvalidDataException("Duplicate VM in vmrun list.");
                }

                if (paths.Count != count)
                    throw new InvalidDataException("Incomplete vmrun list.");

                return paths;
            }
        }

        internal static Task<string> RunAsync(string file, string arguments, TimeSpan timeout)
        {
            return Task.Run(async () =>
            {
                using (var process = new Process())
                using (var timer = new CancellationTokenSource())
                {
                    process.StartInfo = new ProcessStartInfo(file, arguments)
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.Default,
                        StandardErrorEncoding = Encoding.Default
                    };
                    var exited = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    process.Exited += (sender, args) => exited.TrySetResult(true);
                    process.EnableRaisingEvents = true;
                    process.Start();

                    var output = process.StandardOutput.ReadToEndAsync();
                    var error = process.StandardError.ReadToEndAsync();
                    var completed = Task.WhenAll(exited.Task, output, error);
                    if (await Task.WhenAny(completed, Task.Delay(timeout, timer.Token)) != completed)
                        throw new TimeoutException("vmrun timed out. Refresh VM status.");

                    timer.Cancel();
                    await completed;
                    if (process.ExitCode != 0 || !string.IsNullOrWhiteSpace(error.Result))
                        throw new InvalidOperationException("vmrun exit code " + process.ExitCode + ". " +
                            (error.Result + output.Result).Trim());

                    return output.Result;
                }
            });
        }
    }
}
