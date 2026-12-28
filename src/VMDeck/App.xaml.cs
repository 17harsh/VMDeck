using System;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using VMDeck.Views;

namespace VMDeck
{
    public partial class App : Application
    {
        private EventWaitHandle activation;
        private RegisteredWaitHandle activationWait;

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(uint processId);

        protected override void OnStartup(StartupEventArgs e)
        {
            bool first;
            var name = @"Local\VMDeck.Activate." + WindowsIdentity.GetCurrent().User.Value;
            activation = new EventWaitHandle(false, EventResetMode.AutoReset, name, out first);
            if (!first)
            {
                // Let the existing process bring its window to the foreground.
                AllowSetForegroundWindow(uint.MaxValue);
                activation.Set();
                Shutdown();
                return;
            }

            base.OnStartup(e);
            var window = new MainWindow();
            MainWindow = window;
            activationWait = ThreadPool.RegisterWaitForSingleObject(activation, (state, timedOut) =>
            {
                Dispatcher.BeginInvoke(new Action(() => window.ShowWidget()));
            }, null, Timeout.Infinite, false);
            window.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            activationWait?.Unregister(null);
            activation?.Dispose();
            base.OnExit(e);
        }
    }
}
