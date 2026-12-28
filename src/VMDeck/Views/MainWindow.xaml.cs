using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;
using System.Windows.Threading;
using System.Windows.Automation;
using Microsoft.Win32;
using VMDeck.Services;
using VMDeck.ViewModels;

namespace VMDeck.Views
{
    public partial class MainWindow : Window
    {
        private readonly string file;
        private Settings settings;
        private Forms.NotifyIcon tray;
        private readonly ObservableCollection<VmEntry> entries = new ObservableCollection<VmEntry>();
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        private readonly CancellationTokenSource closing = new CancellationTokenSource();
        private readonly DispatcherTimer metricsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private readonly DispatcherTimer noticeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private DateTime noticeExpiresUtc;
        private string noticeSource;
        private string lastVmwareError;
        private readonly HostMetrics hostMetrics = new HostMetrics();
        private bool exiting;
        private bool sampling;
        private IVmrun runner;
        private bool refreshing;
        private bool loading = true;
        private Window settingsWindow;
        private VmEntry Selected => Selector.SelectedItem as VmEntry;

        public MainWindow() : this(Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "VMDeck", "settings.json"))
        {
        }

        internal MainWindow(string settingsFile)
        {
            file = settingsFile;
            InitializeComponent();
            noticeTimer.Tick += (s, e) => ExpireNotice(DateTime.UtcNow);
            // Keep the existing settings controls outside the widget's layout.
            ((Panel)Preferences.Parent).Children.Remove(Preferences);
            KeyboardCues.Attach(this);
            KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape && !Selector.IsDropDownOpen)
                {
                    e.Handled = true;
                    Hide();
                }
            };
            Selector.ItemsSource = entries;
            Tiles.ItemsSource = entries;
            Closing += (s, e) =>
            {
                if (!exiting)
                {
                    e.Cancel = true;
                    Hide();
                }
            };
            string warning;
            settings = Settings.Load(file, out warning);
            Dark.IsChecked = settings.Dark;
            Light.IsChecked = !settings.Dark;
            ApplyPreferences();
            if (settings.Left.HasValue)
                WindowStartupLocation = WindowStartupLocation.Manual;
            ShowNotice(warning, "settings");
            foreach (var vm in settings.Vms)
                entries.Add(new VmEntry(vm));

            Selector.SelectedItem = entries.FirstOrDefault(vm =>
                string.Equals(vm.Path, settings.Selected, StringComparison.OrdinalIgnoreCase))
                ?? entries.FirstOrDefault();
        }

        private async void OnLoaded(object sender, RoutedEventArgs args)
        {
            UpdateLayout();
            Place(settings.Left, settings.Top);
            loading = false;
            CreateTray();
            timer.Tick += async (s, e) => await RefreshAsync();
            timer.Start();
            metricsTimer.Tick += async (s, e) => await SampleAsync();
            metricsTimer.Start();
            await Task.WhenAll(RefreshAsync(), SampleAsync());
            await Task.WhenAll(entries.Select(vm => vm.LoadConfigurationAsync(closing.Token)));
        }

        private void OnClosed(object sender, EventArgs args)
        {
            if (tray != null)
            {
                Save();
                tray.Visible = false;
                tray.ContextMenuStrip.Dispose();
                tray.Icon.Dispose();
                tray.Dispose();
            }
            timer.Stop();
            metricsTimer.Stop();
            noticeTimer.Stop();
            closing.Cancel();
            foreach (var vm in entries)
                vm.StopGuest();
        }

        private void CreateTray()
        {
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Open VMDeck", null, (s, e) => ShowWidget());
            menu.Items.Add("Exit", null, (s, e) => Exit());
            tray = new Forms.NotifyIcon
            {
                Text = "VMDeck",
                Icon = System.Drawing.Icon.ExtractAssociatedIcon(typeof(MainWindow).Assembly.Location),
                ContextMenuStrip = menu,
                Visible = true
            };
            tray.DoubleClick += (s, e) => ShowWidget();
        }

        internal void ShowWidget()
        {
            var left = settings.Left;
            var top = settings.Top;
            Show();
            WindowState = WindowState.Normal;
            UpdateLayout();
            Place(left, top);
            Activate();
        }

        private void HideWidget(object sender, RoutedEventArgs args) => Hide();
        internal void Exit()
        {
            exiting = true;
            Close();
        }

        private void Drag(object sender, MouseButtonEventArgs args)
        {
            if (args.LeftButton != MouseButtonState.Pressed)
                return;

            var start = Place();
            if (!start.HasValue)
                return;

            var source = (HwndSource)PresentationSource.FromVisual(this);
            var hook = WidgetPosition.DragHook(start.Value);
            source.AddHook(hook);
            try
            {
                DragMove();
            }
            finally
            {
                source.RemoveHook(hook);
            }
            Place();
            Save();
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs args)
        {
            if (!loading && IsVisible)
                Place();
        }

        private System.Drawing.Point? Place(int? left = null, int? top = null)
        {
            var handle = new WindowInteropHelper(this).Handle;
            var point = WidgetPosition.Place(handle, left, top);
            if (point.HasValue)
            {
                settings.Left = point.Value.X;
                settings.Top = point.Value.Y;
            }
            return point;
        }

        private void ToggleMode(object sender, RoutedEventArgs args)
        {
            settings.Compact = !settings.Compact;
            ApplyPreferences();
            UpdateLayout();
            Save();
        }

        private void TogglePin(object sender, RoutedEventArgs args)
        {
            settings.Topmost = !settings.Topmost;
            ApplyPreferences();
            Save();
        }

        private void ToggleSettings(object sender, RoutedEventArgs args)
        {
            ShowSettingsWindow();
        }

        internal Window ShowSettingsWindow()
        {
            if (settingsWindow != null)
            {
                settingsWindow.Activate();
                return settingsWindow;
            }

            Preferences.Margin = new Thickness(0);
            Preferences.Visibility = Visibility.Visible;
            var dialog = CreatePanelWindow("VMDeck settings", Preferences, 500);
            dialog.Closed += (s, e) =>
            {
                settingsWindow = null;
                Gear.SetResourceReference(BackgroundProperty, "Panel");
            };
            settingsWindow = dialog;
            Gear.SetResourceReference(BackgroundProperty, "FocusFill");
            dialog.Show();
            return dialog;
        }

        private void ToggleLocation(object sender, RoutedEventArgs args)
        {
            settings.ShowLocations = !settings.ShowLocations;
            ApplyLocations();
            Save();
        }

        private void ApplyLocations()
        {
            Tiles.Tag = settings.ShowLocations;
            LocationLabel.Text = settings.ShowLocations ? "Hide Locations" : "Show Locations";
            LocationSlash.Visibility = settings.ShowLocations ? Visibility.Visible : Visibility.Collapsed;
        }

        private void PreferencesChanged(object sender, RoutedEventArgs args)
        {
            settings.Dark = Dark.IsChecked == true;
            ApplyPreferences();
            Save();
        }

        private void ApplyPreferences()
        {
            Topmost = settings.Topmost;
            Mode.Content = settings.Compact ? "\uE740" : "\uE73F";
            AutomationProperties.SetName(Mode, settings.Compact ? "Expand view" : "Compact view");
            Pin.Content = settings.Topmost ? "\uE77A" : "\uE718";
            AutomationProperties.SetName(Pin, settings.Topmost ? "Turn off always on top" : "Always on top");
            Width = settings.Compact ? 392 : 732.16;
            CompactPanel.Visibility = settings.Compact ? Visibility.Visible : Visibility.Collapsed;
            Details.Visibility = settings.Compact ? Visibility.Collapsed : Visibility.Visible;
            ListScroll.MaxHeight = Math.Max(110, SystemParameters.WorkArea.Height - 290);
            ApplyLocations();
            SetColor("Surface", "#F7FAFF", "#0C1526");
            SetColor("Ink", "#172334", "#E9F1FB");
            SetColor("Panel", "#FFFFFF", "#142034");
            SetColor("Edge", "#C5D3E6", "#364761");
            SetColor("Muted", "#526579", "#B5C4D7");
            SetColor("Accent", "#00794B", "#43E491");
            SetColor("Transition", "#E5A900", "#FFCC58");
            SetColor("Memory", "#006CBF", "#29B9FF");
            SetColor("Track", "#D9E4F1", "#38485D");
            SetColor("Logo", "#0066BB", "#269CFF");
            SetColor("Primary", "#075BC3", "#0966D8");
            SetColor("PlayTint", "#E8F8EE", "#15352E");
            SetColor("PlayEdge", "#B3DFC3", "#2C6954");
            SetColor("Stop", "#BA283B", "#FF808B");
            SetColor("ShutdownTint", "#FFF2F2", "#352333");
            SetColor("ShutdownEdge", "#EAB6B9", "#77404D");
            SetColor("Focus", "#075BC3", "#FFCC58");
            SetColor("FocusFill", "#D7E8FF", "#39465C");
            Pin.Background = (Brush)Resources[settings.Topmost ? "FocusFill" : "Panel"];
            Pin.Foreground = (Brush)Resources[settings.Topmost ? "Logo" : "Ink"];
            Gear.Background = (Brush)Resources[settingsWindow != null ? "FocusFill" : "Panel"];
        }

        private void SetColor(string key, string light, string dark)
        {
            Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(settings.Dark ? dark : light));
        }

        private async void BrowseVmrun(object sender, RoutedEventArgs args)
        {
            var picker = new OpenFileDialog { Filter = "VMware command tool (vmrun.exe)|vmrun.exe" };
            if (picker.ShowDialog(settingsWindow ?? this) == true)
                await ChangeRunnerAsync(picker.FileName);
        }

        private async void AutoVmrun(object sender, RoutedEventArgs args)
        {
            await ChangeRunnerAsync(null);
        }

        private async Task ChangeRunnerAsync(string path)
        {
            ClearNotice("action");
            if (refreshing || entries.Any(vm => !vm.CanEdit))
            {
                ShowNotice("Wait for the current VMware check to finish.");
                return;
            }

            try
            {
                runner = new Vmrun(path);
                settings.VmrunPath = path;
                VmrunLabel.Text = ((Vmrun)runner).Executable;
                VmrunStatus.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
                VmrunStatus.Text = "Checking…";
                foreach (var vm in entries)
                    vm.ResetStatus();
                Save();
                await RefreshAsync();
            }
            catch (Exception ex)
            {
                VmrunStatus.SetResourceReference(TextBlock.ForegroundProperty, "Stop");
                VmrunStatus.Text = ex.Message;
                ShowNotice(ex.Message, "vmware");
            }
        }

        private async Task SampleAsync()
        {
            if (sampling)
                return;

            sampling = true;
            try
            {
                var samples = await Task.Run(() => hostMetrics.Read());
                if (closing.IsCancellationRequested)
                    return;

                UpdateHost(samples);
                await Task.WhenAll(entries.Select(vm => vm.SampleAsync(closing.Token)));
            }
            finally
            {
                sampling = false;
            }
        }

        private void UpdateHost(MetricPoint[] samples)
        {
            var point = samples.Last();
            var cpu = point.Cpu.HasValue ? $"{point.Cpu:F0}%" : "—";
            var ram = point.RamText ?? "—";
            HostCpu.Text = "CPU   " + cpu;
            HostRam.Text = "RAM   " + ram;
            CompactCpu.Text = "Host CPU   " + cpu;
            CompactRam.Text = "Host RAM   " + ram;
            HostCpuChart.Samples = samples;
            HostRamBar.Value = point.RamPercent ?? 0;
        }

        private async Task RefreshAsync()
        {
            if (refreshing)
                return;

            refreshing = true;
            try
            {
                var service = await Task.Run(() => Workstation.AuthorizationStatus());
                if (closing.IsCancellationRequested)
                    return;
                ServiceStatus.Text = service;
                ServiceDot.Tag = service;
                if (runner == null)
                    runner = new Vmrun(settings.VmrunPath);
                VmrunLabel.Text = ((Vmrun)runner).Executable;
                bool available = true;
                if (entries.Count == 0 && VmrunStatus.Text != "Verified")
                    await runner.ListAsync();
                else if (entries.Count != 0)
                    available = await VmEntry.RefreshAsync(runner, entries);
                ToolState.Text = (settings.VmrunPath == null ? "Auto" : "Manual") + (available ? " · Ready" : " · Unavailable");
                VmrunStatus.SetResourceReference(TextBlock.ForegroundProperty, available ? "Ink" : "Stop");
                VmrunStatus.Text = available ? "Verified" : "Check VMware connection";
                if (available)
                    UpdateVmwareNotice(null);
            }
            catch (Exception ex)
            {
                VmrunLabel.Text = settings.VmrunPath ?? "Auto-detect";
                VmrunStatus.SetResourceReference(TextBlock.ForegroundProperty, "Stop");
                VmrunStatus.Text = ex.Message;
                ToolState.Text = "Unavailable";
                UpdateVmwareNotice(ex.Message);
            }
            finally
            {
                refreshing = false;
            }
        }

        private void SelectionChanged(object sender, SelectionChangedEventArgs args)
        {
            if (!loading)
                Save();
        }

        private void Save()
        {
            try
            {
                settings.Vms = entries.Select(vm => new SavedVm
                {
                    Name = vm.Name,
                    Path = vm.Path,
                    SshAlias = vm.SshAlias
                }).ToList();
                settings.Selected = Selected?.Path;
                settings.Save(file);
                ClearNotice("save");
                ClearNotice("settings");
            }
            catch (Exception ex)
            {
                ShowNotice("Could not save settings. " + ex.Message, "save");
            }
        }

        private async void Add(object sender, RoutedEventArgs args)
        {
            ClearNotice("action");
            var picker = new OpenFileDialog { Filter = "VMware virtual machine (*.vmx)|*.vmx" };
            if (picker.ShowDialog(this) != true)
                return;

            var dialog = new VmDialog(this, "Add VM", "VM name", Path.GetFileNameWithoutExtension(picker.FileName));
            if (dialog.ShowDialog() != true)
                return;

            try
            {
                var vm = SavedVm.Create(dialog.VmName, picker.FileName);
                if (entries.Any(item => string.Equals(item.Path, vm.Path, StringComparison.OrdinalIgnoreCase)))
                {
                    ShowNotice("This VM is already saved.");
                    return;
                }

                var entry = new VmEntry(vm);
                entries.Add(entry);
                Selector.SelectedItem = entry;
                await Task.WhenAll(RefreshAsync(), entry.LoadConfigurationAsync(closing.Token));
            }
            catch (Exception ex)
            {
                ShowNotice(ex.Message);
            }
        }

        private void OpenOptions(object sender, RoutedEventArgs args)
        {
            var button = (Button)sender;
            button.ContextMenu.PlacementTarget = button;
            button.ContextMenu.IsOpen = true;
        }

        private void OpenHelp(object sender, RoutedEventArgs args) => CreateHelpWindow().ShowDialog();

        internal Window CreateHelpWindow() => CreatePanelWindow("VMDeck help", new HelpContent(), 560, 600);

        private Window CreatePanelWindow(string title, FrameworkElement body, double width, double? height = null)
        {
            var dialog = new Window
            {
                Title = title, Owner = this, ShowInTaskbar = false,
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = true, Background = Brushes.Transparent,
                Width = width, MaxWidth = SystemParameters.WorkArea.Width,
                MaxHeight = SystemParameters.WorkArea.Height,
                SizeToContent = height.HasValue ? SizeToContent.Manual : SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                FontFamily = FontFamily, FontSize = FontSize
            };
            if (height.HasValue)
                dialog.Height = Math.Min(height.Value, SystemParameters.WorkArea.Height);
            dialog.Resources.MergedDictionaries.Add(Resources);
            dialog.SetResourceReference(ForegroundProperty, "Ink");
            KeyboardCues.Attach(dialog);
            var frame = new Border { CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1), Padding = new Thickness(18) };
            frame.SetResourceReference(Border.BackgroundProperty, "Surface");
            frame.SetResourceReference(Border.BorderBrushProperty, "Edge");
            var layout = new DockPanel();
            var heading = new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 16), Background = Brushes.Transparent };
            heading.MouseLeftButtonDown += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed) dialog.DragMove();
            };
            DockPanel.SetDock(heading, Dock.Top);
            layout.Children.Add(heading);
            var close = new Button { Content = "Close", HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 16, 0, 0), IsCancel = true };
            AutomationProperties.SetName(close, "Close");
            close.Click += (s, e) => dialog.Close();
            DockPanel.SetDock(close, Dock.Bottom);
            layout.Children.Add(close);
            var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            layout.Children.Add(scroll);
            frame.Child = layout;
            dialog.Content = frame;
            NameScope.SetNameScope(dialog, new NameScope());
            dialog.RegisterName("ClosePanel", close);
            dialog.RegisterName("PanelBody", body);
            dialog.Closed += (s, e) => scroll.Content = null;
            dialog.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; dialog.Close(); }
            };
            return dialog;
        }

        private void RetryGuest(object sender, RoutedEventArgs args)
        {
            (((FrameworkElement)sender).DataContext as VmEntry)?.RetryGuest();
        }

        private void ConfigureGuest(object sender, RoutedEventArgs args)
        {
            ClearNotice("action");
            var vm = (VmEntry)((MenuItem)sender).DataContext;
            var dialog = new GuestWizard(this, vm, runner);
            if (dialog.ShowDialog() != true)
                return;

            var alias = dialog.Alias;
            if (entries.Any(other => other != vm && string.Equals(other.SshAlias, alias, StringComparison.OrdinalIgnoreCase)))
            {
                ShowNotice("This SSH alias is already assigned to another VM.");
                return;
            }

            vm.SetSshAlias(alias.Length == 0 ? null : alias);
            Save();
        }

        private void Rename(object sender, RoutedEventArgs args)
        {
            ClearNotice("action");
            var vm = (VmEntry)((Button)sender).DataContext;
            var dialog = new VmDialog(this, "Rename VM", "VM name", vm.Name, rename: true);
            if (dialog.ShowDialog() == true)
            {
                vm.Rename(dialog.VmName);
                Save();
            }
        }

        private void Remove(object sender, RoutedEventArgs args)
        {
            ClearNotice("action");
            var vm = (VmEntry)((MenuItem)sender).DataContext;
            if (vm == null || !vm.CanEdit)
                return;

            var dialog = new VmDialog(this, "Delete VM entry?", "Remove " + vm.Name +
                " from VMDeck? This will not delete the VM or its files, or change its power state.", confirmation: "Remove entry");
            if (dialog.ShowDialog() != true || !vm.CanEdit)
                return;

            loading = true;
            vm.StopGuest();
            entries.Remove(vm);
            if (Selected == null)
                Selector.SelectedItem = entries.FirstOrDefault();
            loading = false;
            Save();
        }

        private void OpenWorkstation(object sender, RoutedEventArgs args)
        {
            ClearNotice("action");
            try
            {
                Workstation.Open((runner as Vmrun ?? new Vmrun(settings.VmrunPath)).Executable);
            }
            catch (Exception ex)
            {
                ShowNotice("Could not open VMware Workstation. " + ex.Message);
            }
        }

        private async void Start(object sender, RoutedEventArgs args)
        {
            await PowerAsync(((Button)sender).DataContext as VmEntry ?? Selected, true);
        }

        private async void Shutdown(object sender, RoutedEventArgs args)
        {
            var vm = ((Button)sender).DataContext as VmEntry ?? Selected;
            if (vm == null)
                return;

            var dialog = new VmDialog(this, "Shut down VM?", "Request a graceful shutdown of " +
                vm.Name + "? Save your work first.");
            if (dialog.ShowDialog() == true)
                await PowerAsync(vm, false);
        }

        private Task PowerAsync(VmEntry vm, bool start)
        {
            ClearNotice("action");
            return vm.PowerAsync(runner, start, closing.Token, TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(2));
        }

        internal void UpdateVmwareNotice(string error)
        {
            if (error == null)
                ClearNotice("vmware");
            else if (lastVmwareError != error)
                ShowNotice(error, "vmware");
            lastVmwareError = error;
        }

        internal void ShowNotice(string text, string source = "action")
        {
            if (string.IsNullOrEmpty(text))
                return;
            Notice.Text = text;
            noticeSource = source;
            noticeExpiresUtc = DateTime.UtcNow.AddSeconds(8);
            noticeTimer.Stop();
            noticeTimer.Start();
        }

        internal void ClearNotice(string source = null)
        {
            if (source != null && source != noticeSource)
                return;
            noticeTimer.Stop();
            Notice.Text = null;
            noticeSource = null;
        }

        internal void ExpireNotice(DateTime utcNow)
        {
            if (utcNow >= noticeExpiresUtc)
                ClearNotice();
        }
    }
}
