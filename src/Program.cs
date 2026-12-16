using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace GamePresence
{
    internal static class Program
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")]
        private static extern bool ShowWindowAsync(IntPtr window, int command);

        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool first;
            using (var instance = new Mutex(false, @"Local\GamePresence.MainWindow", out first))
            {
                if (!first)
                {
                    var window = FindWindow(null, "Game Presence");
                    if (window != IntPtr.Zero)
                    {
                        ShowWindowAsync(window, 9); // SW_RESTORE
                        SetForegroundWindow(window);
                    }
                    return;
                }
                using (var window = new MainWindow())
                    Application.Run(window);
            }
        }
    }
}
