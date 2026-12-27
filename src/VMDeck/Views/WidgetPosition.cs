using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Interop;

namespace VMDeck.Views
{
    internal static class WidgetPosition
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Bounds
        {
            internal int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out Bounds bounds);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

        private static int FitAxis(int position, int min, int max, int? previous)
        {
            const int snapDistance = 20;
            if (!previous.HasValue)
                return Math.Max(min, Math.Min(position, max));

            // Compare with the last displayed position so a pull away releases immediately.
            if (previous > position && Math.Abs(position - min) <= snapDistance)
                return min;
            if (previous < position && Math.Abs(max - position) <= snapDistance)
                return max;
            return position;
        }

        internal static Point Fit(Rectangle window, Rectangle area, Point? previous)
        {
            int right = Math.Max(area.Left, area.Right - window.Width);
            int bottom = Math.Max(area.Top, area.Bottom - window.Height);
            return new Point(FitAxis(window.Left, area.Left, right, previous?.X),
                FitAxis(window.Top, area.Top, bottom, previous?.Y));
        }

        internal static HwndSourceHook DragHook(Point previous)
        {
            return (IntPtr handle, int message, IntPtr wParam, IntPtr lParam, ref bool handled) =>
            {
                const int wmMoving = 0x0216;
                if (message != wmMoving || lParam == IntPtr.Zero)
                    return IntPtr.Zero;

                var bounds = Marshal.PtrToStructure<Bounds>(lParam);
                var window = Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
                previous = Fit(window, Screen.FromRectangle(window).WorkingArea, previous);
                bounds.Left = previous.X;
                bounds.Top = previous.Y;
                bounds.Right = previous.X + window.Width;
                bounds.Bottom = previous.Y + window.Height;
                Marshal.StructureToPtr(bounds, lParam, false);
                handled = true;
                return new IntPtr(1);
            };
        }

        internal static Point? Place(IntPtr handle, int? left, int? top)
        {
            Bounds bounds;
            if (!GetWindowRect(handle, out bounds))
                return null;

            var window = new Rectangle(left ?? bounds.Left, top ?? bounds.Top,
                bounds.Right - bounds.Left, bounds.Bottom - bounds.Top);
            var point = Fit(window, Screen.FromRectangle(window).WorkingArea, null);
            const uint moveOnly = 0x0001 | 0x0004 | 0x0010;
            if ((point.X != bounds.Left || point.Y != bounds.Top) &&
                !SetWindowPos(handle, IntPtr.Zero, point.X, point.Y, 0, 0, moveOnly))
                return null;

            return point;
        }
    }
}
