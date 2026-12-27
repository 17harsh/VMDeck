using System.Windows;
using System.Windows.Input;

namespace VMDeck.Views
{
    internal static class KeyboardCues
    {
        public static readonly DependencyProperty VisibleProperty = DependencyProperty.RegisterAttached(
            "Visible", typeof(bool), typeof(KeyboardCues),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

        public static bool GetVisible(DependencyObject element) => (bool)element.GetValue(VisibleProperty);
        public static void SetVisible(DependencyObject element, bool visible) => element.SetValue(VisibleProperty, visible);

        internal static void Attach(Window window, bool initialOnly = false)
        {
            window.PreviewKeyDown += (s, e) =>
            {
                if (initialOnly)
                    SetVisible(window, false);
                else if (e.Key == Key.Tab || e.Key == Key.Up || e.Key == Key.Down ||
                    e.Key == Key.Left || e.Key == Key.Right)
                    SetVisible(window, true);
            };
            window.PreviewMouseDown += (s, e) =>
            {
                if (!initialOnly && GetVisible(window))
                    Keyboard.ClearFocus();
                SetVisible(window, false);
            };
            window.Deactivated += (s, e) => SetVisible(window, false);
        }
    }
}
