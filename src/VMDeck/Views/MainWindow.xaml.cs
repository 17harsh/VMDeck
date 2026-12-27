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
using Microsoft.VisualBasic;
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
        private bool sampling;
        private IVmrun runner;
        private bool refreshing;
        private bool loading = true;
        private VmEntry Selected => Selector.SelectedItem as VmEntry;

        public MainWindow() : this(Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "VMDeck", "settings.json"))
        {
        }

        internal MainWindow(string settingsFile)
        {
            file = settingsFile;
            InitializeComponent();
            Selector.ItemsSource = entries;
            string warning;
            settings = Settings.Load(file, out warning);
            Dark.IsChecked = settings.Dark;
            Pin.IsChecked = settings.Topmost;
            ApplyPreferences();
            if (settings.Left.HasValue)
                WindowStartupLocation = WindowStartupLocation.Manual;
            Notice.Text = warning;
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
            await RefreshAsync();
        }

        private void OnClosed(object sender, EventArgs args)
        {
            if (tray != null)
            {
                Save();
                tray.Visible = false;
                tray.ContextMenuStrip.Dispose();
                tray.Dispose();
            }
            timer.Stop();
            metricsTimer.Stop();
            closing.Cancel();
        }

        private void CreateTray()
        {
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Show", null, (s, e) => ShowWidget());
            menu.Items.Add("Hide", null, (s, e) => Hide());
            menu.Items.Add("Exit", null, (s, e) => Close());
            tray = new Forms.NotifyIcon
            {
                Text = "VMDeck",
                Icon = System.Drawing.SystemIcons.Application,
                ContextMenuStrip = menu,
                Visible = true
            };
            tray.DoubleClick += (s, e) => ShowWidget();
        }

        private void ShowWidget()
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
        private void ExitWidget(object sender, RoutedEventArgs args) => Close();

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

        private void PreferencesChanged(object sender, RoutedEventArgs args)
        {
            settings.Dark = Dark.IsChecked == true;
            settings.Topmost = Pin.IsChecked == true;
            ApplyPreferences();
            Save();
        }

        private void ApplyPreferences()
        {
            Topmost = settings.Topmost;
            Mode.Content = settings.Compact ? "Expand" : "Compact";
            Details.Visibility = settings.Compact ? Visibility.Collapsed : Visibility.Visible;
            VmrunLabel.Text = settings.VmrunPath ?? "vmrun.exe · Auto";
            SetColor("Surface", "#F8FAFC", "#18202B");
            SetColor("Ink", "#172334", "#E9F1FB");
            SetColor("Panel", "#EAF0F6", "#253242");
            SetColor("Edge", "#CED8E3", "#45556A");
            SetColor("Muted", "#526579", "#B5C4D7");
            SetColor("Accent", "#006C70", "#61DED1");
            SetColor("Memory", "#6645AF", "#BCABFF");
        }

        private void SetColor(string key, string light, string dark)
        {
            Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(settings.Dark ? dark : light));
        }

        private async void BrowseVmrun(object sender, RoutedEventArgs args)
        {
            var picker = new OpenFileDialog { Filter = "VMware command tool (vmrun.exe)|vmrun.exe" };
            if (picker.ShowDialog(this) == true)
                await ChangeRunnerAsync(picker.FileName);
        }

        private async void AutoVmrun(object sender, RoutedEventArgs args)
        {
            await ChangeRunnerAsync(null);
        }

        private async Task ChangeRunnerAsync(string path)
        {
            if (refreshing || entries.Any(vm => !vm.CanEdit))
            {
                Notice.Text = "Wait for the current VMware check to finish.";
                return;
            }

            try
            {
                runner = new Vmrun(path);
                settings.VmrunPath = path;
                VmrunLabel.Text = path ?? "vmrun.exe · Auto";
                foreach (var vm in entries)
                    vm.ResetStatus();
                Save();
                await RefreshAsync();
            }
            catch (Exception ex)
            {
                Notice.Text = ex.Message;
            }
        }

        private async Task SampleAsync()
        {
            if (sampling)
                return;

            sampling = true;
            try
            {
                await Task.WhenAll(entries.Select(vm => vm.SampleAsync(closing.Token)));
            }
            finally
            {
                sampling = false;
            }
        }

        private async Task RefreshAsync()
        {
            if (refreshing || entries.Count == 0)
                return;

            refreshing = true;
            try
            {
                if (runner == null)
                    runner = new Vmrun(settings.VmrunPath);
                await VmEntry.RefreshAsync(runner, entries);
            }
            catch (Exception ex)
            {
                Notice.Text = ex.Message;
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
                settings.Vms = entries.Select(vm => new SavedVm { Name = vm.Name, Path = vm.Path }).ToList();
                settings.Selected = Selected?.Path;
                settings.Save(file);
                Notice.Text = null;
            }
            catch (Exception ex)
            {
                Notice.Text = "Could not save settings. " + ex.Message;
            }
        }

        private async void Add(object sender, RoutedEventArgs args)
        {
            var picker = new OpenFileDialog { Filter = "VMware virtual machine (*.vmx)|*.vmx" };
            if (picker.ShowDialog(this) != true)
                return;

            var name = Interaction.InputBox("VM name", "Add VM", Path.GetFileNameWithoutExtension(picker.FileName));
            if (string.IsNullOrWhiteSpace(name))
                return;

            try
            {
                var vm = SavedVm.Create(name, picker.FileName);
                if (entries.Any(item => string.Equals(item.Path, vm.Path, StringComparison.OrdinalIgnoreCase)))
                {
                    Notice.Text = "This VM is already saved.";
                    return;
                }

                var entry = new VmEntry(vm);
                entries.Add(entry);
                Selector.SelectedItem = entry;
                await RefreshAsync();
            }
            catch (Exception ex)
            {
                Notice.Text = ex.Message;
            }
        }

        private void Rename(object sender, RoutedEventArgs args)
        {
            var vm = Selected;
            var name = Interaction.InputBox("VM name", "Rename VM", vm.Name);
            if (string.IsNullOrWhiteSpace(name))
                return;

            vm.Rename(name.Trim());
            Save();
        }

        private void Remove(object sender, RoutedEventArgs args)
        {
            var vm = Selected;
            if (vm == null || !vm.CanEdit)
                return;

            loading = true;
            entries.Remove(vm);
            Selector.SelectedItem = entries.FirstOrDefault();
            loading = false;
            Save();
        }

        private async void Start(object sender, RoutedEventArgs args)
        {
            await PowerAsync(Selected, true);
        }

        private async void Shutdown(object sender, RoutedEventArgs args)
        {
            var vm = Selected;
            if (vm != null && MessageBox.Show(this, "Request graceful shutdown of " + vm.Name +
                "? Save your work first.", "Shutdown", MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                await PowerAsync(vm, false);
        }

        private Task PowerAsync(VmEntry vm, bool start)
        {
            return vm.PowerAsync(runner, start, closing.Token, TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(2));
        }
    }
}
