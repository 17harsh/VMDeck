using System;
using VMDeck.Views;

namespace VMDeck.Tests
{
    internal static class Program
    {
        [STAThread]
        private static int Main()
        {
            var window = new MainWindow();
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
                window.Close();
            }
        }
    }
}
