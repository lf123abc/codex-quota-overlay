using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace CodexQuotaOverlay
{
    internal sealed class AppSettings
    {
        public const int CurrentSettingsVersion = 2;

        public int SettingsVersion { get; set; }
        public double Opacity { get; set; }
        public bool LockPosition { get; set; }
        public int[] AlertThresholds { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public bool HasSavedPosition { get; set; }
        public bool PauseProcessLink { get; set; }

        public static AppSettings CreateDefault()
        {
            return new AppSettings
            {
                SettingsVersion = CurrentSettingsVersion,
                Opacity = 0.94,
                LockPosition = false,
                AlertThresholds = CreateDefaultAlertThresholds(),
                X = 0,
                Y = 0,
                HasSavedPosition = false,
                PauseProcessLink = false
            };
        }

        public void Normalize()
        {
            int loadedSettingsVersion = SettingsVersion;
            Opacity = Math.Max(0.5, Math.Min(1.0, Opacity));
            IEnumerable<int> thresholds = AlertThresholds ?? new int[0];
            AlertThresholds = thresholds
                .Where(value => value >= 1 && value <= 99)
                .Distinct()
                .OrderByDescending(value => value)
                .ToArray();
            if (AlertThresholds.Length == 0)
            {
                AlertThresholds = CreateDefaultAlertThresholds();
            }
            else if (loadedSettingsVersion < CurrentSettingsVersion &&
                AlertThresholds.SequenceEqual(new[] { 20, 10, 5 }))
            {
                AlertThresholds = CreateDefaultAlertThresholds();
            }

            SettingsVersion = CurrentSettingsVersion;
        }

        private static int[] CreateDefaultAlertThresholds()
        {
            return new[] { 70, 50, 20, 10, 3 };
        }
    }

    internal static class SettingsStore
    {
        public static string DefaultPath
        {
            get
            {
                return PathForInstallDirectory(
                    AppDomain.CurrentDomain.BaseDirectory);
            }
        }

        public static string PathForInstallDirectory(string installDirectory)
        {
            if (string.IsNullOrWhiteSpace(installDirectory))
                throw new ArgumentException(
                    "An install directory is required.",
                    "installDirectory");
            return Path.Combine(installDirectory, "settings.json");
        }

        public static AppSettings Load(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return AppSettings.CreateDefault();

            try
            {
                if (new FileInfo(path).Length > 64 * 1024)
                    return AppSettings.CreateDefault();
                string json = File.ReadAllText(path, Encoding.UTF8);
                AppSettings settings =
                    new JavaScriptSerializer().Deserialize<AppSettings>(json);
                if (settings == null)
                    return AppSettings.CreateDefault();
                int loadedSettingsVersion = settings.SettingsVersion;
                settings.Normalize();
                if (loadedSettingsVersion < AppSettings.CurrentSettingsVersion)
                {
                    try
                    {
                        Save(path, settings);
                    }
                    catch (IOException)
                    {
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                }
                return settings;
            }
            catch (Exception)
            {
                return AppSettings.CreateDefault();
            }
        }

        public static void Save(string path, AppSettings settings)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("A settings path is required.", "path");
            if (settings == null)
                throw new ArgumentNullException("settings");

            settings.Normalize();
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            string temporaryPath = path + ".tmp";
            string json = new JavaScriptSerializer().Serialize(settings);
            File.WriteAllText(temporaryPath, json, new UTF8Encoding(false));

            if (File.Exists(path))
            {
                string backupPath = path + ".bak";
                File.Replace(temporaryPath, path, backupPath, true);
                try
                {
                    File.Delete(backupPath);
                }
                catch (IOException)
                {
                }
            }
            else
            {
                File.Move(temporaryPath, path);
            }
        }
    }
}
