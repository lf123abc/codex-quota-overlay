using System;
using System.Drawing;
using System.IO;
using System.Threading;
using CodexQuotaOverlay;

internal static class QuotaCoreTests
{
    private static int _failed;
    private static int _passed;

    private static void Main()
    {
        Run("parses primary quota window", ParsesPrimaryQuotaWindow);
        Run("selects the most constrained window", SelectsMostConstrainedWindow);
        Run("recognizes unlimited quota", RecognizesUnlimitedQuota);
        Run("preserves credit balance", PreservesCreditBalance);
        Run("reports reached limits", ReportsReachedLimits);
        Run("rejects malformed and partial JSON", RejectsMalformedJson);
        Run("clamps percentages", ClampsPercentages);
        Run("does not reset expired data to 100 percent", DoesNotResetExpiredData);
        Run("scanner selects newest valid event across sessions", ScannerSelectsNewestEvent);
        Run("scanner ignores partial trailing writes", ScannerIgnoresPartialTrailingWrite);
        Run("scanner releases session files", ScannerReleasesFiles);
        Run("settings round trip without external dependencies", SettingsRoundTrip);
        Run("presentation labels stale and expired data honestly", PresentationLabelsDataState);
        Run("alert tracker notifies once per reset window", AlertTrackerNotifiesOnce);
        Run("Codex process path matching is conservative", CodexProcessPathMatchingIsConservative);
        Run("threshold input validates and sorts values", ThresholdInputValidatesAndSortsValues);
        Run("session watcher reports writes within two seconds", SessionWatcherReportsWritesPromptly);
        Run("session watcher refreshes while a log is still streaming", SessionWatcherRefreshesDuringContinuousWrites);
        Run("white theme palette keeps text readable", WhiteThemePaletteKeepsTextReadable);
        Run("periodic fallback refresh is due once per minute", PeriodicFallbackRefreshIsDueOncePerMinute);
        Run("parser rejects non-finite percentages", ParserRejectsNonFinitePercentages);
        Run("settings reject oversized files", SettingsRejectOversizedFiles);

        Console.WriteLine();
        Console.WriteLine("Passed: {0}; Failed: {1}", _passed, _failed);
        Environment.ExitCode = _failed == 0 ? 0 : 1;
    }

    private static void ParsesPrimaryQuotaWindow()
    {
        QuotaSnapshot snapshot;
        bool ok = QuotaParser.TryParseEventLine(
            "{\"timestamp\":\"2026-07-23T02:49:00Z\",\"type\":\"event_msg\",\"payload\":{\"type\":\"token_count\",\"rate_limits\":{\"limit_id\":\"codex\",\"primary\":{\"used_percent\":45.0,\"window_minutes\":10080,\"resets_at\":1785283033},\"secondary\":null,\"credits\":{\"has_credits\":false,\"unlimited\":false,\"balance\":\"0\"}}}}",
            out snapshot);

        Assert.True(ok);
        Assert.Equal(55.0, snapshot.RemainingPercent, 0.001);
        Assert.Equal(10080, snapshot.EffectiveWindow.WindowMinutes);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1785283033), snapshot.EffectiveWindow.ResetsAt);
        Assert.Equal(DateTimeOffset.Parse("2026-07-23T02:49:00Z"), snapshot.SourceTimestamp);
    }

    private static void SelectsMostConstrainedWindow()
    {
        QuotaSnapshot snapshot;
        bool ok = QuotaParser.TryParseEventLine(
            "{\"timestamp\":\"2026-07-23T02:49:00Z\",\"type\":\"event_msg\",\"payload\":{\"rate_limits\":{\"primary\":{\"used_percent\":20,\"window_minutes\":300,\"resets_at\":1784800000},\"secondary\":{\"used_percent\":92,\"window_minutes\":10080,\"resets_at\":1785400000}}}}",
            out snapshot);

        Assert.True(ok);
        Assert.Equal(8.0, snapshot.RemainingPercent, 0.001);
        Assert.Equal(10080, snapshot.EffectiveWindow.WindowMinutes);
        Assert.Equal(2, snapshot.Windows.Count);
    }

    private static void RecognizesUnlimitedQuota()
    {
        QuotaSnapshot snapshot;
        bool ok = QuotaParser.TryParseEventLine(
            "{\"timestamp\":\"2026-07-23T02:49:00Z\",\"type\":\"event_msg\",\"payload\":{\"rate_limits\":{\"primary\":null,\"credits\":{\"has_credits\":false,\"unlimited\":true,\"balance\":\"0\"}}}}",
            out snapshot);

        Assert.True(ok);
        Assert.True(snapshot.Unlimited);
        Assert.Equal(QuotaState.Unlimited, snapshot.GetState(DateTimeOffset.UtcNow));
    }

    private static void PreservesCreditBalance()
    {
        QuotaSnapshot snapshot;
        bool ok = QuotaParser.TryParseEventLine(
            "{\"timestamp\":\"2026-07-23T02:49:00Z\",\"type\":\"event_msg\",\"payload\":{\"rate_limits\":{\"primary\":{\"used_percent\":50,\"window_minutes\":60,\"resets_at\":1784800000},\"credits\":{\"has_credits\":true,\"unlimited\":false,\"balance\":\"12.50\"}}}}",
            out snapshot);

        Assert.True(ok);
        Assert.True(snapshot.HasCredits);
        Assert.Equal("12.50", snapshot.CreditBalance);
    }

    private static void ReportsReachedLimits()
    {
        QuotaSnapshot snapshot;
        bool ok = QuotaParser.TryParseEventLine(
            "{\"timestamp\":\"2026-07-23T02:49:00Z\",\"type\":\"event_msg\",\"payload\":{\"rate_limits\":{\"primary\":{\"used_percent\":100,\"window_minutes\":60,\"resets_at\":1984800000},\"rate_limit_reached_type\":\"primary\",\"spend_control_reached\":false}}}",
            out snapshot);

        Assert.True(ok);
        Assert.Equal(QuotaState.Reached, snapshot.GetState(DateTimeOffset.UtcNow));
    }

    private static void RejectsMalformedJson()
    {
        QuotaSnapshot snapshot;
        Assert.False(QuotaParser.TryParseEventLine("{\"payload\":{\"rate_limits\":", out snapshot));
        Assert.False(QuotaParser.TryParseEventLine("{\"payload\":{\"type\":\"token_count\"}}", out snapshot));
        Assert.False(QuotaParser.TryParseEventLine("", out snapshot));
    }

    private static void ClampsPercentages()
    {
        QuotaSnapshot snapshot;
        bool ok = QuotaParser.TryParseEventLine(
            "{\"timestamp\":\"2026-07-23T02:49:00Z\",\"type\":\"event_msg\",\"payload\":{\"rate_limits\":{\"primary\":{\"used_percent\":140,\"window_minutes\":60,\"resets_at\":1984800000}}}}",
            out snapshot);

        Assert.True(ok);
        Assert.Equal(0.0, snapshot.RemainingPercent, 0.001);
    }

    private static void DoesNotResetExpiredData()
    {
        QuotaSnapshot snapshot;
        bool ok = QuotaParser.TryParseEventLine(
            "{\"timestamp\":\"2026-07-23T02:49:00Z\",\"type\":\"event_msg\",\"payload\":{\"rate_limits\":{\"primary\":{\"used_percent\":45,\"window_minutes\":60,\"resets_at\":100}}}}",
            out snapshot);

        Assert.True(ok);
        Assert.Equal(QuotaState.AwaitingRefresh, snapshot.GetState(DateTimeOffset.UtcNow));
        Assert.Equal(55.0, snapshot.RemainingPercent, 0.001);
    }

    private static void ScannerSelectsNewestEvent()
    {
        string root = CreateTempDirectory();
        try
        {
            string first = Path.Combine(root, "2026", "07", "22");
            string second = Path.Combine(root, "2026", "07", "23");
            Directory.CreateDirectory(first);
            Directory.CreateDirectory(second);
            File.WriteAllText(
                Path.Combine(first, "rollout-old.jsonl"),
                EventLine("2026-07-22T02:00:00Z", 10) + Environment.NewLine);
            File.WriteAllText(
                Path.Combine(second, "rollout-new.jsonl"),
                EventLine("2026-07-23T02:00:00Z", 70) + Environment.NewLine);

            QuotaSnapshot snapshot = SessionScanner.FindLatestSnapshot(root);

            Assert.NotNull(snapshot);
            Assert.Equal(30.0, snapshot.RemainingPercent, 0.001);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void ScannerIgnoresPartialTrailingWrite()
    {
        string root = CreateTempDirectory();
        try
        {
            Directory.CreateDirectory(root);
            string file = Path.Combine(root, "rollout-test.jsonl");
            File.WriteAllText(
                file,
                EventLine("2026-07-23T02:00:00Z", 40) +
                Environment.NewLine +
                "{\"timestamp\":\"2026-07-23T03:00:00Z\",\"payload\":{\"rate_limits\":");

            QuotaSnapshot snapshot = SessionScanner.FindLatestSnapshot(root);

            Assert.NotNull(snapshot);
            Assert.Equal(60.0, snapshot.RemainingPercent, 0.001);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void ScannerReleasesFiles()
    {
        string root = CreateTempDirectory();
        try
        {
            string file = Path.Combine(root, "rollout-test.jsonl");
            File.WriteAllText(file, EventLine("2026-07-23T02:00:00Z", 40));

            Assert.NotNull(SessionScanner.FindLatestSnapshot(root));
            using (FileStream stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.True(stream.Length > 0);
            }
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void SettingsRoundTrip()
    {
        string root = CreateTempDirectory();
        try
        {
            string path = Path.Combine(root, "settings.json");
            AppSettings settings = AppSettings.CreateDefault();
            settings.Opacity = 0.72;
            settings.LockPosition = true;
            settings.AlertThresholds = new[] { 25, 12, 4 };
            settings.X = 120;
            settings.Y = 240;

            SettingsStore.Save(path, settings);
            AppSettings loaded = SettingsStore.Load(path);

            Assert.Equal(0.72, loaded.Opacity, 0.001);
            Assert.True(loaded.LockPosition);
            Assert.Equal(25, loaded.AlertThresholds[0]);
            Assert.Equal(120, loaded.X);
            Assert.Equal(240, loaded.Y);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void PresentationLabelsDataState()
    {
        QuotaSnapshot snapshot;
        Assert.True(QuotaParser.TryParseEventLine(
            "{\"timestamp\":\"2026-07-23T02:49:00Z\",\"type\":\"event_msg\",\"payload\":{\"rate_limits\":{\"primary\":{\"used_percent\":45,\"window_minutes\":60,\"resets_at\":1984800000}}}}",
            out snapshot));

        QuotaDisplayModel stale = QuotaPresentation.Create(
            snapshot,
            DateTimeOffset.Parse("2026-07-23T03:20:00Z"));
        Assert.Equal("剩余 55%", stale.Headline);
        Assert.True(stale.StatusText.StartsWith("上次数据"));

        QuotaDisplayModel expired = QuotaPresentation.Create(
            snapshot,
            DateTimeOffset.Parse("2035-01-01T00:00:00Z"));
        Assert.Equal("等待 Codex 刷新", expired.CountdownText);
    }

    private static void AlertTrackerNotifiesOnce()
    {
        AlertTracker tracker = new AlertTracker(new[] { 20, 10, 5 });
        DateTimeOffset reset = DateTimeOffset.Parse("2026-07-29T00:00:00Z");

        Assert.Equal(20, tracker.GetNewThreshold(18.0, reset));
        Assert.Equal(0, tracker.GetNewThreshold(17.0, reset));
        Assert.Equal(10, tracker.GetNewThreshold(9.0, reset));
        Assert.Equal(5, tracker.GetNewThreshold(4.0, reset));
        Assert.Equal(0, tracker.GetNewThreshold(3.0, reset));
        Assert.Equal(20, tracker.GetNewThreshold(18.0, reset.AddDays(7)));
    }

    private static void CodexProcessPathMatchingIsConservative()
    {
        Assert.True(ProcessDetector.IsCodexProcess(
            "codex",
            @"C:\Program Files\WindowsApps\OpenAI.Codex_26.715.9079.0_x64__2p2nqsd0c76g0\app\resources\codex.exe"));
        Assert.True(ProcessDetector.IsCodexProcess(
            "ChatGPT",
            @"C:\Program Files\WindowsApps\OpenAI.Codex_26.715.9079.0_x64__2p2nqsd0c76g0\app\ChatGPT.exe"));
        Assert.False(ProcessDetector.IsCodexProcess(
            "codex",
            @"C:\Tools\unrelated\codex.exe"));
        Assert.False(ProcessDetector.IsCodexProcess(
            "notepad",
            @"C:\Windows\notepad.exe"));
    }

    private static void ThresholdInputValidatesAndSortsValues()
    {
        int[] values;
        Assert.True(ThresholdDialog.TryParse("5, 20,10,10", out values));
        Assert.Equal(3, values.Length);
        Assert.Equal(20, values[0]);
        Assert.Equal(10, values[1]);
        Assert.Equal(5, values[2]);
        Assert.False(ThresholdDialog.TryParse("0,10", out values));
        Assert.False(ThresholdDialog.TryParse("abc", out values));
    }

    private static void SessionWatcherReportsWritesPromptly()
    {
        string root = CreateTempDirectory();
        string nested = Path.Combine(root, "2026", "07", "23");
        Directory.CreateDirectory(nested);
        try
        {
            using (AutoResetEvent changed = new AutoResetEvent(false))
            using (SessionWatcher watcher = new SessionWatcher(root, delegate { changed.Set(); }))
            {
                watcher.Start();
                File.WriteAllText(
                    Path.Combine(nested, "rollout-watch.jsonl"),
                    EventLine("2026-07-23T02:00:00Z", 40));
                Assert.True(changed.WaitOne(TimeSpan.FromSeconds(2)));
            }
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void SessionWatcherRefreshesDuringContinuousWrites()
    {
        string root = CreateTempDirectory();
        string file = Path.Combine(root, "rollout-streaming.jsonl");
        File.WriteAllText(file, EventLine("2026-07-23T02:00:00Z", 40) + Environment.NewLine);
        Thread writer = null;
        try
        {
            using (AutoResetEvent changed = new AutoResetEvent(false))
            using (SessionWatcher watcher = new SessionWatcher(root, delegate { changed.Set(); }))
            {
                watcher.Start();
                writer = new Thread(
                    new ThreadStart(
                    delegate
                    {
                        for (int index = 0; index < 12; index++)
                        {
                            File.AppendAllText(
                                file,
                                EventLine("2026-07-23T02:00:01Z", 41 + index) +
                                Environment.NewLine);
                            Thread.Sleep(40);
                        }
                    }));
                writer.IsBackground = true;
                writer.Start();

                Assert.True(changed.WaitOne(TimeSpan.FromMilliseconds(300)));
                writer.Join();
                writer = null;
            }
        }
        finally
        {
            if (writer != null)
                writer.Join();
            Directory.Delete(root, true);
        }
    }

    private static void ParserRejectsNonFinitePercentages()
    {
        QuotaSnapshot snapshot;
        Assert.False(QuotaParser.TryParseEventLine(
            "{\"timestamp\":\"2026-07-23T02:49:00Z\",\"type\":\"event_msg\",\"payload\":{\"rate_limits\":{\"primary\":{\"used_percent\":\"NaN\",\"window_minutes\":60,\"resets_at\":1984800000}}}}",
            out snapshot));
        Assert.False(QuotaParser.TryParseEventLine(
            "{\"timestamp\":\"2026-07-23T02:49:00Z\",\"type\":\"event_msg\",\"payload\":{\"rate_limits\":{\"primary\":{\"used_percent\":\"Infinity\",\"window_minutes\":60,\"resets_at\":1984800000}}}}",
            out snapshot));
    }

    private static void WhiteThemePaletteKeepsTextReadable()
    {
        Assert.Equal(Color.White, OverlayPalette.Surface);
        Assert.True(ContrastRatio(OverlayPalette.PrimaryText, OverlayPalette.Surface) >= 4.5);
        Assert.True(ContrastRatio(OverlayPalette.SecondaryText, OverlayPalette.Surface) >= 4.5);
        Assert.True(ContrastRatio(OverlayPalette.Healthy, OverlayPalette.Surface) >= 4.5);
        Assert.True(ContrastRatio(OverlayPalette.Warning, OverlayPalette.Surface) >= 4.5);
        Assert.True(ContrastRatio(OverlayPalette.Critical, OverlayPalette.Surface) >= 4.5);
    }

    private static double ContrastRatio(Color first, Color second)
    {
        double firstLuminance = RelativeLuminance(first);
        double secondLuminance = RelativeLuminance(second);
        return (Math.Max(firstLuminance, secondLuminance) + 0.05) /
            (Math.Min(firstLuminance, secondLuminance) + 0.05);
    }

    private static double RelativeLuminance(Color color)
    {
        return 0.2126 * LinearChannel(color.R) +
            0.7152 * LinearChannel(color.G) +
            0.0722 * LinearChannel(color.B);
    }

    private static double LinearChannel(byte value)
    {
        double channel = value / 255.0;
        return channel <= 0.03928
            ? channel / 12.92
            : Math.Pow((channel + 0.055) / 1.055, 2.4);
    }

    private static void PeriodicFallbackRefreshIsDueOncePerMinute()
    {
        DateTimeOffset start = DateTimeOffset.Parse("2026-07-23T08:00:00Z");
        PeriodicRefreshSchedule schedule = new PeriodicRefreshSchedule(start);

        Assert.False(schedule.IsDue(start.AddSeconds(59)));
        Assert.True(schedule.IsDue(start.AddMinutes(1)));
        Assert.False(schedule.IsDue(start.AddMinutes(1).AddSeconds(59)));
        Assert.True(schedule.IsDue(start.AddMinutes(2)));
    }

    private static void SettingsRejectOversizedFiles()
    {
        string root = CreateTempDirectory();
        try
        {
            string path = Path.Combine(root, "settings.json");
            File.WriteAllText(
                path,
                new string(' ', 70 * 1024) +
                "{\"Opacity\":0.7,\"AlertThresholds\":[20,10,5]}");

            AppSettings loaded = SettingsStore.Load(path);

            Assert.Equal(0.94, loaded.Opacity, 0.001);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static string EventLine(string timestamp, double usedPercent)
    {
        return string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "{{\"timestamp\":\"{0}\",\"type\":\"event_msg\",\"payload\":{{\"rate_limits\":{{\"primary\":{{\"used_percent\":{1},\"window_minutes\":60,\"resets_at\":1984800000}}}}}}}}",
            timestamp,
            usedPercent);
    }

    private static string CreateTempDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), "CodexQuotaOverlayTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine("PASS {0}", name);
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine("FAIL {0}: {1}", name, ex.Message);
        }
    }

    private static class Assert
    {
        public static void True(bool value)
        {
            if (!value) throw new Exception("Expected true.");
        }

        public static void False(bool value)
        {
            if (value) throw new Exception("Expected false.");
        }

        public static void Equal<T>(T expected, T actual)
        {
            if (!object.Equals(expected, actual))
                throw new Exception(string.Format("Expected {0}, got {1}.", expected, actual));
        }

        public static void Equal(double expected, double actual, double tolerance)
        {
            if (Math.Abs(expected - actual) > tolerance)
                throw new Exception(string.Format("Expected {0}, got {1}.", expected, actual));
        }

        public static void NotNull(object value)
        {
            if (value == null) throw new Exception("Expected a non-null value.");
        }
    }
}
