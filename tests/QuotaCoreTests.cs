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
        Run("settings default to the five quota alert levels", SettingsUseFiveAlertLevelsByDefault);
        Run("settings migrate the legacy default alert levels", SettingsMigrateLegacyDefaultThresholds);
        Run("settings preserve legacy custom alert levels", SettingsPreserveLegacyCustomThresholds);
        Run("settings can live beside the installed executable", SettingsPathUsesInstallDirectory);
        Run("presentation labels stale and expired data honestly", PresentationLabelsDataState);
        Run("presentation maps exact quota band boundaries", PresentationMapsQuotaBandBoundaries);
        Run("quota visual styles expose six labeled accessible colors", QuotaVisualStylesAreLabeledAndAccessible);
        Run("alert tracker notifies once per reset window", AlertTrackerNotifiesOnce);
        Run("alert tracker collapses multi-level drops to the most severe alert", AlertTrackerCollapsesMultiLevelDrops);
        Run("Codex process path matching is conservative", CodexProcessPathMatchingIsConservative);
        Run("threshold input validates and sorts values", ThresholdInputValidatesAndSortsValues);
        Run("custom opacity accepts each whole percent from 0 to 100", CustomOpacityAcceptsWholePercentRange);
        Run("session watcher reports writes within two seconds", SessionWatcherReportsWritesPromptly);
        Run("session watcher refreshes while a log is still streaming", SessionWatcherRefreshesDuringContinuousWrites);
        Run("white theme palette keeps text readable", WhiteThemePaletteKeepsTextReadable);
        Run("modern white theme uses a softer layered surface", ModernWhiteThemeUsesLayeredSurface);
        Run("periodic fallback refresh is due once per minute", PeriodicFallbackRefreshIsDueOncePerMinute);
        Run("parser rejects non-finite percentages", ParserRejectsNonFinitePercentages);
        Run("settings reject oversized files", SettingsRejectOversizedFiles);
        Run("app-server parser reads the current account", AppServerParserReadsAccount);
        Run("app-server parser selects the secondary weekly window", AppServerParserSelectsSecondaryWeeklyWindow);
        Run("app-server parser reads remaining reset credits", AppServerParserReadsRemainingResetCredits);
        Run("app-server parser rejects invalid reset credits", AppServerParserRejectsInvalidResetCredits);
        Run("app-server parser accepts a primary weekly window", AppServerParserAcceptsPrimaryWeeklyWindow);
        Run("app-server parser never treats a short window as weekly", AppServerParserRejectsShortOnlyWindow);
        Run("app-server parser rejects partial and oversized messages", AppServerParserRejectsUnsafeMessages);
        Run("account email is masked without exposing the address", AccountEmailIsMasked);
        Run("weekly presentation never shows the short quota", WeeklyPresentationNeverShowsShortQuota);
        Run("app-server requests follow the documented handshake", AppServerRequestsFollowHandshake);
        Run("bounded JSONL reader rejects oversized lines and continues", BoundedJsonlReaderRejectsOversizedLine);
        Run("Codex executable is resolved beside ChatGPT", CodexExecutableIsResolvedBesideChatGpt);
        Run("Codex executable locator selects the newest trusted cache", CodexExecutableLocatorSelectsNewestTrustedCache);
        Run("app-server notifications are classified safely", AppServerNotificationsAreClassified);
        Run("runtime state clears quota before accepting a new account", RuntimeStateClearsQuotaOnAccountChange);
        Run("presentation distinguishes loading signed-out and unavailable", PresentationDistinguishesInterfaceStates);
        Run("expanded presentation shows the full account reset credits and sentence-case plan", ExpandedPresentationShowsAccountAndResetCredits);
        Run("copied status keeps the account masked", CopiedStatusKeepsAccountMasked);
        Run("auth watcher reports account file changes", AuthWatcherReportsAccountFileChanges);
        Run("expanded overlay grows inward at screen edges", ExpandedOverlayGrowsInwardAtEdges);
        Run("expanded overlay keeps its origin when space is available", ExpandedOverlayKeepsOriginWithSpace);
        Run("overlay drag tracker moves from child control gestures", OverlayDragTrackerMovesFromChildControls);
        Run("combo launcher exits five seconds after ChatGPT closes", ComboLauncherUsesFiveSecondExitGrace);
        Run("out-of-order app-server responses keep the weekly quota", OutOfOrderResponsesKeepWeeklyQuota);
        Run("app-server refresh waits for the current account before quota", AppServerRefreshWaitsForAccountBeforeQuota);
        Run("app-server refresh rejects stale responses after timeout", AppServerRefreshRejectsStaleResponsesAfterTimeout);
        Run("same-account refresh failure labels the retained quota as previous data", SameAccountFailureLabelsRetainedQuota);
        Run("app-server reports an abnormal child process exit", AppServerReportsChildProcessExit);
        Run("app-server represents a null account as signed out", AppServerNullAccountIsSignedOut);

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
            Assert.Equal(2, loaded.SettingsVersion);
            Assert.Equal(25, loaded.AlertThresholds[0]);
            Assert.Equal(120, loaded.X);
            Assert.Equal(240, loaded.Y);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void SettingsUseFiveAlertLevelsByDefault()
    {
        AppSettings settings = AppSettings.CreateDefault();

        Assert.Equal(2, settings.SettingsVersion);
        Assert.Equal(5, settings.AlertThresholds.Length);
        Assert.Equal(70, settings.AlertThresholds[0]);
        Assert.Equal(50, settings.AlertThresholds[1]);
        Assert.Equal(20, settings.AlertThresholds[2]);
        Assert.Equal(10, settings.AlertThresholds[3]);
        Assert.Equal(3, settings.AlertThresholds[4]);
    }

    private static void SettingsMigrateLegacyDefaultThresholds()
    {
        string root = CreateTempDirectory();
        try
        {
            string path = Path.Combine(root, "settings.json");
            File.WriteAllText(
                path,
                "{\"Opacity\":0.94,\"AlertThresholds\":[20,10,5]}");

            AppSettings settings = SettingsStore.Load(path);

            Assert.Equal(2, settings.SettingsVersion);
            Assert.Equal(5, settings.AlertThresholds.Length);
            Assert.Equal(70, settings.AlertThresholds[0]);
            Assert.Equal(50, settings.AlertThresholds[1]);
            Assert.Equal(20, settings.AlertThresholds[2]);
            Assert.Equal(10, settings.AlertThresholds[3]);
            Assert.Equal(3, settings.AlertThresholds[4]);
            Assert.True(
                File.ReadAllText(path).Contains("\"SettingsVersion\":2"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void SettingsPreserveLegacyCustomThresholds()
    {
        string root = CreateTempDirectory();
        try
        {
            string path = Path.Combine(root, "settings.json");
            File.WriteAllText(
                path,
                "{\"Opacity\":0.94,\"AlertThresholds\":[60,25,8]}");

            AppSettings settings = SettingsStore.Load(path);

            Assert.Equal(2, settings.SettingsVersion);
            Assert.Equal(3, settings.AlertThresholds.Length);
            Assert.Equal(60, settings.AlertThresholds[0]);
            Assert.Equal(25, settings.AlertThresholds[1]);
            Assert.Equal(8, settings.AlertThresholds[2]);
            Assert.True(
                File.ReadAllText(path).Contains("\"SettingsVersion\":2"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void SettingsPathUsesInstallDirectory()
    {
        Assert.Equal(
            @"D:\ChatGPT Quota Overlay\settings.json",
            SettingsStore.PathForInstallDirectory(
                @"D:\ChatGPT Quota Overlay"));
    }

    private static void PresentationLabelsDataState()
    {
        QuotaSnapshot snapshot;
        Assert.True(QuotaParser.TryParseEventLine(
            "{\"timestamp\":\"2026-07-23T02:49:00Z\",\"type\":\"event_msg\",\"payload\":{\"rate_limits\":{\"primary\":{\"used_percent\":45,\"window_minutes\":10080,\"resets_at\":1984800000}}}}",
            out snapshot));

        QuotaDisplayModel stale = QuotaPresentation.Create(
            snapshot,
            DateTimeOffset.Parse("2026-07-23T03:20:00Z"));
        Assert.Equal("本周剩余 55%", stale.Headline);
        Assert.True(stale.StatusText.StartsWith("上次数据"));

        QuotaDisplayModel expired = QuotaPresentation.Create(
            snapshot,
            DateTimeOffset.Parse("2035-01-01T00:00:00Z"));
        Assert.Equal("等待 Codex 刷新", expired.CountdownText);
    }

    private static void PresentationMapsQuotaBandBoundaries()
    {
        AssertSeverity(71.0, QuotaSeverity.Healthy);
        AssertSeverity(70.0, QuotaSeverity.Good);
        AssertSeverity(51.0, QuotaSeverity.Good);
        AssertSeverity(50.0, QuotaSeverity.Moderate);
        AssertSeverity(21.0, QuotaSeverity.Moderate);
        AssertSeverity(20.0, QuotaSeverity.Warning);
        AssertSeverity(11.0, QuotaSeverity.Warning);
        AssertSeverity(10.0, QuotaSeverity.Critical);
        AssertSeverity(4.0, QuotaSeverity.Critical);
        AssertSeverity(3.0, QuotaSeverity.Emergency);
        AssertSeverity(2.0, QuotaSeverity.Emergency);
    }

    private static void QuotaVisualStylesAreLabeledAndAccessible()
    {
        AssertVisualStyle(QuotaSeverity.Healthy, "充足", "额度充足", Color.FromArgb(19, 122, 68));
        AssertVisualStyle(QuotaSeverity.Good, "良好", "额度良好", Color.FromArgb(15, 118, 110));
        AssertVisualStyle(QuotaSeverity.Moderate, "尚可", "额度尚可", Color.FromArgb(138, 101, 0));
        AssertVisualStyle(QuotaSeverity.Warning, "注意", "注意额度", Color.FromArgb(161, 92, 0));
        AssertVisualStyle(QuotaSeverity.Critical, "紧张", "额度紧张", Color.FromArgb(180, 35, 24));
        AssertVisualStyle(QuotaSeverity.Emergency, "告急", "额度告急", Color.FromArgb(127, 29, 29));
    }

    private static void AssertSeverity(double remainingPercent, QuotaSeverity expected)
    {
        string json = string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "{{\"id\":3,\"result\":{{\"rateLimits\":{{\"secondary\":{{\"usedPercent\":{0},\"windowDurationMins\":10080,\"resetsAt\":1985400000}}}}}}}}",
            100.0 - remainingPercent);
        QuotaSnapshot snapshot;
        Assert.True(AppServerProtocol.TryParseRateLimitsResponse(
            json,
            DateTimeOffset.Parse("2026-07-24T01:00:00Z"),
            out snapshot));

        QuotaDisplayModel display = QuotaPresentation.Create(
            snapshot,
            DateTimeOffset.Parse("2026-07-24T01:00:01Z"));

        Assert.Equal(expected, display.Severity);
    }

    private static void AssertVisualStyle(
        QuotaSeverity severity,
        string compactText,
        string detailText,
        Color color)
    {
        QuotaVisualStyle style = QuotaVisualStyles.Resolve(severity);

        Assert.Equal(compactText, style.CompactText);
        Assert.Equal(detailText, style.DetailText);
        Assert.Equal(color, style.Accent);
        Assert.True(ContrastRatio(style.Accent, OverlayPalette.Surface) >= 4.5);
    }

    private static void AlertTrackerNotifiesOnce()
    {
        AlertTracker tracker = new AlertTracker(new[] { 70, 50, 20, 10, 3 });
        DateTimeOffset reset = DateTimeOffset.Parse("2026-07-29T00:00:00Z");

        Assert.Equal(70, tracker.GetNewThreshold(70.0, reset));
        Assert.Equal(0, tracker.GetNewThreshold(65.0, reset));
        Assert.Equal(50, tracker.GetNewThreshold(50.0, reset));
        Assert.Equal(20, tracker.GetNewThreshold(20.0, reset));
        Assert.Equal(10, tracker.GetNewThreshold(10.0, reset));
        Assert.Equal(3, tracker.GetNewThreshold(3.0, reset));
        Assert.Equal(0, tracker.GetNewThreshold(2.0, reset));
        Assert.Equal(70, tracker.GetNewThreshold(70.0, reset.AddDays(7)));
    }

    private static void AlertTrackerCollapsesMultiLevelDrops()
    {
        AlertTracker tracker = new AlertTracker(new[] { 70, 50, 20, 10, 3 });
        DateTimeOffset reset = DateTimeOffset.Parse("2026-07-29T00:00:00Z");

        Assert.Equal(3, tracker.GetNewThreshold(2.0, reset));
        Assert.Equal(0, tracker.GetNewThreshold(69.0, reset));
        Assert.Equal(0, tracker.GetNewThreshold(2.0, reset));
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

    private static void CustomOpacityAcceptsWholePercentRange()
    {
        Assert.Equal(73, OpacityDialog.ToPercent(0.73));
        Assert.Equal(10, OpacityDialog.ToPercent(0.10));
        Assert.Equal(0, OpacityDialog.ToPercent(-0.50));
        Assert.Equal(100, OpacityDialog.ToPercent(1.50));
        Assert.Equal(0.73, OpacityDialog.FromPercent(73), 0.001);
        Assert.Equal(0.10, OpacityDialog.FromPercent(10), 0.001);
        Assert.Equal(0.00, OpacityDialog.FromPercent(-50), 0.001);
        Assert.Equal(1.00, OpacityDialog.FromPercent(150), 0.001);
        Assert.Equal(
            "透明度（当前 73%）",
            OpacityDialog.FormatMenuText(0.73));

        AppSettings settings = AppSettings.CreateDefault();
        settings.Opacity = 0.10;
        settings.Normalize();
        Assert.Equal(0.10, settings.Opacity, 0.001);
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
        Assert.Equal(Color.White, OverlayPalette.ElevatedSurface);
        Assert.True(ContrastRatio(OverlayPalette.PrimaryText, OverlayPalette.Surface) >= 4.5);
        Assert.True(ContrastRatio(OverlayPalette.SecondaryText, OverlayPalette.Surface) >= 4.5);
        Assert.True(ContrastRatio(OverlayPalette.PrimaryText, OverlayPalette.InsetSurface) >= 4.5);
        Assert.True(ContrastRatio(OverlayPalette.Brand, OverlayPalette.Surface) >= 4.5);
        Assert.True(ContrastRatio(OverlayPalette.Healthy, OverlayPalette.Surface) >= 4.5);
        Assert.True(ContrastRatio(OverlayPalette.Good, OverlayPalette.Surface) >= 4.5);
        Assert.True(ContrastRatio(OverlayPalette.Moderate, OverlayPalette.Surface) >= 4.5);
        Assert.True(ContrastRatio(OverlayPalette.Warning, OverlayPalette.Surface) >= 4.5);
        Assert.True(ContrastRatio(OverlayPalette.Critical, OverlayPalette.Surface) >= 4.5);
        Assert.True(ContrastRatio(OverlayPalette.Emergency, OverlayPalette.Surface) >= 4.5);
    }

    private static void ModernWhiteThemeUsesLayeredSurface()
    {
        Assert.Equal(Color.FromArgb(250, 250, 252), OverlayPalette.Surface);
        Assert.Equal(Color.FromArgb(24, 24, 27), OverlayPalette.PrimaryText);
        Assert.Equal(Color.FromArgb(224, 225, 231), OverlayPalette.Border);
        Assert.Equal(new Size(144, 136), OverlayVisualMetrics.CompactSize);
        Assert.Equal(new Size(344, 344), OverlayVisualMetrics.ExpandedSize);
        Assert.True(OverlayVisualMetrics.ContentInset >= 14);
        Assert.True(
            OverlayVisualMetrics.CompactCornerRadius <
            OverlayVisualMetrics.CompactSize.Height / 2);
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

    private static void AppServerParserReadsAccount()
    {
        AccountInfo account;
        bool ok = AppServerProtocol.TryParseAccountResponse(
            "{\"id\":2,\"result\":{\"account\":{\"type\":\"chatgpt\",\"email\":\"person@example.com\",\"planType\":\"pro\"},\"requiresOpenaiAuth\":true}}",
            out account);

        Assert.True(ok);
        Assert.Equal("chatgpt", account.Type);
        Assert.Equal("pro", account.PlanType);
        Assert.Equal("p***@example.com", account.MaskedEmail);
    }

    private static void AppServerParserSelectsSecondaryWeeklyWindow()
    {
        QuotaSnapshot snapshot;
        bool ok = AppServerProtocol.TryParseRateLimitsResponse(
            "{\"id\":3,\"result\":{\"rateLimits\":{\"primary\":{\"usedPercent\":80,\"windowDurationMins\":300,\"resetsAt\":1784800000},\"secondary\":{\"usedPercent\":25,\"windowDurationMins\":10080,\"resetsAt\":1785400000},\"rateLimitReachedType\":null}}}",
            DateTimeOffset.Parse("2026-07-24T01:00:00Z"),
            out snapshot);

        Assert.True(ok);
        Assert.NotNull(snapshot.WeeklyWindow);
        Assert.Equal(75.0, snapshot.WeeklyWindow.RemainingPercent, 0.001);
        Assert.Equal("secondary", snapshot.WeeklyWindow.Name);
    }

    private static void AppServerParserReadsRemainingResetCredits()
    {
        QuotaSnapshot snapshot;
        bool ok = AppServerProtocol.TryParseRateLimitsResponse(
            "{\"id\":3,\"result\":{\"rateLimits\":{\"secondary\":{\"usedPercent\":25,\"windowDurationMins\":10080,\"resetsAt\":1785400000}},\"rateLimitResetCredits\":{\"availableCount\":3}}}",
            DateTimeOffset.Parse("2026-07-24T01:00:00Z"),
            out snapshot);

        Assert.True(ok);
        Assert.Equal((int?)3, snapshot.AvailableResetCredits);
    }

    private static void AppServerParserRejectsInvalidResetCredits()
    {
        QuotaSnapshot negative;
        QuotaSnapshot fractional;
        Assert.True(AppServerProtocol.TryParseRateLimitsResponse(
            "{\"id\":3,\"result\":{\"rateLimits\":{\"secondary\":{\"usedPercent\":25,\"windowDurationMins\":10080,\"resetsAt\":1785400000}},\"rateLimitResetCredits\":{\"availableCount\":-1}}}",
            DateTimeOffset.Parse("2026-07-24T01:00:00Z"),
            out negative));
        Assert.True(AppServerProtocol.TryParseRateLimitsResponse(
            "{\"id\":3,\"result\":{\"rateLimits\":{\"secondary\":{\"usedPercent\":25,\"windowDurationMins\":10080,\"resetsAt\":1785400000}},\"rateLimitResetCredits\":{\"availableCount\":1.5}}}",
            DateTimeOffset.Parse("2026-07-24T01:00:00Z"),
            out fractional));

        Assert.Equal(null, negative.AvailableResetCredits);
        Assert.Equal(null, fractional.AvailableResetCredits);
    }

    private static void AppServerParserAcceptsPrimaryWeeklyWindow()
    {
        QuotaSnapshot snapshot;
        bool ok = AppServerProtocol.TryParseRateLimitsResponse(
            "{\"id\":3,\"result\":{\"rateLimits\":{\"primary\":{\"usedPercent\":40,\"windowDurationMins\":10080,\"resetsAt\":1785400000},\"secondary\":null}}}",
            DateTimeOffset.Parse("2026-07-24T01:00:00Z"),
            out snapshot);

        Assert.True(ok);
        Assert.NotNull(snapshot.WeeklyWindow);
        Assert.Equal(60.0, snapshot.WeeklyWindow.RemainingPercent, 0.001);
    }

    private static void AppServerParserRejectsShortOnlyWindow()
    {
        QuotaSnapshot snapshot;
        bool ok = AppServerProtocol.TryParseRateLimitsResponse(
            "{\"id\":3,\"result\":{\"rateLimits\":{\"primary\":{\"usedPercent\":40,\"windowDurationMins\":300,\"resetsAt\":1785400000},\"secondary\":null}}}",
            DateTimeOffset.Parse("2026-07-24T01:00:00Z"),
            out snapshot);

        Assert.True(ok);
        Assert.Equal(null, snapshot.WeeklyWindow);
        Assert.Equal(1, snapshot.Windows.Count);
    }

    private static void AppServerParserRejectsUnsafeMessages()
    {
        AccountInfo account;
        QuotaSnapshot snapshot;
        Assert.False(AppServerProtocol.TryParseAccountResponse(
            "{\"id\":2,\"result\":{\"account\":",
            out account));
        Assert.False(AppServerProtocol.TryParseRateLimitsResponse(
            new string(' ', AppServerProtocol.MaxMessageCharacters + 1),
            DateTimeOffset.UtcNow,
            out snapshot));
    }

    private static void AccountEmailIsMasked()
    {
        Assert.Equal("a***@example.com", AccountInfo.MaskEmail("alice@example.com"));
        Assert.Equal("***", AccountInfo.MaskEmail("not-an-email"));
        Assert.Equal("—", AccountInfo.MaskEmail(""));
    }

    private static void WeeklyPresentationNeverShowsShortQuota()
    {
        QuotaSnapshot snapshot;
        Assert.True(AppServerProtocol.TryParseRateLimitsResponse(
            "{\"id\":3,\"result\":{\"rateLimits\":{\"primary\":{\"usedPercent\":99,\"windowDurationMins\":300,\"resetsAt\":1984800000},\"secondary\":{\"usedPercent\":20,\"windowDurationMins\":10080,\"resetsAt\":1985400000}}}}",
            DateTimeOffset.Parse("2026-07-24T01:00:00Z"),
            out snapshot));

        QuotaDisplayModel display = QuotaPresentation.Create(
            snapshot,
            DateTimeOffset.Parse("2026-07-24T01:00:01Z"));

        Assert.Equal("本周剩余 80%", display.Headline);
        Assert.Equal(80.0, display.Percent, 0.001);
    }

    private static void AppServerRequestsFollowHandshake()
    {
        string initialize = AppServerProtocol.CreateInitializeRequest(1, "1.1.6");
        string initialized = AppServerProtocol.CreateInitializedNotification();
        string account = AppServerProtocol.CreateAccountReadRequest(2);
        string limits = AppServerProtocol.CreateRateLimitsReadRequest(3);

        Assert.True(initialize.Contains("\"method\":\"initialize\""));
        Assert.True(initialize.Contains("\"name\":\"codex_quota_overlay\""));
        Assert.True(initialize.Contains("\"version\":\"1.1.6\""));
        Assert.True(initialized.Contains("\"method\":\"initialized\""));
        Assert.True(account.Contains("\"method\":\"account/read\""));
        Assert.True(account.Contains("\"refreshToken\":false"));
        Assert.True(limits.Contains("\"method\":\"account/rateLimits/read\""));
        Assert.Equal(1, AppServerProtocol.GetResponseId(
            "{\"id\":1,\"result\":{\"userAgent\":\"Codex\"}}"));
    }

    private static void BoundedJsonlReaderRejectsOversizedLine()
    {
        string input = new string('x', 12) + "\n{\"id\":1}\n";
        using (StringReader reader = new StringReader(input))
        {
            string line;
            bool overflow;
            Assert.True(BoundedJsonLineReader.TryReadLine(reader, 8, out line, out overflow));
            Assert.True(overflow);
            Assert.Equal(null, line);
            Assert.True(BoundedJsonLineReader.TryReadLine(reader, 8, out line, out overflow));
            Assert.False(overflow);
            Assert.Equal("{\"id\":1}", line);
        }
    }

    private static void CodexExecutableIsResolvedBesideChatGpt()
    {
        string chatGpt =
            @"C:\Program Files\WindowsApps\OpenAI.Codex_1.2.3.0_x64__publisher\app\ChatGPT.exe";
        string expected =
            @"C:\Program Files\WindowsApps\OpenAI.Codex_1.2.3.0_x64__publisher\app\resources\codex.exe";

        Assert.Equal(expected, CodexExecutableLocator.FromChatGptExecutable(chatGpt));
        Assert.Equal(null, CodexExecutableLocator.FromChatGptExecutable(
            @"C:\Tools\ChatGPT.exe"));
    }

    private static void CodexExecutableLocatorSelectsNewestTrustedCache()
    {
        string root = CreateTempDirectory();
        try
        {
            string oldDirectory = Path.Combine(root, "old");
            string rejectedDirectory = Path.Combine(root, "rejected");
            string currentDirectory = Path.Combine(root, "current");
            Directory.CreateDirectory(oldDirectory);
            Directory.CreateDirectory(rejectedDirectory);
            Directory.CreateDirectory(currentDirectory);

            string oldCandidate = Path.Combine(oldDirectory, "codex.exe");
            string rejectedCandidate = Path.Combine(rejectedDirectory, "codex.exe");
            string currentCandidate = Path.Combine(currentDirectory, "codex.exe");
            File.WriteAllText(oldCandidate, "old");
            File.WriteAllText(rejectedCandidate, "rejected");
            File.WriteAllText(currentCandidate, "current");
            File.SetLastWriteTimeUtc(
                oldCandidate,
                DateTime.Parse("2026-07-24T01:00:00Z").ToUniversalTime());
            File.SetLastWriteTimeUtc(
                rejectedCandidate,
                DateTime.Parse("2026-07-24T03:00:00Z").ToUniversalTime());
            File.SetLastWriteTimeUtc(
                currentCandidate,
                DateTime.Parse("2026-07-24T02:00:00Z").ToUniversalTime());

            string selected = CodexExecutableLocator.FindNewestCachedExecutable(
                root,
                delegate(string path)
                {
                    return !string.Equals(
                        path,
                        rejectedCandidate,
                        StringComparison.OrdinalIgnoreCase);
                });

            Assert.Equal(currentCandidate, selected);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void AppServerNotificationsAreClassified()
    {
        Assert.True(AppServerProtocol.IsAccountUpdatedNotification(
            "{\"method\":\"account/updated\",\"params\":{\"authMode\":\"chatgpt\",\"planType\":\"pro\"}}"));
        Assert.True(AppServerProtocol.IsRateLimitsUpdatedNotification(
            "{\"method\":\"account/rateLimits/updated\",\"params\":{\"rateLimits\":{}}}"));
        Assert.False(AppServerProtocol.IsRateLimitsUpdatedNotification(
            "{\"method\":\"thread/started\",\"params\":{}}"));
    }

    private static void RuntimeStateClearsQuotaOnAccountChange()
    {
        QuotaRuntimeState state = new QuotaRuntimeState();
        state.AcceptAccount(new AccountInfo
        {
            Type = "chatgpt",
            Email = "first@example.com",
            PlanType = "plus"
        });

        QuotaSnapshot first;
        Assert.True(AppServerProtocol.TryParseRateLimitsResponse(
            "{\"id\":3,\"result\":{\"rateLimits\":{\"secondary\":{\"usedPercent\":30,\"windowDurationMins\":10080,\"resetsAt\":1985400000}}}}",
            DateTimeOffset.UtcNow,
            out first));
        state.AcceptSnapshot(first);
        Assert.NotNull(state.Snapshot);

        bool changed = state.AcceptAccount(new AccountInfo
        {
            Type = "chatgpt",
            Email = "second@example.com",
            PlanType = "pro"
        });

        Assert.True(changed);
        Assert.Equal(null, state.Snapshot);
        Assert.Equal(QuotaInterfaceState.Loading, state.InterfaceState);
        Assert.Equal("s***@example.com", state.Account.MaskedEmail);
    }

    private static void PresentationDistinguishesInterfaceStates()
    {
        QuotaDisplayModel loading = QuotaPresentation.Create(
            null,
            DateTimeOffset.Now,
            null,
            QuotaInterfaceState.Loading,
            null);
        QuotaDisplayModel signedOut = QuotaPresentation.Create(
            null,
            DateTimeOffset.Now,
            null,
            QuotaInterfaceState.SignedOut,
            null);
        QuotaDisplayModel unavailable = QuotaPresentation.Create(
            null,
            DateTimeOffset.Now,
            null,
            QuotaInterfaceState.Unavailable,
            "连接失败");

        Assert.Equal("正在读取", loading.Headline);
        Assert.Equal("尚未登录", signedOut.Headline);
        Assert.Equal("请先登录 Chatgpt", signedOut.CountdownText);
        Assert.Equal("接口不可用", unavailable.Headline);
        Assert.True(unavailable.StatusText.Contains("连接失败"));
    }

    private static void ExpandedPresentationShowsAccountAndResetCredits()
    {
        QuotaSnapshot snapshot;
        Assert.True(AppServerProtocol.TryParseRateLimitsResponse(
            "{\"id\":3,\"result\":{\"rateLimits\":{\"secondary\":{\"usedPercent\":25,\"windowDurationMins\":10080,\"resetsAt\":1985400000}},\"rateLimitResetCredits\":{\"availableCount\":3}}}",
            DateTimeOffset.Parse("2026-07-24T01:00:00Z"),
            out snapshot));

        QuotaDisplayModel display = QuotaPresentation.Create(
            snapshot,
            DateTimeOffset.Parse("2026-07-24T01:00:05Z"),
            new AccountInfo
            {
                Type = "chatgpt",
                Email = "Person.Long+Codex@Example.COM",
                PlanType = "PLUS"
            },
            QuotaInterfaceState.Ready,
            null);

        Assert.Equal("Person.Long+Codex@Example.COM", display.AccountText);
        Assert.Equal("Plus", display.PlanText);
        Assert.Equal("3 次", display.ResetCreditsText);
    }

    private static void CopiedStatusKeepsAccountMasked()
    {
        AccountInfo account = new AccountInfo
        {
            Email = "Person.Long+Codex@Example.COM"
        };

        Assert.Equal(
            "P***@Example.COM",
            QuotaPresentation.FormatAccountForCopy(account));
    }

    private static void AuthWatcherReportsAccountFileChanges()
    {
        string root = CreateTempDirectory();
        try
        {
            using (AutoResetEvent changed = new AutoResetEvent(false))
            using (AuthStateWatcher watcher = new AuthStateWatcher(
                Path.Combine(root, "auth.json"),
                delegate { changed.Set(); }))
            {
                watcher.Start();
                File.WriteAllText(
                    Path.Combine(root, "auth.json"),
                    "{\"test\":true}");
                Assert.True(changed.WaitOne(TimeSpan.FromSeconds(2)));
            }
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void ExpandedOverlayGrowsInwardAtEdges()
    {
        Rectangle compact = new Rectangle(1788, 948, 132, 132);
        Rectangle working = new Rectangle(0, 0, 1920, 1080);
        bool anchorRight;
        bool anchorBottom;

        Rectangle expanded = OverlayExpansionPolicy.CalculateExpandedBounds(
            compact,
            new Size(320, 308),
            working,
            out anchorRight,
            out anchorBottom);

        Assert.Equal(new Rectangle(1600, 772, 320, 308), expanded);
        Assert.True(anchorRight);
        Assert.True(anchorBottom);
        Assert.Equal(
            compact,
            OverlayExpansionPolicy.CalculateCompactBounds(
                expanded,
                new Size(132, 132),
                working,
                anchorRight,
                anchorBottom));
    }

    private static void ExpandedOverlayKeepsOriginWithSpace()
    {
        Rectangle compact = new Rectangle(100, 120, 132, 132);
        Rectangle working = new Rectangle(0, 0, 1920, 1080);
        bool anchorRight;
        bool anchorBottom;

        Rectangle expanded = OverlayExpansionPolicy.CalculateExpandedBounds(
            compact,
            new Size(320, 308),
            working,
            out anchorRight,
            out anchorBottom);

        Assert.Equal(new Rectangle(100, 120, 320, 308), expanded);
        Assert.False(anchorRight);
        Assert.False(anchorBottom);
        Assert.Equal(250, OverlayExpansionPolicy.ExpandDelayMilliseconds);
        Assert.Equal(350, OverlayExpansionPolicy.CollapseDelayMilliseconds);
    }

    private static void OverlayDragTrackerMovesFromChildControls()
    {
        OverlayDragTracker tracker = new OverlayDragTracker();
        tracker.Begin(new Point(500, 300), new Point(100, 80));

        Point location;
        Assert.True(tracker.IsDragging);
        Assert.True(tracker.TryMove(new Point(522, 317), out location));
        Assert.Equal(new Point(122, 97), location);
        Assert.True(tracker.HasMoved);
        Assert.True(tracker.End());
        Assert.False(tracker.IsDragging);
        Assert.False(tracker.TryMove(new Point(530, 320), out location));
    }

    private static void ComboLauncherUsesFiveSecondExitGrace()
    {
        DateTimeOffset start = DateTimeOffset.Parse("2026-07-24T01:00:00Z");
        ChatGptExitPolicy policy = new ChatGptExitPolicy(TimeSpan.FromSeconds(5));

        Assert.False(policy.Observe(false, start));
        Assert.False(policy.Observe(true, start.AddSeconds(1)));
        Assert.False(policy.Observe(false, start.AddSeconds(2)));
        Assert.False(policy.Observe(false, start.AddSeconds(6.999)));
        Assert.True(policy.Observe(false, start.AddSeconds(7)));

        Assert.False(policy.Observe(true, start.AddSeconds(8)));
        Assert.False(policy.Observe(false, start.AddSeconds(9)));
    }

    private static void OutOfOrderResponsesKeepWeeklyQuota()
    {
        QuotaRuntimeState state = new QuotaRuntimeState();
        QuotaSnapshot snapshot;
        AccountInfo account;
        Assert.True(AppServerProtocol.TryParseRateLimitsResponse(
            "{\"id\":4,\"result\":{\"rateLimits\":{\"secondary\":{\"usedPercent\":35,\"windowDurationMins\":10080,\"resetsAt\":1985400000}}}}",
            DateTimeOffset.Parse("2026-07-24T01:00:00Z"),
            out snapshot));
        Assert.True(AppServerProtocol.TryParseAccountResponse(
            "{\"id\":3,\"result\":{\"account\":{\"type\":\"chatgpt\",\"email\":\"late@example.com\",\"planType\":\"plus\"}}}",
            out account));

        state.AcceptSnapshot(snapshot);
        state.AcceptAccount(account);

        Assert.NotNull(state.Snapshot);
        Assert.Equal(65.0, state.Snapshot.WeeklyWindow.RemainingPercent, 0.001);
        Assert.Equal("l***@example.com", state.Account.MaskedEmail);
    }

    private static void AppServerRefreshWaitsForAccountBeforeQuota()
    {
        DateTimeOffset start = DateTimeOffset.Parse("2026-07-24T01:00:00Z");
        AppServerRefreshTransaction transaction =
            new AppServerRefreshTransaction(TimeSpan.FromSeconds(15));

        Assert.True(transaction.TryBegin(start, 10));
        Assert.False(transaction.TryBegin(start.AddMilliseconds(100), 20));
        Assert.False(transaction.TryAcceptRateLimits(11));
        Assert.False(transaction.TryContinueWithRateLimits(9, 11));
        Assert.True(transaction.TryContinueWithRateLimits(10, 11));
        Assert.False(transaction.TryAcceptRateLimits(12));
        Assert.True(transaction.TryAcceptRateLimits(11));
        Assert.False(transaction.IsPending);
    }

    private static void AppServerRefreshRejectsStaleResponsesAfterTimeout()
    {
        DateTimeOffset start = DateTimeOffset.Parse("2026-07-24T01:00:00Z");
        AppServerRefreshTransaction transaction =
            new AppServerRefreshTransaction(TimeSpan.FromSeconds(15));

        Assert.True(transaction.TryBegin(start, 10));
        Assert.False(transaction.TryExpire(start.AddSeconds(14.999)));
        Assert.True(transaction.TryExpire(start.AddSeconds(15)));
        Assert.True(transaction.TryBegin(start.AddSeconds(15.001), 20));
        Assert.Equal(2, transaction.Generation);
        Assert.False(transaction.TryContinueWithRateLimits(10, 11));
        Assert.True(transaction.TryContinueWithRateLimits(20, 21));
        Assert.False(transaction.TryAcceptRateLimits(11));
        Assert.True(transaction.TryAcceptRateLimits(21));
    }

    private static void SameAccountFailureLabelsRetainedQuota()
    {
        QuotaSnapshot snapshot;
        Assert.True(AppServerProtocol.TryParseRateLimitsResponse(
            "{\"id\":4,\"result\":{\"rateLimits\":{\"secondary\":{\"usedPercent\":35,\"windowDurationMins\":10080,\"resetsAt\":1985400000}}}}",
            DateTimeOffset.Parse("2026-07-24T01:00:00Z"),
            out snapshot));

        QuotaDisplayModel display = QuotaPresentation.Create(
            snapshot,
            DateTimeOffset.Parse("2026-07-24T01:00:05Z"),
            new AccountInfo
            {
                Type = "chatgpt",
                Email = "same@example.com",
                PlanType = "plus"
            },
            QuotaInterfaceState.Unavailable,
            "额度读取超时");

        Assert.Equal("本周剩余 65%", display.Headline);
        Assert.True(display.StatusText.StartsWith("上次数据"));
        Assert.True(display.StatusText.Contains("额度读取超时"));
    }

    private static void AppServerReportsChildProcessExit()
    {
        string executable = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "where.exe");
        Assert.True(File.Exists(executable));

        using (AutoResetEvent failed = new AutoResetEvent(false))
        using (CodexAppServerClient client = new CodexAppServerClient())
        {
            client.Failed += delegate { failed.Set(); };
            client.Start(executable);
            Assert.True(failed.WaitOne(TimeSpan.FromSeconds(2)));
        }
    }

    private static void AppServerNullAccountIsSignedOut()
    {
        AccountInfo account;
        Assert.True(AppServerProtocol.TryParseAccountResponse(
            "{\"id\":3,\"result\":{\"account\":null,\"requiresOpenaiAuth\":true}}",
            out account));
        Assert.Equal(null, account);

        AppServerRefreshTransaction transaction =
            new AppServerRefreshTransaction(TimeSpan.FromSeconds(15));
        Assert.True(transaction.TryBegin(
            DateTimeOffset.Parse("2026-07-24T01:00:00Z"),
            30));
        Assert.True(transaction.TryCompleteWithoutRateLimits(30));
        Assert.False(transaction.IsPending);

        QuotaRuntimeState state = new QuotaRuntimeState();
        state.AcceptAccount(account);
        Assert.Equal(QuotaInterfaceState.SignedOut, state.InterfaceState);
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
