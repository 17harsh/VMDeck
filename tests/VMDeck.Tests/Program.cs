using System;
using System.IO;
using System.Reflection;
using System.Threading;
using VMDeck.Services;
using VMDeck.Views;

namespace VMDeck.Tests
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length != 0)
                return SimulateVmrun(args);

            var area = new System.Drawing.Rectangle(-1000, 0, 1000, 800);
            var widget = new System.Drawing.Rectangle(-380, 20, 360, 500);
            var corner = new System.Drawing.Point(-360, 0);
            var interior = new System.Drawing.Point(-500, 100);
            if (WidgetPosition.Fit(widget, area, interior) != corner ||
                WidgetPosition.Fit(widget, area, corner) != widget.Location ||
                WidgetPosition.Fit(new System.Drawing.Rectangle(-280, -90, 360, 500), area, interior) != corner ||
                WidgetPosition.Fit(widget, area, null) != widget.Location ||
                WidgetPosition.Fit(widget, area, new System.Drawing.Point(-500, 0)) != new System.Drawing.Point(-360, 20) ||
                WidgetPosition.Fit(new System.Drawing.Rectangle(-381, 21, 360, 500), area, interior) !=
                    new System.Drawing.Point(-381, 21) ||
                WidgetPosition.Fit(new System.Drawing.Rectangle(800, 900, 360, 500), area, null) !=
                    new System.Drawing.Point(-360, 300))
                throw new Exception("Widget position check failed.");

            GuestTests.Run();
            Console.WriteLine("PASS: Linux guest metrics and SSH argument validation.");
            M3Tests.Run();
            Console.WriteLine("PASS: VM process identity and metric history.");
            M2Tests.Run();
            Console.WriteLine("PASS: settings and VM state transitions.");
            CheckVmrun();
            Console.WriteLine("PASS: vmrun parsing, quoting, errors and timeout.");
            var window = new MainWindow(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.json"));
            try
            {
                window.Show();
                if (!window.IsVisible || window.Title != "VMDeck")
                {
                    Console.Error.WriteLine("FAIL: Expected a visible VMDeck window.");
                    return 1;
                }

                Console.WriteLine("PASS: VMDeck window opened.");
                return 0;
            }
            finally
            {
                window.Exit();
            }
        }

        private static int SimulateVmrun(string[] args)
        {
            if (args[0] == "timeout")
                Thread.Sleep(1500);
            if (args[0] == "error")
                Console.Error.WriteLine("Simulated error");
            Console.WriteLine("Total running VMs: 0");
            if (args.Length == 2)
                Console.WriteLine(args[1]);
            return args[0] == "fail" ? 1 : 0;
        }

        private static void CheckVmrun()
        {
            const string path = @"C:\Test VMs\Ubuntu & Linux.vmx";
            const string header = "Total running VMs: ";
            var paths = Vmrun.ParseList(header + "1\r\n" + path + "\r\n");
            if (!paths.Contains(path.ToUpperInvariant()) || Vmrun.ParseList(header + "0").Count != 0)
                throw new Exception("Unexpected VM list.");

            Expect<InvalidDataException>(() => Vmrun.ParseList(""));
            Expect<InvalidDataException>(() => Vmrun.ParseList(header + "1"));
            Expect<InvalidDataException>(() => Vmrun.ParseList(header + "1\nrelative.vmx"));
            Expect<InvalidDataException>(() => Vmrun.ParseList(header + "2\n" + path + "\n" + path.ToUpperInvariant()));
            Expect<InvalidDataException>(() => Vmrun.Quote(path + "\".vmx"));
            Expect<FileNotFoundException>(() => new Vmrun("missing.exe"));

            var output = Run("echo " + Vmrun.Quote(path), 5000);
            if (output.TrimEnd() != header + "0" + Environment.NewLine + path)
                throw new Exception("Argument quoting failed.");
            Expect<InvalidOperationException>(() => Run("fail", 5000));
            Expect<InvalidOperationException>(() => Run("error", 5000));
            Expect<TimeoutException>(() => Run("timeout", 200));
        }

        private static string Run(string arguments, int milliseconds)
        {
            return Vmrun.RunAsync(Assembly.GetExecutingAssembly().Location, arguments,
                TimeSpan.FromMilliseconds(milliseconds)).GetAwaiter().GetResult();
        }

        private static void Expect<T>(Action action) where T : Exception
        {
            try
            {
                action();
            }
            catch (T)
            {
                return;
            }
            throw new Exception("Expected " + typeof(T).Name);
        }
    }
}
