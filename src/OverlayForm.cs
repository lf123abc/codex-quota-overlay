using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CodexQuotaOverlay
{
    internal sealed class OverlayForm : Form
    {
        private readonly Label _title;
        private readonly Label _headline;
        private readonly Label _countdown;
        private readonly Label _status;
        private readonly Label _stateBadge;
        private readonly QuotaProgressBar _progress;
        private readonly ToolTip _tooltip;
        private bool _positionLocked;

        public event EventHandler UserMoveCompleted;

        public OverlayForm()
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = OverlayPalette.Surface;
            ClientSize = new Size(132, 132);
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Text = "Codex 额度";
            AccessibleName = "Codex 额度圆角方形悬浮块";
            AccessibleDescription = "显示 Codex 剩余额度、重置倒计时和数据更新时间";

            Font titleFont = new Font("Microsoft YaHei UI", 7.5f, FontStyle.Bold);
            Font headlineFont = new Font("Microsoft YaHei UI", 23.0f, FontStyle.Bold);
            Font bodyFont = new Font("Microsoft YaHei UI", 8.0f, FontStyle.Regular);
            Font smallFont = new Font("Microsoft YaHei UI", 7.0f, FontStyle.Regular);

            _title = CreateLabel(new Point(14, 10), new Size(104, 17), titleFont, OverlayPalette.TertiaryText);
            _title.Text = "CODEX · 剩余";
            _title.TextAlign = ContentAlignment.MiddleCenter;
            _headline = CreateLabel(new Point(10, 27), new Size(112, 43), headlineFont, OverlayPalette.PrimaryText);
            _headline.TextAlign = ContentAlignment.MiddleCenter;
            _countdown = CreateLabel(new Point(10, 70), new Size(112, 20), bodyFont, OverlayPalette.SecondaryText);
            _countdown.TextAlign = ContentAlignment.MiddleCenter;
            _progress = new QuotaProgressBar
            {
                Location = new Point(16, 96),
                Size = new Size(100, 7),
                TabStop = false
            };
            _status = CreateLabel(new Point(15, 108), new Size(68, 15), smallFont, OverlayPalette.TertiaryText);
            _stateBadge = CreateLabel(new Point(83, 108), new Size(34, 15), smallFont, OverlayPalette.Healthy);
            _stateBadge.TextAlign = ContentAlignment.MiddleRight;

            Controls.Add(_title);
            Controls.Add(_headline);
            Controls.Add(_countdown);
            Controls.Add(_progress);
            Controls.Add(_status);
            Controls.Add(_stateBadge);

            _tooltip = new ToolTip
            {
                AutoPopDelay = 12000,
                InitialDelay = 350,
                ReshowDelay = 100
            };

            SetDisplay(QuotaPresentation.Create(null, DateTimeOffset.Now));
        }

        public void SetDisplay(QuotaDisplayModel model)
        {
            if (model.Headline.StartsWith("剩余 ", StringComparison.Ordinal))
            {
                _title.Text = "CODEX · 剩余";
                _headline.Text = model.Headline.Substring(3);
            }
            else if (model.Headline == "额度无限")
            {
                _title.Text = "CODEX · 额度";
                _headline.Text = "∞";
            }
            else
            {
                _title.Text = "CODEX · 额度";
                _headline.Text = "--";
            }
            _countdown.Text = model.CountdownText;
            _status.Text = ShortenStatus(model.StatusText);
            _progress.Value = model.Percent;

            string badge;
            Color accent;
            switch (model.Severity)
            {
                case QuotaSeverity.Critical:
                    badge = "紧张";
                    accent = OverlayPalette.Critical;
                    break;
                case QuotaSeverity.Warning:
                    badge = "注意";
                    accent = OverlayPalette.Warning;
                    break;
                case QuotaSeverity.Healthy:
                    badge = "充足";
                    accent = OverlayPalette.Healthy;
                    break;
                default:
                    badge = "等待";
                    accent = OverlayPalette.Neutral;
                    break;
            }

            _stateBadge.Text = badge;
            _stateBadge.ForeColor = accent;
            _progress.FillColor = accent;
            _tooltip.SetToolTip(this, model.TooltipText);
            _tooltip.SetToolTip(_headline, model.TooltipText);
            AccessibleDescription = string.Format(
                "{0}；{1}；{2}",
                model.Headline,
                model.CountdownText,
                model.StatusText);
        }

        public void ApplySettings(AppSettings settings)
        {
            Opacity = settings.Opacity;
            _positionLocked = settings.LockPosition;

            Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
            if (settings.HasSavedPosition)
            {
                Rectangle desired = new Rectangle(settings.X, settings.Y, Width, Height);
                Rectangle visibleArea = Screen.GetWorkingArea(desired);
                int x = Math.Max(visibleArea.Left, Math.Min(settings.X, visibleArea.Right - Width));
                int y = Math.Max(visibleArea.Top, Math.Min(settings.Y, visibleArea.Bottom - Height));
                Location = new Point(x, y);
            }
            else
            {
                Location = new Point(
                    workingArea.Right - Width - 24,
                    workingArea.Top + 24);
            }
        }

        public void SetPositionLocked(bool locked)
        {
            _positionLocked = locked;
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
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen border = new Pen(OverlayPalette.Border, 1.0f))
            using (GraphicsPath path = CreateRoundedPath(
                new Rectangle(1, 1, Width - 3, Height - 3),
                27))
            {
                e.Graphics.DrawPath(border, path);
            }
        }

        protected override void WndProc(ref Message message)
        {
            const int WmNcHitTest = 0x0084;
            const int HtClient = 1;
            const int HtCaption = 2;
            const int WmExitSizeMove = 0x0232;

            base.WndProc(ref message);
            if (message.Msg == WmNcHitTest && !_positionLocked && message.Result == (IntPtr)HtClient)
                message.Result = (IntPtr)HtCaption;
            else if (message.Msg == WmExitSizeMove && UserMoveCompleted != null)
                UserMoveCompleted(this, EventArgs.Empty);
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

        private void UpdateRoundedRegion()
        {
            if (Width <= 0 || Height <= 0)
                return;

            using (GraphicsPath path = CreateRoundedPath(
                new Rectangle(0, 0, Width, Height),
                28))
            {
                Region oldRegion = Region;
                Region = new Region(path);
                if (oldRegion != null)
                    oldRegion.Dispose();
            }
        }

        private static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static string ShortenStatus(string status)
        {
            if (status == "刚刚更新")
                return "刚刚";
            if (status != null && status.StartsWith("更新于 ", StringComparison.Ordinal))
                return status.Substring(3);
            return status ?? string.Empty;
        }
    }
}
