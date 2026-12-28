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
                var notice = (System.Windows.Controls.TextBlock)window.FindName("Notice");
                window.ShowNotice("This VM is already saved.");
                var deadline = (DateTime)typeof(MainWindow).GetField("noticeExpiresUtc",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                window.ExpireNotice(deadline.AddTicks(-1));
                if (notice.Text.Length == 0)
                    throw new Exception("A temporary notice expired too early.");
                window.ExpireNotice(deadline);
                window.UpdateLayout();
                if (!string.IsNullOrEmpty(notice.Text) || notice.Visibility != System.Windows.Visibility.Collapsed)
                    throw new Exception("A temporary notice did not expire.");
                window.UpdateVmwareNotice("Connection unavailable");
                window.ExpireNotice(DateTime.MaxValue);
                window.UpdateVmwareNotice("Connection unavailable");
                if (!string.IsNullOrEmpty(notice.Text))
                    throw new Exception("Repeated polling revived an expired notice.");
                window.UpdateVmwareNotice(null);
                window.UpdateVmwareNotice("Connection unavailable");
                if (string.IsNullOrEmpty(notice.Text))
                    throw new Exception("A new failure after recovery did not show a notice.");
                window.ShowNotice("New action error");
                window.UpdateVmwareNotice(null);
                if (notice.Text != "New action error")
                    throw new Exception("Recovery cleared an unrelated notice.");
                window.ClearNotice("action");
                window.ShowNotice("Could not save settings", "save");
                window.ClearNotice("save");
                if (!string.IsNullOrEmpty(notice.Text))
                    throw new Exception("A resolved notice did not clear.");
                Console.WriteLine("PASS: notice expiry and source-specific recovery.");

                var naming = new VmDialog(window, "Rename VM", "VM name", "", rename: true);
                naming.Show();
                ((System.Windows.Controls.Button)naming.FindName("Accept"))
                    .RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                var prompt = (System.Windows.Controls.TextBlock)naming.FindName("Prompt");
                if (prompt.Text != "Enter a VM name.")
                    throw new Exception("Expected a name validation message.");
                ((System.Windows.Controls.TextBox)naming.FindName("Input")).Text = "Corrected name";
                if (prompt.Text != "VM name")
                    throw new Exception("Correcting the name did not clear its validation message.");
                naming.Close();
                Console.WriteLine("PASS: name validation clears after correction.");
                window.Hide();
                window.ShowWidget();
                if (!window.IsVisible || window.WindowState != System.Windows.WindowState.Normal)
                    throw new Exception("Hidden widget did not reopen.");
                window.WindowState = System.Windows.WindowState.Minimized;
                window.ShowWidget();
                if (!window.IsVisible || window.WindowState != System.Windows.WindowState.Normal)
                    throw new Exception("Minimized widget did not restore.");
                Console.WriteLine("PASS: hidden and minimized widget restoration.");
                var help = window.CreateHelpWindow();
                help.Show();
                var guide = help.FindName("PanelBody") as HelpContent;
                if (!help.IsVisible || guide == null ||
                    ((System.Windows.Controls.TextBlock)guide.FindName("QuickStartHeading")).Text != "Quick start" ||
                    help.WindowStyle != System.Windows.WindowStyle.None || help.ResizeMode != System.Windows.ResizeMode.NoResize)
                    throw new Exception("Structured help did not open with the custom panel style.");
                ((System.Windows.Controls.Button)help.FindName("ClosePanel"))
                    .RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                if (help.IsVisible)
                    throw new Exception("Help Close button did not close the window.");
                Console.WriteLine("PASS: structured offline help, custom frame and Close button.");
                window.UpdateLayout();
                var widgetHeight = window.ActualHeight;
                var preferences = window.ShowSettingsWindow();
                window.UpdateLayout();
                if (!preferences.IsVisible || window.ActualHeight != widgetHeight ||
                    !ReferenceEquals(preferences, window.ShowSettingsWindow()))
                    throw new Exception("Settings must open once without resizing the widget.");
                var light = (System.Windows.Controls.RadioButton)window.FindName("Light");
                light.IsChecked = true;
                light.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                if (preferences.WindowStyle != System.Windows.WindowStyle.None ||
                    !Equals(((System.Windows.Controls.Border)preferences.Content).Background, window.Resources["Surface"]))
                    throw new Exception("Settings did not follow the selected theme.");
                ((System.Windows.Controls.Button)preferences.FindName("ClosePanel"))
                    .RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                if (preferences.IsVisible)
                    throw new Exception("Settings Close button did not close the window.");
                preferences = window.ShowSettingsWindow();
                if (!preferences.IsVisible || light.IsChecked != true)
                    throw new Exception("Settings did not reopen with the selected theme.");
                preferences.Close();
                Console.WriteLine("PASS: separate settings window, theme, close and reopen.");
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
