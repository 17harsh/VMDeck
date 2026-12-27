using System;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using VMDeck.Services;
using VMDeck.ViewModels;

namespace VMDeck.Views
{
    public partial class GuestWizard : Window
    {
        private readonly CancellationTokenSource closing = new CancellationTokenSource();
        private readonly VmEntry vm;
        private readonly IVmrun runner;
        private bool verified;

        internal GuestWizard(Window owner, VmEntry vm, IVmrun runner)
        {
            InitializeComponent();
            Owner = owner;
            Resources.MergedDictionaries.Add(owner.Resources);
            KeyboardCues.Attach(this, initialOnly: true);
            KeyboardCues.SetVisible(this, true);
            Closed += (s, e) => closing.Cancel();
            this.vm = vm;
            this.runner = runner;
            Profile.Text = vm.SshAlias ?? GuestSsh.SuggestAlias();
            Disable.Visibility = vm.SshAlias == null ? Visibility.Collapsed : Visibility.Visible;
            Next.Style = (Style)FindResource("Power");
            GoBack(null, null);
            Loaded += (s, e) =>
            {
                Profile.Focus();
                Profile.SelectAll();
            };
        }

        internal string Alias => Profile.Text.Trim();

        private void Drag(object sender, MouseButtonEventArgs args)
        {
            if (args.LeftButton == MouseButtonState.Pressed)
                DragMove();
        }

        private void GoBack(object sender, RoutedEventArgs args)
        {
            verified = false;
            Instructions.ClearValue(TextBlock.ForegroundProperty);
            Heading.Text = "1 of 3  ·  Choose your Linux VM";
            Instructions.Text = "Start " + vm.Name + " first. VMDeck uses SSH to read CPU and RAM inside Linux. " +
                "Enter the name you use after ssh in Windows Terminal. Check that the suggested name belongs to this VM.";
            Profile.Visibility = Visibility.Visible;
            Status.Text = "";
            Install.Visibility = Back.Visibility = Visibility.Collapsed;
            Next.Content = "Test connection";
            Profile.Focus();
        }

        private async void Continue(object sender, RoutedEventArgs args)
        {
            if (verified)
            {
                DialogResult = true;
                return;
            }
            Next.IsEnabled = Back.IsEnabled = false;
            Install.Visibility = Visibility.Collapsed;
            Instructions.ClearValue(TextBlock.ForegroundProperty);
            Status.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            Status.Text = "Checking VM status…";
            if (runner != null)
                await VmEntry.RefreshAsync(runner, new[] { vm });
            if (closing.IsCancellationRequested)
                return;

            if (runner == null || !vm.IsRunning)
            {
                GoBack(null, null);
                Status.SetResourceReference(TextBlock.ForegroundProperty, "Stop");
                Status.Text = runner != null && vm.Status == "Stopped"
                    ? vm.Name + " is not powered on. Start the VM before testing SSH."
                    : "VMDeck could not confirm that the VM is running. Check VMware and try again.";
                Next.IsEnabled = Back.IsEnabled = true;
                return;
            }

            if (!GuestSsh.ValidAlias(Alias))
            {
                Status.SetResourceReference(TextBlock.ForegroundProperty, "Stop");
                Status.Text = "Enter a host name using letters, numbers, dots, hyphens or underscores.";
                Next.IsEnabled = Back.IsEnabled = true;
                Profile.Focus();
                return;
            }

            Heading.Text = "2 of 3  ·  Check access";
            Instructions.Text = "VMDeck is checking whether it can read CPU and RAM from " + Alias + ".";
            Profile.Visibility = Install.Visibility = Visibility.Collapsed;
            Back.Visibility = Visibility.Visible;
            Status.Text = "Connecting…";
            var result = await GuestSsh.CheckAsync(Alias, closing.Token);
            if (closing.IsCancellationRequested)
                return;

            Next.IsEnabled = Back.IsEnabled = true;
            if (result == null)
            {
                verified = true;
                Heading.Text = "3 of 3  ·  Ready to monitor";
                Instructions.Text = "VMDeck can read CPU and RAM inside " + Alias + ". Save to show guest readings for " + vm.Name + ".";
                Status.Text = "";
                Next.Content = "Save";
                Next.Focus();
            }
            else
            {
                Instructions.SetResourceReference(TextBlock.ForegroundProperty, "Stop");
                Instructions.Text = result;
                Status.Text = "Check the name and try again.";
                Next.Content = "Retry";
                if (result == GuestSsh.KeyRejected)
                {
                    Install.Visibility = Visibility.Visible;
                    Status.Text = "Click Install public key to allow this PC to connect to " + Alias + ". " +
                        "Enter your Linux password only in the terminal window. When it closes, click Retry.";
                }
            }
        }

        private void InstallKey(object sender, RoutedEventArgs args)
        {
            try
            {
                GuestSsh.InstallKey(Alias);
                Status.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                Status.Text = "Finish in the terminal, then click Retry. If the password fails, check your Ubuntu login.";
            }
            catch (Exception ex)
            {
                Status.SetResourceReference(TextBlock.ForegroundProperty, "Stop");
                Status.Text = ex.Message;
            }
        }

        private void DisableMonitoring(object sender, RoutedEventArgs args)
        {
            Profile.Clear();
            DialogResult = true;
        }
    }
}
