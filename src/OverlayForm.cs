using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CodexQuotaOverlay
{
    internal sealed class OverlayForm : Form
    {
        private static readonly Size CompactSize = OverlayVisualMetrics.CompactSize;
        private static readonly Size ExpandedSize = OverlayVisualMetrics.ExpandedSize;

        private readonly Panel _compactPanel;
        private readonly Label _compactTitle;
        private readonly Label _compactHeadline;
        private readonly Label _compactCountdown;
        private readonly Label _compactStatus;
        private readonly Label _compactBadge;
        private readonly QuotaProgressBar _compactProgress;

        private readonly Panel _detailPanel;
        private readonly Label _dragHeader;
        private readonly Label _detailPlan;
        private readonly Label _detailAccount;
        private readonly Label _detailHeadline;
        private readonly Label _detailBadge;
        private readonly QuotaProgressBar _detailProgress;
        private readonly Label _detailResetTime;
        private readonly Label _detailCountdown;
        private readonly Label _detailResetCredits;
        private readonly Label _detailStatus;
        private readonly Button _refreshButton;
        private readonly Button _copyButton;
        private readonly Button _lockButton;
        private readonly Button _pinButton;
        private readonly Font _detailAccountRegularFont;
        private readonly Font _detailAccountCompactFont;

        private readonly ToolTip _tooltip;
        private readonly Timer _expandTimer;
        private readonly Timer _collapseTimer;
        private readonly OverlayDragTracker _dragTracker =
            new OverlayDragTracker();
        private bool _positionLocked;
        private bool _expanded;
        private bool _expandedPinned;
        private bool _suppressNextCompactClick;
        private bool _anchorRight;
        private bool _anchorBottom;
        private Rectangle _compactBounds;

        public event EventHandler UserMoveCompleted;
        public event EventHandler RefreshRequested;
        public event EventHandler CopyRequested;
        public event EventHandler LockChanged;

        public bool IsPositionLocked
        {
            get { return _positionLocked; }
        }

        public OverlayForm()
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = OverlayPalette.Surface;
            ClientSize = CompactSize;
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.None;
            KeyPreview = true;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Text = "Codex 一周额度";
            AccessibleName = "Codex 一周额度圆角悬浮块";
            AccessibleDescription = "显示当前账号的 Codex 一周剩余额度和重置时间";

            Font compactTitleFont = new Font(
                "Microsoft YaHei UI",
                8.0f,
                FontStyle.Bold);
            Font compactHeadlineFont = new Font(
                "Microsoft YaHei UI",
                25.0f,
                FontStyle.Bold);
            Font compactBodyFont = new Font(
                "Microsoft YaHei UI",
                8.0f,
                FontStyle.Regular);
            Font compactSmallFont = new Font(
                "Microsoft YaHei UI",
                7.0f,
                FontStyle.Regular);

            _compactPanel = new Panel
            {
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill
            };
            _compactTitle = CreateLabel(
                new Point(24, 9),
                new Size(96, 18),
                compactTitleFont,
                OverlayPalette.TertiaryText);
            _compactTitle.Text = "Codex · 本周";
            _compactTitle.TextAlign = ContentAlignment.MiddleCenter;
            _compactHeadline = CreateLabel(
                new Point(14, 29),
                new Size(116, 43),
                compactHeadlineFont,
                OverlayPalette.PrimaryText);
            _compactHeadline.TextAlign = ContentAlignment.MiddleCenter;
            _compactCountdown = CreateLabel(
                new Point(14, 72),
                new Size(116, 19),
                compactBodyFont,
                OverlayPalette.SecondaryText);
            _compactCountdown.TextAlign = ContentAlignment.MiddleCenter;
            _compactProgress = new QuotaProgressBar
            {
                Location = new Point(14, 97),
                Size = new Size(116, 8),
                TabStop = false
            };
            _compactStatus = CreateLabel(
                new Point(14, 111),
                new Size(72, 17),
                compactSmallFont,
                OverlayPalette.TertiaryText);
            _compactBadge = CreateLabel(
                new Point(90, 110),
                new Size(40, 19),
                compactSmallFont,
                OverlayPalette.Healthy);
            _compactBadge.BackColor = OverlayPalette.InsetSurface;
            _compactBadge.TextAlign = ContentAlignment.MiddleCenter;

            _compactPanel.Controls.Add(_compactTitle);
            _compactPanel.Controls.Add(_compactHeadline);
            _compactPanel.Controls.Add(_compactCountdown);
            _compactPanel.Controls.Add(_compactProgress);
            _compactPanel.Controls.Add(_compactStatus);
            _compactPanel.Controls.Add(_compactBadge);

            Font headerFont = new Font(
                "Microsoft YaHei UI",
                10.5f,
                FontStyle.Bold);
            Font detailHeadlineFont = new Font(
                "Microsoft YaHei UI",
                28.0f,
                FontStyle.Bold);
            Font detailBodyFont = new Font(
                "Microsoft YaHei UI",
                9.0f,
                FontStyle.Regular);
            Font detailSmallFont = new Font(
                "Microsoft YaHei UI",
                8.0f,
                FontStyle.Regular);
            Font detailStrongFont = new Font(
                "Microsoft YaHei UI",
                9.0f,
                FontStyle.Bold);
            _detailAccountRegularFont = new Font(
                "Microsoft YaHei UI",
                8.0f,
                FontStyle.Regular);
            _detailAccountCompactFont = new Font(
                "Microsoft YaHei UI",
                6.5f,
                FontStyle.Regular);

            _detailPanel = new Panel
            {
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill,
                Visible = false
            };
            _dragHeader = CreateLabel(
                new Point(30, 11),
                new Size(190, 25),
                headerFont,
                OverlayPalette.PrimaryText);
            _dragHeader.Text = "Codex · 一周额度";
            _detailPlan = CreateLabel(
                new Point(262, 12),
                new Size(64, 24),
                detailStrongFont,
                OverlayPalette.Brand);
            _detailPlan.BackColor = OverlayPalette.BrandTint;
            _detailPlan.TextAlign = ContentAlignment.MiddleCenter;

            Label accountCaption = CreateLabel(
                new Point(20, 43),
                new Size(40, 18),
                detailSmallFont,
                OverlayPalette.TertiaryText);
            accountCaption.Text = "账号";
            _detailAccount = CreateLabel(
                new Point(62, 41),
                new Size(264, 22),
                _detailAccountRegularFont,
                OverlayPalette.SecondaryText);
            _detailAccount.AutoEllipsis = false;
            _detailAccount.TextAlign = ContentAlignment.MiddleRight;

            _detailHeadline = CreateLabel(
                new Point(26, 77),
                new Size(190, 52),
                detailHeadlineFont,
                OverlayPalette.PrimaryText);
            _detailBadge = CreateLabel(
                new Point(230, 89),
                new Size(88, 25),
                detailStrongFont,
                OverlayPalette.Healthy);
            _detailBadge.BackColor = OverlayPalette.InsetSurface;
            _detailBadge.TextAlign = ContentAlignment.MiddleCenter;
            _detailProgress = new QuotaProgressBar
            {
                Location = new Point(26, 137),
                Size = new Size(292, 9),
                TabStop = false
            };

            AddDetailRow("重置时间", 170, detailSmallFont, out _detailResetTime);
            AddDetailRow("剩余时间", 196, detailSmallFont, out _detailCountdown);
            AddDetailRow("剩余重置", 222, detailSmallFont, out _detailResetCredits);
            AddDetailRow("数据状态", 248, detailSmallFont, out _detailStatus);

            _refreshButton = CreateButton("刷新", new Point(14, 294), new Size(68, 36));
            _copyButton = CreateButton("复制", new Point(88, 294), new Size(68, 36));
            _lockButton = CreateButton("锁定", new Point(162, 294), new Size(76, 36));
            _pinButton = CreateButton("固定展开", new Point(244, 294), new Size(86, 36));
            _refreshButton.AccessibleName = "立即刷新周额度";
            _copyButton.AccessibleName = "复制周额度状态";
            _lockButton.AccessibleName = "锁定或解锁悬浮块位置";
            _pinButton.AccessibleName = "固定或取消固定展开窗口";
            _refreshButton.Click += delegate
            {
                if (RefreshRequested != null)
                    RefreshRequested(this, EventArgs.Empty);
            };
            _copyButton.Click += delegate
            {
                if (CopyRequested != null)
                    CopyRequested(this, EventArgs.Empty);
            };
            _lockButton.Click += delegate { SetPositionLocked(!_positionLocked); };
            _pinButton.Click += delegate { TogglePinnedExpansion(); };

            _detailPanel.Controls.Add(_dragHeader);
            _detailPanel.Controls.Add(_detailPlan);
            _detailPanel.Controls.Add(accountCaption);
            _detailPanel.Controls.Add(_detailAccount);
            _detailPanel.Controls.Add(_detailHeadline);
            _detailPanel.Controls.Add(_detailBadge);
            _detailPanel.Controls.Add(_detailProgress);
            _detailPanel.Controls.Add(_refreshButton);
            _detailPanel.Controls.Add(_copyButton);
            _detailPanel.Controls.Add(_lockButton);
            _detailPanel.Controls.Add(_pinButton);

            Controls.Add(_compactPanel);
            Controls.Add(_detailPanel);

            _tooltip = new ToolTip
            {
                AutoPopDelay = 12000,
                InitialDelay = 350,
                ReshowDelay = 100
            };
            _expandTimer = new Timer
            {
                Interval = OverlayExpansionPolicy.ExpandDelayMilliseconds
            };
            _collapseTimer = new Timer
            {
                Interval = OverlayExpansionPolicy.CollapseDelayMilliseconds
            };
            _expandTimer.Tick += delegate
            {
                _expandTimer.Stop();
                if (Bounds.Contains(Cursor.Position))
                    Expand(false);
            };
            _collapseTimer.Tick += delegate
            {
                _collapseTimer.Stop();
                if (!_expandedPinned && !Bounds.Contains(Cursor.Position))
                    Collapse(false);
            };

            WireHover(this);
            WireCompactPin(_compactHeadline);
            WireCompactPin(_compactCountdown);
            WireCompactPin(_compactProgress);
            WireCompactPin(_compactStatus);
            WireCompactPin(_compactBadge);
            WireDragSurface(_compactPanel);
            WireDragSurface(_compactTitle);
            WireDragSurface(_compactHeadline);
            WireDragSurface(_compactCountdown);
            WireDragSurface(_compactProgress);
            WireDragSurface(_compactStatus);
            WireDragSurface(_compactBadge);
            WireDragSurface(_dragHeader);
            WireDragSurface(_detailPlan);
            WireDragSurface(accountCaption);
            WireDragSurface(_detailAccount);

            SetDisplay(QuotaPresentation.Create(null, DateTimeOffset.Now));
            UpdateControlRegions();
        }

        private void AddDetailRow(
            string caption,
            int y,
            Font font,
            out Label valueLabel)
        {
            Label captionLabel = CreateLabel(
                new Point(26, y),
                new Size(72, 20),
                font,
                OverlayPalette.TertiaryText);
            captionLabel.Text = caption;
            valueLabel = CreateLabel(
                new Point(104, y),
                new Size(214, 20),
                font,
                OverlayPalette.SecondaryText);
            valueLabel.TextAlign = ContentAlignment.MiddleRight;
            _detailPanel.Controls.Add(captionLabel);
            _detailPanel.Controls.Add(valueLabel);
        }

        public void SetDisplay(QuotaDisplayModel model)
        {
            string percentage = "--";
            if (model.Headline.StartsWith("本周剩余 ", StringComparison.Ordinal))
                percentage = model.Headline.Substring(5);
            else if (model.Headline == "额度无限")
                percentage = "∞";

            _compactHeadline.Text = percentage;
            _compactCountdown.Text = model.CountdownText;
            _compactStatus.Text = ShortenStatus(model.StatusText);
            _compactProgress.Value = model.Percent;

            _detailHeadline.Text = percentage;
            _detailAccount.Text = model.AccountText ?? "—";
            FitAccountFont(_detailAccount.Text);
            _detailPlan.Text = model.PlanText ?? "—";
            _detailResetTime.Text = model.ResetTimeText ?? "—";
            _detailCountdown.Text = model.CountdownText;
            _detailResetCredits.Text = model.ResetCreditsText ?? "—";
            _detailStatus.Text = model.StatusText;
            _detailProgress.Value = model.Percent;

            string badge;
            Color accent;
            switch (model.Severity)
            {
                case QuotaSeverity.Critical:
                    badge = "额度紧张";
                    accent = OverlayPalette.Critical;
                    break;
                case QuotaSeverity.Warning:
                    badge = "注意额度";
                    accent = OverlayPalette.Warning;
                    break;
                case QuotaSeverity.Healthy:
                    badge = "额度充足";
                    accent = OverlayPalette.Healthy;
                    break;
                default:
                    badge = "等待数据";
                    accent = OverlayPalette.Neutral;
                    break;
            }

            _compactBadge.Text = badge == "额度充足" ? "充足" :
                badge == "注意额度" ? "注意" :
                badge == "额度紧张" ? "紧张" : "等待";
            _compactBadge.ForeColor = accent;
            _compactBadge.BackColor = Blend(
                OverlayPalette.Surface,
                accent,
                0.10);
            _compactProgress.FillColor = accent;
            _detailBadge.Text = badge;
            _detailBadge.ForeColor = accent;
            _detailBadge.BackColor = Blend(
                OverlayPalette.Surface,
                accent,
                0.10);
            _detailProgress.FillColor = accent;
            _tooltip.SetToolTip(this, model.TooltipText);
            _tooltip.SetToolTip(_compactHeadline, model.TooltipText);
            _tooltip.SetToolTip(_detailHeadline, model.TooltipText);
            _tooltip.SetToolTip(_detailAccount, model.AccountText);
            AccessibleDescription = string.Format(
                "{0}；套餐 {1}；账号 {2}；{3}；剩余重置 {4}；{5}",
                model.Headline,
                model.PlanText,
                model.AccountText,
                model.CountdownText,
                model.ResetCreditsText,
                model.StatusText);
        }

        public void ApplySettings(AppSettings settings)
        {
            Opacity = settings.Opacity;
            SetPositionLocked(settings.LockPosition);

            Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
            if (settings.HasSavedPosition)
            {
                Rectangle desired = new Rectangle(
                    settings.X,
                    settings.Y,
                    CompactSize.Width,
                    CompactSize.Height);
                Rectangle visibleArea = Screen.GetWorkingArea(desired);
                int x = Math.Max(
                    visibleArea.Left,
                    Math.Min(settings.X, visibleArea.Right - CompactSize.Width));
                int y = Math.Max(
                    visibleArea.Top,
                    Math.Min(settings.Y, visibleArea.Bottom - CompactSize.Height));
                Bounds = new Rectangle(x, y, CompactSize.Width, CompactSize.Height);
            }
            else
            {
                Bounds = new Rectangle(
                    workingArea.Right - CompactSize.Width - 24,
                    workingArea.Top + 24,
                    CompactSize.Width,
                    CompactSize.Height);
            }
            _compactBounds = Bounds;
        }

        public void SetPositionLocked(bool locked)
        {
            if (locked)
                _dragTracker.Cancel();
            if (_positionLocked == locked)
            {
                UpdateButtons();
                return;
            }
            _positionLocked = locked;
            UpdateButtons();
            if (LockChanged != null)
                LockChanged(this, EventArgs.Empty);
        }

        private void WireHover(Control control)
        {
            control.MouseEnter += delegate
            {
                _collapseTimer.Stop();
                if (!_expanded)
                {
                    _expandTimer.Stop();
                    _expandTimer.Start();
                }
            };
            control.MouseLeave += delegate
            {
                _expandTimer.Stop();
                if (_expanded && !_expandedPinned && !_dragTracker.IsDragging)
                {
                    _collapseTimer.Stop();
                    _collapseTimer.Start();
                }
            };
            foreach (Control child in control.Controls)
                WireHover(child);
        }

        private void WireCompactPin(Control control)
        {
            control.Cursor = Cursors.Hand;
            control.Click += delegate
            {
                if (_suppressNextCompactClick)
                {
                    _suppressNextCompactClick = false;
                    return;
                }
                Expand(true);
            };
        }

        private void WireDragSurface(Control control)
        {
            control.MouseDown += BeginWindowDrag;
            control.MouseMove += ContinueWindowDrag;
            control.MouseUp += EndWindowDrag;
        }

        private void BeginWindowDrag(object sender, MouseEventArgs e)
        {
            if (_positionLocked || e.Button != MouseButtons.Left)
                return;

            _expandTimer.Stop();
            _collapseTimer.Stop();
            _suppressNextCompactClick = false;
            _dragTracker.Begin(Cursor.Position, Location);
            Control control = sender as Control;
            if (control != null)
                control.Capture = true;
        }

        private void ContinueWindowDrag(object sender, MouseEventArgs e)
        {
            Point location;
            if (!_positionLocked &&
                _dragTracker.TryMove(Cursor.Position, out location))
            {
                Location = location;
            }
        }

        private void EndWindowDrag(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !_dragTracker.IsDragging)
                return;

            Control control = sender as Control;
            if (control != null)
                control.Capture = false;

            bool moved = _dragTracker.End();
            if (!moved)
                return;

            _suppressNextCompactClick = !_expanded;
            CompleteUserMove();
        }

        private void CompleteUserMove()
        {
            Rectangle workingArea = Screen.FromRectangle(Bounds).WorkingArea;
            int x = Math.Max(
                workingArea.Left,
                Math.Min(Left, workingArea.Right - Width));
            int y = Math.Max(
                workingArea.Top,
                Math.Min(Top, workingArea.Bottom - Height));
            Bounds = new Rectangle(x, y, Width, Height);

            if (_expanded)
            {
                _compactBounds = OverlayExpansionPolicy.CalculateCompactBounds(
                    Bounds,
                    CompactSize,
                    workingArea,
                    _anchorRight,
                    _anchorBottom);
            }
            else
            {
                _compactBounds = Bounds;
            }

            if (UserMoveCompleted != null)
                UserMoveCompleted(this, EventArgs.Empty);
        }

        private void Expand(bool pin)
        {
            if (_expanded)
            {
                if (pin)
                {
                    _expandedPinned = true;
                    UpdateButtons();
                }
                return;
            }

            _expandTimer.Stop();
            _collapseTimer.Stop();
            _compactBounds = Bounds;
            Rectangle workingArea = Screen.FromRectangle(_compactBounds).WorkingArea;
            Rectangle expandedBounds = OverlayExpansionPolicy.CalculateExpandedBounds(
                _compactBounds,
                ExpandedSize,
                workingArea,
                out _anchorRight,
                out _anchorBottom);

            _expanded = true;
            _expandedPinned = pin;
            _compactPanel.Visible = false;
            _detailPanel.Visible = true;
            Bounds = expandedBounds;
            UpdateButtons();
            Invalidate();
        }

        private void Collapse(bool force)
        {
            if (!_expanded || _expandedPinned && !force)
                return;

            _expandTimer.Stop();
            _collapseTimer.Stop();
            Rectangle workingArea = Screen.FromRectangle(Bounds).WorkingArea;
            Rectangle compact = OverlayExpansionPolicy.CalculateCompactBounds(
                Bounds,
                CompactSize,
                workingArea,
                _anchorRight,
                _anchorBottom);
            _expanded = false;
            _expandedPinned = false;
            _detailPanel.Visible = false;
            _compactPanel.Visible = true;
            Bounds = compact;
            _compactBounds = compact;
            UpdateButtons();
            Invalidate();
        }

        private void TogglePinnedExpansion()
        {
            if (!_expanded)
            {
                Expand(true);
                return;
            }

            _expandedPinned = !_expandedPinned;
            UpdateButtons();
            if (!_expandedPinned && !Bounds.Contains(Cursor.Position))
            {
                _collapseTimer.Stop();
                _collapseTimer.Start();
            }
        }

        private void UpdateButtons()
        {
            if (_lockButton == null || _pinButton == null)
                return;
            _lockButton.Text = _positionLocked ? "已锁定" : "锁定";
            _pinButton.Text = _expandedPinned ? "取消固定" : "固定展开";
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            UpdateRoundedRegion();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateRoundedRegion();
            UpdateControlRegions();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (_expanded)
            {
                DrawRoundedSurface(
                    e.Graphics,
                    new Rectangle(14, 70, 316, 88),
                    OverlayVisualMetrics.SectionCornerRadius,
                    OverlayPalette.ElevatedSurface,
                    OverlayPalette.Border);
                DrawRoundedSurface(
                    e.Graphics,
                    new Rectangle(14, 164, 316, 116),
                    OverlayVisualMetrics.SectionCornerRadius,
                    OverlayPalette.InsetSurface,
                    Color.Transparent);
                using (Pen divider = new Pen(OverlayPalette.Divider))
                {
                    e.Graphics.DrawLine(divider, 26, 194, 318, 194);
                    e.Graphics.DrawLine(divider, 26, 220, 318, 220);
                    e.Graphics.DrawLine(divider, 26, 246, 318, 246);
                }
                using (SolidBrush brand = new SolidBrush(OverlayPalette.Brand))
                    e.Graphics.FillEllipse(brand, 18, 19, 7, 7);
            }
            else
            {
                using (SolidBrush brand = new SolidBrush(OverlayPalette.Brand))
                    e.Graphics.FillEllipse(brand, 16, 16, 7, 7);
            }

            int radius = _expanded
                ? OverlayVisualMetrics.ExpandedCornerRadius
                : OverlayVisualMetrics.CompactCornerRadius;
            using (Pen border = new Pen(OverlayPalette.Border, 1.0f))
            using (GraphicsPath path = CreateRoundedPath(
                new Rectangle(1, 1, Width - 3, Height - 3),
                radius))
            {
                e.Graphics.DrawPath(border, path);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && _expanded)
            {
                _expandedPinned = false;
                Collapse(true);
                e.Handled = true;
                return;
            }
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && !_expanded)
            {
                Expand(true);
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void WndProc(ref Message message)
        {
            const int WmNcHitTest = 0x0084;
            const int HtClient = 1;
            const int HtCaption = 2;
            const int WmExitSizeMove = 0x0232;

            base.WndProc(ref message);
            if (message.Msg == WmNcHitTest &&
                !_positionLocked &&
                message.Result == (IntPtr)HtClient)
            {
                Point point = PointToClient(Cursor.Position);
                bool draggable = _expanded
                    ? _dragHeader.Bounds.Contains(point)
                    : point.Y >= 0 && point.Y <= 25;
                if (draggable)
                    message.Result = (IntPtr)HtCaption;
            }
            else if (message.Msg == WmExitSizeMove)
            {
                CompleteUserMove();
            }
        }

        private Label CreateLabel(
            Point location,
            Size size,
            Font font,
            Color color)
        {
            return new Label
            {
                AutoEllipsis = true,
                BackColor = Color.Transparent,
                Font = font,
                ForeColor = color,
                Location = location,
                Size = size,
                TextAlign = ContentAlignment.MiddleLeft
            };
        }

        private Button CreateButton(string text, Point location, Size size)
        {
            Button button = new Button
            {
                BackColor = OverlayPalette.ButtonSurface,
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 8.0f, FontStyle.Regular),
                ForeColor = OverlayPalette.SecondaryText,
                Location = location,
                Size = size,
                TabStop = true,
                Text = text,
                UseVisualStyleBackColor = false
            };
            button.FlatAppearance.BorderColor = OverlayPalette.Border;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.MouseOverBackColor = OverlayPalette.ButtonHover;
            button.FlatAppearance.MouseDownBackColor = OverlayPalette.ButtonPressed;
            return button;
        }

        private void UpdateRoundedRegion()
        {
            if (Width <= 0 || Height <= 0)
                return;

            using (GraphicsPath path = CreateRoundedPath(
                new Rectangle(0, 0, Width, Height),
                _expanded
                    ? OverlayVisualMetrics.ExpandedCornerRadius
                    : OverlayVisualMetrics.CompactCornerRadius))
            {
                Region oldRegion = Region;
                Region = new Region(path);
                if (oldRegion != null)
                    oldRegion.Dispose();
            }
        }

        private void UpdateControlRegions()
        {
            SetRoundedControlRegion(
                _compactBadge,
                OverlayVisualMetrics.PillCornerRadius);
            SetRoundedControlRegion(
                _detailPlan,
                OverlayVisualMetrics.PillCornerRadius);
            SetRoundedControlRegion(
                _detailBadge,
                OverlayVisualMetrics.PillCornerRadius);
            SetRoundedControlRegion(
                _refreshButton,
                OverlayVisualMetrics.ControlCornerRadius);
            SetRoundedControlRegion(
                _copyButton,
                OverlayVisualMetrics.ControlCornerRadius);
            SetRoundedControlRegion(
                _lockButton,
                OverlayVisualMetrics.ControlCornerRadius);
            SetRoundedControlRegion(
                _pinButton,
                OverlayVisualMetrics.ControlCornerRadius);
        }

        private static void SetRoundedControlRegion(Control control, int radius)
        {
            if (control == null || control.Width <= 0 || control.Height <= 0)
                return;

            using (GraphicsPath path = CreateRoundedPath(
                new Rectangle(0, 0, control.Width, control.Height),
                radius))
            {
                Region oldRegion = control.Region;
                control.Region = new Region(path);
                if (oldRegion != null)
                    oldRegion.Dispose();
            }
        }

        private void FitAccountFont(string account)
        {
            if (string.IsNullOrEmpty(account))
            {
                _detailAccount.Font = _detailAccountRegularFont;
                return;
            }

            Size measured = TextRenderer.MeasureText(
                account,
                _detailAccountRegularFont,
                new Size(int.MaxValue, _detailAccount.Height),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            _detailAccount.Font = measured.Width <= _detailAccount.Width
                ? _detailAccountRegularFont
                : _detailAccountCompactFont;
        }

        private static Color Blend(Color background, Color foreground, double amount)
        {
            amount = Math.Max(0.0, Math.Min(1.0, amount));
            return Color.FromArgb(
                (int)Math.Round(background.R + (foreground.R - background.R) * amount),
                (int)Math.Round(background.G + (foreground.G - background.G) * amount),
                (int)Math.Round(background.B + (foreground.B - background.B) * amount));
        }

        private static void DrawRoundedSurface(
            Graphics graphics,
            Rectangle bounds,
            int radius,
            Color fillColor,
            Color borderColor)
        {
            using (GraphicsPath path = CreateRoundedPath(bounds, radius))
            using (SolidBrush fill = new SolidBrush(fillColor))
            {
                graphics.FillPath(fill, path);
                if (borderColor.A > 0)
                {
                    using (Pen border = new Pen(borderColor))
                        graphics.DrawPath(border, path);
                }
            }
        }

        private static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(
                bounds.Right - diameter,
                bounds.Bottom - diameter,
                diameter,
                diameter,
                0,
                90);
            path.AddArc(
                bounds.Left,
                bounds.Bottom - diameter,
                diameter,
                diameter,
                90,
                90);
            path.CloseFigure();
            return path;
        }

        private static string ShortenStatus(string status)
        {
            if (status == "刚刚更新")
                return "刚刚";
            if (status != null && status.StartsWith("更新于 ", StringComparison.Ordinal))
                return status.Substring(3);
            if (status != null && status.Length > 8)
                return status.Substring(0, 8);
            return status ?? string.Empty;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _expandTimer.Dispose();
                _collapseTimer.Dispose();
                _tooltip.Dispose();
                _detailAccountRegularFont.Dispose();
                _detailAccountCompactFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
