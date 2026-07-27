using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CodexQuotaOverlay
{
    internal sealed class TrayApplicationContext : ApplicationContext
    {
        private readonly OverlayForm _overlay;
        private readonly NotifyIcon _tray;
        private readonly Icon _icon;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly PeriodicRefreshSchedule _periodicRefresh;
        private readonly QuotaRuntimeState _runtime;
        private readonly bool _exitWithChatGpt;
        private readonly ChatGptExitPolicy _chatGptExitPolicy;
        private readonly string _authPath;
        private AuthStateWatcher _authWatcher;
        private CodexAppServerClient _appServer;
        private AppSettings _settings;
        private AlertTracker _alerts;
        private bool _manualHidden;
        private bool? _lastChatGptRunning;
        private DateTimeOffset _nextConnectionAttempt;
        private DateTimeOffset _loadingSince;
        private string _resolvedChatGptPath;
        private string _resolvedCodexPath;
        private int _tickCount;
        private bool _disposing;

        public TrayApplicationContext(bool launchChatGpt)
        {
            _exitWithChatGpt = launchChatGpt;
            _chatGptExitPolicy = new ChatGptExitPolicy(TimeSpan.FromSeconds(5));
            _settings = SettingsStore.Load(SettingsStore.DefaultPath);
            _alerts = new AlertTracker(_settings.AlertThresholds);
            _periodicRefresh = new PeriodicRefreshSchedule(DateTimeOffset.UtcNow);
            _runtime = new QuotaRuntimeState();
            _authPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".codex",
                "auth.json");

            _overlay = new OverlayForm();
            _overlay.ApplySettings(_settings);
            _overlay.UserMoveCompleted += SaveOverlayPosition;
            _overlay.RefreshRequested += delegate { RefreshQuota(); };
            _overlay.CopyRequested += delegate { CopyStatus(); };
            _overlay.LockChanged += OnOverlayLockChanged;

            _icon = IconFactory.Create();
            ContextMenuStrip menu = BuildMenu();
            _overlay.ContextMenuStrip = menu;
            _tray = new NotifyIcon
            {
                ContextMenuStrip = menu,
                Icon = _icon,
                Text = "Codex 一周额度",
                Visible = true
            };
            _tray.DoubleClick += delegate { ToggleOverlay(); };

            StartAuthWatcher();
            ApplyDisplay();
            if (launchChatGpt && !ProcessDetector.IsChatGptRunning() &&
                !ChatGptLauncher.Launch())
            {
                _runtime.SetFailure("无法启动 Chatgpt", false);
                ApplyDisplay();
            }

            ApplyProcessVisibility(true);
            _timer = new System.Windows.Forms.Timer { Interval = 1000 };
            _timer.Tick += OnTick;
            _timer.Start();
        }

        private ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = new Font("Microsoft YaHei UI", 9.0f);

            ToolStripMenuItem show = new ToolStripMenuItem("显示/隐藏悬浮块");
            show.Click += delegate { ToggleOverlay(); };
            menu.Items.Add(show);

            ToolStripMenuItem lockPosition = new ToolStripMenuItem("锁定位置");
            lockPosition.Checked = _settings.LockPosition;
            lockPosition.CheckOnClick = true;
            lockPosition.CheckedChanged += delegate
            {
                _settings.LockPosition = lockPosition.Checked;
                _overlay.SetPositionLocked(lockPosition.Checked);
                SaveSettings();
            };
            menu.Items.Add(lockPosition);

            ToolStripMenuItem opacity = new ToolStripMenuItem("透明度");
            AddOpacityOption(opacity, "70%", 0.70);
            AddOpacityOption(opacity, "85%", 0.85);
            AddOpacityOption(opacity, "94%", 0.94);
            AddOpacityOption(opacity, "100%", 1.00);
            opacity.DropDownItems.Add(new ToolStripSeparator());
            ToolStripMenuItem customOpacity =
                new ToolStripMenuItem("自定义…");
            customOpacity.Tag = "custom";
            customOpacity.Click += delegate { ConfigureOpacity(opacity); };
            opacity.DropDownItems.Add(customOpacity);
            UpdateOpacityChecks(opacity);
            menu.Items.Add(opacity);

            ToolStripMenuItem thresholds = new ToolStripMenuItem("提醒阈值…");
            thresholds.Click += delegate { ConfigureThresholds(); };
            menu.Items.Add(thresholds);

            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem refresh = new ToolStripMenuItem("立即刷新周额度");
            refresh.Click += delegate { RefreshQuota(); };
            menu.Items.Add(refresh);

            ToolStripMenuItem copy = new ToolStripMenuItem("复制周额度状态");
            copy.Click += delegate { CopyStatus(); };
            menu.Items.Add(copy);

            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem exit = new ToolStripMenuItem("退出");
            exit.Click += delegate { ExitThread(); };
            menu.Items.Add(exit);
            return menu;
        }

        private void AddOpacityOption(ToolStripMenuItem parent, string label, double value)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(label);
            item.Tag = value;
            item.Click += delegate
            {
                ApplyOpacity(value);
                UpdateOpacityChecks(parent);
            };
            parent.DropDownItems.Add(item);
        }

        private void ConfigureOpacity(ToolStripMenuItem parent)
        {
            double? value = OpacityDialog.ShowDialog(
                _overlay.Visible ? _overlay : null,
                _settings.Opacity);
            if (!value.HasValue)
                return;

            ApplyOpacity(value.Value);
            UpdateOpacityChecks(parent);
        }

        private void ApplyOpacity(double value)
        {
            _settings.Opacity = value;
            _settings.Normalize();
            _overlay.Opacity = _settings.Opacity;
            SaveSettings();
        }

        private void UpdateOpacityChecks(ToolStripMenuItem parent)
        {
            parent.Text = OpacityDialog.FormatMenuText(_settings.Opacity);
            bool presetSelected = false;
            foreach (ToolStripItem sibling in parent.DropDownItems)
            {
                ToolStripMenuItem item = sibling as ToolStripMenuItem;
                if (item == null || !(item.Tag is double))
                    continue;

                double value = (double)item.Tag;
                item.Checked = Math.Abs(_settings.Opacity - value) < 0.005;
                presetSelected = presetSelected || item.Checked;
            }

            foreach (ToolStripItem sibling in parent.DropDownItems)
            {
                ToolStripMenuItem item = sibling as ToolStripMenuItem;
                if (item != null &&
                    object.Equals(item.Tag, "custom"))
                {
                    item.Checked = !presetSelected;
                    item.Text = string.Format(
                        "自定义…（当前 {0}%）",
                        OpacityDialog.ToPercent(_settings.Opacity));
                }
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            _tickCount++;
            ApplyDisplay();

            if (_periodicRefresh.IsDue(DateTimeOffset.UtcNow))
                RefreshQuota();
            if (_appServer != null &&
                _appServer.CheckRefreshTimeout(DateTimeOffset.UtcNow))
            {
                return;
            }
            if (_tickCount % 2 == 0)
                ApplyProcessVisibility(false);
            if (_tickCount % 10 == 0)
                EnsureAppServer();

            if (_runtime.Snapshot == null &&
                _runtime.InterfaceState == QuotaInterfaceState.Loading &&
                _loadingSince != default(DateTimeOffset) &&
                DateTimeOffset.UtcNow - _loadingSince > TimeSpan.FromSeconds(15))
            {
                _runtime.SetFailure("当前 Codex 未返回稳定额度接口", true);
                _nextConnectionAttempt = DateTimeOffset.UtcNow.AddSeconds(10);
                StopAppServer();
                ApplyDisplay();
            }
        }

        private void ApplyProcessVisibility(bool force)
        {
            bool running = ProcessDetector.IsChatGptRunning();
            if (_exitWithChatGpt &&
                _chatGptExitPolicy.Observe(running, DateTimeOffset.UtcNow))
            {
                ExitThread();
                return;
            }

            if (!force && _lastChatGptRunning.HasValue &&
                _lastChatGptRunning.Value == running)
            {
                return;
            }

            bool wasRunning = _lastChatGptRunning.GetValueOrDefault();
            _lastChatGptRunning = running;
            if (running)
            {
                if (!wasRunning)
                    _manualHidden = false;
                if (!_manualHidden)
                    ShowOverlay();
                EnsureAppServer();
            }
            else
            {
                _overlay.Hide();
                StopAppServer();
            }
        }

        private void EnsureAppServer()
        {
            if (_disposing || !ProcessDetector.IsChatGptRunning())
                return;
            if (_appServer != null && _appServer.IsRunning)
                return;
            if (DateTimeOffset.UtcNow < _nextConnectionAttempt)
                return;

            string chatGptPath = ProcessDetector.FindChatGptExecutable();
            if (!string.Equals(
                chatGptPath,
                _resolvedChatGptPath,
                StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrEmpty(_resolvedCodexPath) ||
                !File.Exists(_resolvedCodexPath))
            {
                _resolvedChatGptPath = chatGptPath;
                _resolvedCodexPath = CodexExecutableLocator.FindRunnable(
                    chatGptPath);
            }

            string codexPath = _resolvedCodexPath;
            if (string.IsNullOrEmpty(codexPath) || !File.Exists(codexPath))
            {
                _runtime.SetFailure("找不到当前 Chatgpt 内置的 Codex 接口", true);
                _resolvedCodexPath = null;
                _nextConnectionAttempt = DateTimeOffset.UtcNow.AddSeconds(10);
                ApplyDisplay();
                return;
            }

            StopAppServer();
            CodexAppServerClient client = new CodexAppServerClient();
            client.AccountReceived += OnAccountReceived;
            client.SnapshotReceived += OnSnapshotReceived;
            client.AuthChanged += OnAuthChanged;
            client.Failed += OnAppServerFailed;
            _appServer = client;
            _loadingSince = DateTimeOffset.UtcNow;
            if (!client.Start(codexPath))
            {
                _runtime.SetFailure("无法启动 Codex 稳定额度接口", false);
                _resolvedCodexPath = null;
                StopAppServer();
                _nextConnectionAttempt = DateTimeOffset.UtcNow.AddSeconds(10);
                ApplyDisplay();
            }
        }

        private void OnAccountReceived(object sender, AccountInfoEventArgs e)
        {
            CodexAppServerClient source = sender as CodexAppServerClient;
            DispatchToUi(delegate
            {
                if (!object.ReferenceEquals(source, _appServer))
                    return;

                bool changed = _runtime.AcceptAccount(e.Account);
                if (changed)
                    _alerts = new AlertTracker(_settings.AlertThresholds);
                ApplyDisplay();
            });
        }

        private void OnSnapshotReceived(object sender, QuotaSnapshotEventArgs e)
        {
            CodexAppServerClient source = sender as CodexAppServerClient;
            DispatchToUi(delegate
            {
                if (!object.ReferenceEquals(source, _appServer))
                    return;

                _runtime.AcceptSnapshot(e.Snapshot);
                _loadingSince = default(DateTimeOffset);
                ApplyDisplay();
                NotifyThresholdIfNeeded();
            });
        }

        private void OnAuthChanged(object sender, EventArgs e)
        {
            CodexAppServerClient source = sender as CodexAppServerClient;
            DispatchToUi(delegate
            {
                if (object.ReferenceEquals(source, _appServer))
                    RestartForAccountChange();
            });
        }

        private void OnAppServerFailed(object sender, AppServerFailureEventArgs e)
        {
            CodexAppServerClient source = sender as CodexAppServerClient;
            DispatchToUi(delegate
            {
                if (!object.ReferenceEquals(source, _appServer))
                    return;

                _runtime.SetFailure(e.Message, false);
                _nextConnectionAttempt = DateTimeOffset.UtcNow.AddSeconds(10);
                StopAppServer();
                ApplyDisplay();
            });
        }

        private void RestartForAccountChange()
        {
            _runtime.ClearForAccountChange();
            _alerts = new AlertTracker(_settings.AlertThresholds);
            _loadingSince = DateTimeOffset.UtcNow;
            StopAppServer();
            _nextConnectionAttempt = DateTimeOffset.UtcNow;
            ApplyDisplay();
            EnsureAppServer();
        }

        private void RefreshQuota()
        {
            if (_appServer != null && _appServer.IsRunning)
            {
                if (!_appServer.RequestRefresh() && _runtime.Snapshot == null)
                    _runtime.SetFailure("额度刷新请求发送失败", false);
            }
            else
            {
                _nextConnectionAttempt = DateTimeOffset.UtcNow;
                EnsureAppServer();
            }
            ApplyDisplay();
        }

        private void ApplyDisplay()
        {
            QuotaDisplayModel display = QuotaPresentation.Create(
                _runtime.Snapshot,
                DateTimeOffset.Now,
                _runtime.Account,
                _runtime.InterfaceState,
                _runtime.InterfaceMessage);
            _overlay.SetDisplay(display);
            _tray.Text = TruncateTrayText("Codex " + display.Headline);
        }

        private void ToggleOverlay()
        {
            if (_overlay.Visible)
            {
                _manualHidden = true;
                _overlay.Hide();
            }
            else
            {
                _manualHidden = false;
                ShowOverlay();
            }
        }

        private void ShowOverlay()
        {
            if (!_overlay.Visible)
                _overlay.Show();
            _overlay.TopMost = true;
        }

        private void NotifyThresholdIfNeeded()
        {
            QuotaSnapshot snapshot = _runtime.Snapshot;
            QuotaWindow weekly = snapshot == null ? null : snapshot.WeeklyWindow;
            if (weekly == null)
                return;

            QuotaState state = snapshot.GetState(DateTimeOffset.Now);
            if (state == QuotaState.AwaitingRefresh || state == QuotaState.Unlimited)
                return;

            int threshold = _alerts.GetNewThreshold(
                weekly.RemainingPercent,
                weekly.ResetsAt);
            if (threshold == 0)
                return;

            _tray.ShowBalloonTip(
                5000,
                "Codex 一周额度提醒",
                string.Format(
                    "一周剩余额度已达到或低于 {0}%（当前 {1:0.#}%）。",
                    threshold,
                    weekly.RemainingPercent),
                ToolTipIcon.Warning);
        }

        private void ConfigureThresholds()
        {
            int[] values = ThresholdDialog.ShowDialog(
                _overlay.Visible ? _overlay : null,
                _settings.AlertThresholds);
            if (values == null)
                return;

            _settings.AlertThresholds = values;
            _alerts = new AlertTracker(values);
            SaveSettings();
            NotifyThresholdIfNeeded();
        }

        private void CopyStatus()
        {
            QuotaDisplayModel display = QuotaPresentation.Create(
                _runtime.Snapshot,
                DateTimeOffset.Now,
                _runtime.Account,
                _runtime.InterfaceState,
                _runtime.InterfaceMessage);
            string text = string.Format(
                "{0}；套餐 {1}；账号 {2}；{3}；{4}",
                display.Headline,
                display.PlanText,
                QuotaPresentation.FormatAccountForCopy(_runtime.Account),
                display.CountdownText,
                display.StatusText);
            try
            {
                Clipboard.SetText(text);
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
            }
        }

        private void StartAuthWatcher()
        {
            _authWatcher = new AuthStateWatcher(
                _authPath,
                delegate { DispatchToUi(RestartForAccountChange); });
            _authWatcher.Start();
        }

        private void StopAppServer()
        {
            CodexAppServerClient client = _appServer;
            _appServer = null;
            if (client == null)
                return;
            client.AccountReceived -= OnAccountReceived;
            client.SnapshotReceived -= OnSnapshotReceived;
            client.AuthChanged -= OnAuthChanged;
            client.Failed -= OnAppServerFailed;
            client.Dispose();
        }

        private void DispatchToUi(Action action)
        {
            if (_disposing || _overlay.IsDisposed || action == null)
                return;
            try
            {
                _overlay.BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void OnOverlayLockChanged(object sender, EventArgs e)
        {
            _settings.LockPosition = _overlay.IsPositionLocked;
            SaveSettings();
        }

        private void SaveOverlayPosition(object sender, EventArgs e)
        {
            _settings.X = _overlay.Left;
            _settings.Y = _overlay.Top;
            _settings.HasSavedPosition = true;
            SaveSettings();
        }

        private void SaveSettings()
        {
            try
            {
                SettingsStore.Save(SettingsStore.DefaultPath, _settings);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private static string TruncateTrayText(string value)
        {
            return value.Length <= 63 ? value : value.Substring(0, 63);
        }

        protected override void ExitThreadCore()
        {
            _disposing = true;
            _timer.Stop();
            _tray.Visible = false;
            StopAppServer();
            if (_authWatcher != null)
            {
                _authWatcher.Dispose();
                _authWatcher = null;
            }
            _overlay.Close();
            _overlay.Dispose();
            _tray.Dispose();
            _icon.Dispose();
            base.ExitThreadCore();
        }
    }
}
