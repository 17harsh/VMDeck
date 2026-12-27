using System;
using System.Diagnostics;
using System.IO;
using System.ServiceProcess;

namespace VMDeck.Services
{
    internal static class Workstation
    {
        internal static string AuthorizationStatus()
        {
            try
            {
                using (var service = new ServiceController("VMAuthdService"))
                    return service.Status.ToString();
            }
            catch (Exception ex) when (ex is InvalidOperationException ||
                ex is System.ComponentModel.Win32Exception || ex is System.Security.SecurityException)
            {
                return "Unavailable";
            }
        }

        internal static void Open(string vmrunPath)
        {
            var path = Path.Combine(Path.GetDirectoryName(vmrunPath), "vmware.exe");
            if (!File.Exists(path))
                throw new FileNotFoundException("VMware Workstation was not found beside vmrun.exe.");

            using (Process.Start(new ProcessStartInfo(path) { UseShellExecute = false }))
            {
            }
        }
    }
}
