using System;
using System.Diagnostics;

namespace CodexQuotaOverlay
{
    internal static class ProcessDetector
    {
        public static bool IsCodexRunning()
        {
            return AnyMatchingProcess("codex") || AnyMatchingProcess("ChatGPT");
        }

        public static bool IsCodexProcess(string processName, string executablePath)
        {
            if (!string.Equals(processName, "codex", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(processName, "ChatGPT", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return !string.IsNullOrEmpty(executablePath) &&
                executablePath.IndexOf(
                    "OpenAI.Codex_",
                    StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool AnyMatchingProcess(string processName)
        {
            Process[] processes;
            try
            {
                processes = Process.GetProcessesByName(processName);
            }
            catch (InvalidOperationException)
            {
                return false;
            }

            foreach (Process process in processes)
            {
                using (process)
                {
                    try
                    {
                        string path = process.MainModule == null
                            ? null
                            : process.MainModule.FileName;
                        if (IsCodexProcess(process.ProcessName, path))
                            return true;
                    }
                    catch (System.ComponentModel.Win32Exception)
                    {
                    }
                    catch (InvalidOperationException)
                    {
                    }
                }
            }

            return false;
        }
    }
}
