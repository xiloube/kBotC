using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace kBot
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // Physical pixels everywhere: the macro records real screen coordinates.
            try
            {
                Native.SetProcessDPIAware();
            }
            catch
            {
                // ignore
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                float scale = g.DpiX / 96f;
                if (scale <= 0)
                    scale = 1f;
                Theme.ScaleFactor = scale;
            }

            bool created;
            using (Mutex mutex = new Mutex(true, "kBot_SingleInstance_203A18F3", out created))
            {
                if (!created)
                {
                    MessageBox.Show("kBot is already running.", "kBot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                bool noSplash = args != null && Array.IndexOf(args, "--no-splash") >= 0;
                if (!noSplash)
                {
                    using (SplashForm splash = new SplashForm())
                        splash.ShowDialog();
                }

                Application.Run(new MainForm());
                GC.KeepAlive(mutex);
            }
        }
    }
}
