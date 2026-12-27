using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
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
        }

        private async void OnLoaded(object sender, RoutedEventArgs args)
        {
            string warning;
            var settings = Settings.Load(file, out warning);
            Notice.Text = warning;
            foreach (var vm in settings.Vms)
                entries.Add(new VmEntry(vm));

            Selector.SelectedItem = entries.FirstOrDefault(vm =>
                string.Equals(vm.Path, settings.Selected, StringComparison.OrdinalIgnoreCase))
                ?? entries.FirstOrDefault();
            loading = false;
            timer.Tick += async (s, e) => await RefreshAsync();
            timer.Start();
            metricsTimer.Tick += async (s, e) => await SampleAsync();
            metricsTimer.Start();
            await RefreshAsync();
        }

        private void OnClosed(object sender, EventArgs args)
        {
            timer.Stop();
            metricsTimer.Stop();
            closing.Cancel();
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
                    runner = new Vmrun();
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
                new Settings
                {
                    Vms = entries.Select(vm => new SavedVm { Name = vm.Name, Path = vm.Path }).ToList(),
                    Selected = Selected?.Path
                }.Save(file);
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
