using System;
using System.Threading;
using System.Windows.Forms;

namespace CodexQuotaOverlay
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\CodexQuotaOverlay", out createdNew))
            {
                if (!createdNew)
                    return;

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                Application.Run(new TrayApplicationContext());
            }
        }
    }
}
