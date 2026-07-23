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
        private readonly string _sessionsRoot;
        private readonly PeriodicRefreshSchedule _periodicRefresh;
        private SessionWatcher _sessionWatcher;
        private AppSettings _settings;
        private QuotaSnapshot _snapshot;
        private AlertTracker _alerts;
        private bool _manualHidden;
        private bool? _lastCodexRunning;
        private int _tickCount;
        private bool _disposing;

        public TrayApplicationContext()
        {
            _settings = SettingsStore.Load(SettingsStore.DefaultPath);
            _alerts = new AlertTracker(_settings.AlertThresholds);
            _periodicRefresh = new PeriodicRefreshSchedule(DateTimeOffset.UtcNow);
            _sessionsRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".codex",
                "sessions");

            _overlay = new OverlayForm();
            _overlay.ApplySettings(_settings);
            _overlay.UserMoveCompleted += SaveOverlayPosition;

            _icon = IconFactory.Create();
            ContextMenuStrip menu = BuildMenu();
            _overlay.ContextMenuStrip = menu;
            _tray = new NotifyIcon
            {
                ContextMenuStrip = menu,
                Icon = _icon,
                Text = "Codex 额度悬浮监视器",
                Visible = true
            };
            _tray.DoubleClick += delegate { ToggleOverlay(); };

            RefreshSnapshot();
            EnsureWatcher();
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
            menu.Items.Add(opacity);

            ToolStripMenuItem thresholds = new ToolStripMenuItem("提醒阈值…");
            thresholds.Click += delegate { ConfigureThresholds(); };
            menu.Items.Add(thresholds);

            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem refresh = new ToolStripMenuItem("立即重新读取");
            refresh.Click += delegate { RefreshSnapshot(); };
            menu.Items.Add(refresh);

            ToolStripMenuItem copy = new ToolStripMenuItem("复制额度状态");
            copy.Click += delegate { CopyStatus(); };
            menu.Items.Add(copy);

            ToolStripMenuItem pause = new ToolStripMenuItem("暂停 Codex 启停联动");
            pause.Checked = _settings.PauseProcessLink;
            pause.CheckOnClick = true;
            pause.CheckedChanged += delegate
            {
                _settings.PauseProcessLink = pause.Checked;
                SaveSettings();
                if (!pause.Checked)
                    ApplyProcessVisibility(true);
            };
            menu.Items.Add(pause);

            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem exit = new ToolStripMenuItem("退出");
            exit.Click += delegate { ExitThread(); };
            menu.Items.Add(exit);
            return menu;
        }

        private void AddOpacityOption(ToolStripMenuItem parent, string label, double value)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(label);
            item.Checked = Math.Abs(_settings.Opacity - value) < 0.01;
            item.Click += delegate
            {
                _settings.Opacity = value;
                _overlay.Opacity = value;
                foreach (ToolStripItem sibling in parent.DropDownItems)
                {
                    ToolStripMenuItem siblingItem = sibling as ToolStripMenuItem;
                    if (siblingItem != null)
                        siblingItem.Checked = object.ReferenceEquals(siblingItem, item);
                }
                SaveSettings();
            };
            parent.DropDownItems.Add(item);
        }

        private void OnTick(object sender, EventArgs e)
        {
            _tickCount++;
            if (_periodicRefresh.IsDue(DateTimeOffset.UtcNow))
                RefreshSnapshot();
            else
                _overlay.SetDisplay(QuotaPresentation.Create(_snapshot, DateTimeOffset.Now));
            if (_tickCount % 2 == 0)
                ApplyProcessVisibility(false);
            if (_tickCount % 10 == 0)
                EnsureWatcher();
        }

        private void ApplyProcessVisibility(bool force)
        {
            if (_settings.PauseProcessLink)
                return;

            bool running = ProcessDetector.IsCodexRunning();
            if (!force && _lastCodexRunning.HasValue && _lastCodexRunning.Value == running)
                return;

            bool wasRunning = _lastCodexRunning.GetValueOrDefault();
            _lastCodexRunning = running;
            if (running)
            {
                if (!wasRunning)
                    _manualHidden = false;
                if (!_manualHidden)
                    ShowOverlay();
            }
            else
            {
                _overlay.Hide();
            }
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

        private void RefreshSnapshot()
        {
            QuotaSnapshot candidate = SessionScanner.FindLatestSnapshot(_sessionsRoot);
            if (candidate != null)
                _snapshot = candidate;

            QuotaDisplayModel display = QuotaPresentation.Create(_snapshot, DateTimeOffset.Now);
            _overlay.SetDisplay(display);
            _tray.Text = TruncateTrayText("Codex " + display.Headline);
            NotifyThresholdIfNeeded();
        }

        private void NotifyThresholdIfNeeded()
        {
            if (_snapshot == null || _snapshot.EffectiveWindow == null)
                return;

            QuotaState state = _snapshot.GetState(DateTimeOffset.Now);
            if (state == QuotaState.AwaitingRefresh || state == QuotaState.Unlimited)
                return;

            int threshold = _alerts.GetNewThreshold(
                _snapshot.RemainingPercent,
                _snapshot.EffectiveWindow.ResetsAt);
            if (threshold == 0)
                return;

            _tray.ShowBalloonTip(
                5000,
                "Codex 额度提醒",
                string.Format(
                    "剩余额度已低于 {0}%（当前 {1:0.#}%）。",
                    threshold,
                    _snapshot.RemainingPercent),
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
            QuotaDisplayModel display = QuotaPresentation.Create(_snapshot, DateTimeOffset.Now);
            string text = string.Format(
                "{0}；{1}；{2}",
                display.Headline,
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

        private void EnsureWatcher()
        {
            if (_sessionWatcher != null && _sessionWatcher.IsRunning)
                return;
            if (!Directory.Exists(_sessionsRoot))
                return;

            if (_sessionWatcher != null)
            {
                _sessionWatcher.Dispose();
                _sessionWatcher = null;
            }

            _sessionWatcher = new SessionWatcher(
                _sessionsRoot,
                delegate
                {
                    if (_disposing || _overlay.IsDisposed)
                        return;
                    try
                    {
                        _overlay.BeginInvoke(new Action(RefreshSnapshot));
                    }
                    catch (InvalidOperationException)
                    {
                    }
                });
            _sessionWatcher.Start();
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
            if (_sessionWatcher != null)
                _sessionWatcher.Dispose();
            _overlay.Close();
            _overlay.Dispose();
            _tray.Dispose();
            _icon.Dispose();
            base.ExitThreadCore();
        }
    }
}
