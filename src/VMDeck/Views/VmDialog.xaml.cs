using System.Windows;
using System.Windows.Input;

namespace VMDeck.Views
{
    public partial class VmDialog : Window
    {
        private bool invalidName;
        internal VmDialog(Window owner, string title, string prompt, string name = null, bool rename = false, string confirmation = "Shutdown")
        {
            InitializeComponent();
            KeyboardCues.Attach(this, initialOnly: true);
            KeyboardCues.SetVisible(this, true);
            PreviewKeyDown += OnDialogKeyDown;
            Owner = owner;
            Resources.MergedDictionaries.Add(owner.Resources);
            Title = title;
            Prompt.Text = prompt;
            Input.TextChanged += (s, e) =>
            {
                if (invalidName && VmName.Length > 0)
                {
                    invalidName = false;
                    Prompt.Text = prompt;
                    Prompt.ClearValue(System.Windows.Controls.TextBlock.ForegroundProperty);
                }
            };
            if (name == null)
            {
                Input.Visibility = Visibility.Collapsed;
                Accept.Content = confirmation;
                Accept.IsDefault = false;
                Cancel.IsDefault = true;
                Accept.Style = (Style)FindResource("Shutdown");
                Loaded += (s, e) => Cancel.Focus();
            }
            else
            {
                Accept.Style = (Style)FindResource("Power");
                if (rename)
                {
                    Accept.Content = "OK";
                }
                Input.Text = name;
                Loaded += (s, e) =>
                {
                    Input.Focus();
                    Input.SelectAll();
                };
            }
        }

        private void OnDialogKeyDown(object sender, KeyEventArgs args)
        {
            if (args.Key != Key.Escape && (args.Key != Key.Enter || Input.Visibility != Visibility.Collapsed))
                return;

            args.Handled = true;
            DialogResult = args.Key == Key.Enter && Accept.IsKeyboardFocused;
        }

        internal string VmName => Input.Text.Trim();

        private void Drag(object sender, MouseButtonEventArgs args)
        {
            if (args.LeftButton == MouseButtonState.Pressed)
                DragMove();
        }

        private void Confirm(object sender, RoutedEventArgs args)
        {
            if (Input.IsVisible && VmName.Length == 0)
            {
                invalidName = true;
                Prompt.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "Stop");
                Prompt.Text = "Enter a VM name.";
                Input.Focus();
                return;
            }

            DialogResult = true;
        }
    }
}
