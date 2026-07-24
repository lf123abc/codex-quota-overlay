using System;
using System.Diagnostics;

namespace CodexQuotaOverlay
{
    internal static class ChatGptLauncher
    {
        public const string AppUserModelId = "OpenAI.Codex_2p2nqsd0c76g0!App";

        public static bool Launch()
        {
            try
            {
                Process process = Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "shell:AppsFolder\\" + AppUserModelId,
                    UseShellExecute = true
                });
                if (process != null)
                    process.Dispose();
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return false;
            }
        }
    }
}
