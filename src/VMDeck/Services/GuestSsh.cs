using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace VMDeck.Services
{
    internal static class GuestSsh
    {
        private const string Command = "while :; do head -n 1 /proc/stat && " +
            "grep -E '^(MemTotal|MemAvailable):' /proc/meminfo && sleep 2 || exit 1; done";

        internal const string KeyRejected = "Ubuntu did not accept your key. You can add VMDeck’s public key to this account so it can sign in without asking for a password each time.";
        private static string OpenSsh => Path.Combine(Environment.SystemDirectory, "OpenSSH");
        private static string SshFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh");
        private static string KeyPath => Path.Combine(SshFolder, "vmdeck_ed25519");

        internal static string SuggestAlias()
        {
            try
            {
                var config = Path.Combine(SshFolder, "config");
                if (!File.Exists(config))
                    return "";
                string candidate = null;
                foreach (var line in File.ReadLines(config))
                {
                    var fields = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    if (fields.Length != 2 || !fields[0].Equals("Host", StringComparison.OrdinalIgnoreCase) ||
                        !ValidAlias(fields[1]))
                        continue;
                    if (candidate != null)
                        return "";
                    candidate = fields[1];
                }
                return candidate ?? "";
            }
            catch (IOException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
        }

        internal static void InstallKey(string alias)
        {
            if (!ValidAlias(alias))
                throw new ArgumentException("Choose a valid SSH host name.");
            if (!File.Exists(KeyPath) || !File.Exists(KeyPath + ".pub"))
                throw new FileNotFoundException("No VMDeck key was found. In PowerShell, run ssh-keygen -t ed25519 -f $env:USERPROFILE\\.ssh\\vmdeck_ed25519. Then try Install public key again.");

            var match = Regex.Match(File.ReadAllText(KeyPath + ".pub"),
                @"\Assh-ed25519 ([A-Za-z0-9+/]{68})(?:[ \t][^\r\n]*)?[\r\n]*\z");
            if (!match.Success)
                throw new InvalidDataException("The VMDeck public key is invalid.");

            var key = "ssh-ed25519 " + match.Groups[1].Value;
            var command = "umask 077; mkdir -p ~/.ssh && touch ~/.ssh/authorized_keys && " +
                "(grep -qF '" + key + "' ~/.ssh/authorized_keys || printf '\\n%s\\n' '" + key +
                " VMDeck' >> ~/.ssh/authorized_keys)";
            var arguments = "-t -o StrictHostKeyChecking=yes -o ClearAllForwardings=yes " +
                "-o ForwardAgent=no -o PermitLocalCommand=no -- " + alias + " \"" + command + "\"";
            using (Process.Start(new ProcessStartInfo(Path.Combine(OpenSsh, "ssh.exe"), arguments)
                { UseShellExecute = true }))
            {
            }
        }

        internal static async Task<string> CheckAsync(string alias, CancellationToken token)
        {
            if (!File.Exists(Path.Combine(OpenSsh, "ssh.exe")))
                return "Windows OpenSSH Client was not found. Install it in Windows Optional Features and try again.";

            try
            {
                return await Task.Run(async () =>
                {
                    using (var ssh = StartClient(alias, token))
                    using (token.Register(() => StopClient(ssh)))
                    {
                        try
                        {
                            var sample = ReadSampleAsync(ssh.StandardOutput, new GuestMetrics());
                            if (await Task.WhenAny(sample, Task.Delay(8000, token)) != sample)
                                return "The connection timed out. Check that the VM is running and reachable.";
                            await sample;
                            return null;
                        }
                        catch (EndOfStreamException)
                        {
                            var message = ssh.StandardError.ReadToEndAsync();
                            if (await Task.WhenAny(message, Task.Delay(1000, token)) != message)
                                return "The SSH connection closed. Check your profile.";
                            var detail = await message;
                            if (detail.Contains("Permission denied"))
                                return KeyRejected;
                            if (detail.Contains("Host key verification failed"))
                                return "Windows needs to trust this host first. Connect in Windows Terminal and verify the host key before retrying.";
                            return "Could not connect. Check the VM is running and that the SSH name is correct.";
                        }
                        finally
                        {
                            StopClient(ssh);
                        }
                    }
                }, token);
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException ||
                ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception ||
                ex is UnauthorizedAccessException || ex is ArgumentException || ex is OperationCanceledException)
            {
                return "Could not read Linux CPU and RAM. Check Windows OpenSSH and the selected profile.";
            }
        }

        internal static bool ValidAlias(string alias)
        {
            return alias != null && Regex.IsMatch(alias, @"\A[a-zA-Z0-9][a-zA-Z0-9_.-]{0,252}\z");
        }

        internal static string Arguments(string alias)
        {
            if (!ValidAlias(alias))
                throw new ArgumentException("Enter an SSH host alias from your Windows SSH config.");

            var key = File.Exists(KeyPath) ? "-i \"" + KeyPath + "\" " : "";
            return key + "-T -n -o BatchMode=yes -o StrictHostKeyChecking=yes -o ConnectTimeout=5 " +
                "-o ClearAllForwardings=yes -o ForwardAgent=no -o ForwardX11=no -o PermitLocalCommand=no " +
                "-o ControlMaster=no -o ControlPath=none -o PreferredAuthentications=publickey " +
                "-- " + alias + " \"" + Command + "\"";
        }

        internal static async Task MonitorAsync(string alias, IProgress<MetricPoint> readings, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await ReadSessionAsync(alias, readings, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex) when (ex is IOException || ex is InvalidDataException ||
                    ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception ||
                    ex is TimeoutException || ex is UnauthorizedAccessException || ex is ArgumentException)
                {
                    if (token.IsCancellationRequested)
                        return;
                    readings.Report(null);
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(15), token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        private static Process StartClient(string alias, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var options = new ProcessStartInfo(Path.Combine(OpenSsh, "ssh.exe"), Arguments(alias))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            return Process.Start(options);
        }

        private static async Task ReadSessionAsync(string alias, IProgress<MetricPoint> readings, CancellationToken token)
        {
            using (var ssh = StartClient(alias, token))
            {
                using (token.Register(() => StopClient(ssh)))
                try
                {
                    ssh.ErrorDataReceived += (s, e) => { };
                    ssh.BeginErrorReadLine();
                    var parser = new GuestMetrics();
                    while (!token.IsCancellationRequested)
                    {
                        var sample = ReadSampleAsync(ssh.StandardOutput, parser);
                        var deadline = Task.Delay(TimeSpan.FromSeconds(8), token);
                        if (await Task.WhenAny(sample, deadline).ConfigureAwait(false) != sample)
                            throw new TimeoutException();

                        var point = await sample.ConfigureAwait(false);
                        if (!token.IsCancellationRequested)
                            readings.Report(point);
                    }
                }
                finally
                {
                    StopClient(ssh);
                }
            }
        }

        private static void StopClient(Process client)
        {
            // Only the SSH client started for this session belongs to VMDeck.
            try
            {
                if (!client.HasExited)
                    client.Kill();
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        internal static async Task<MetricPoint> ReadSampleAsync(TextReader reader, GuestMetrics parser)
        {
            var cpu = await reader.ReadLineAsync().ConfigureAwait(false);
            var total = await reader.ReadLineAsync().ConfigureAwait(false);
            var available = await reader.ReadLineAsync().ConfigureAwait(false);
            if (cpu == null || total == null || available == null)
                throw new EndOfStreamException();

            return parser.Read(cpu, total, available);
        }
    }
}
