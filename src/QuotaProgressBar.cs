using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CodexQuotaOverlay
{
    internal sealed class QuotaProgressBar : Control
    {
        private double _value;
        private Color _fillColor = OverlayPalette.Healthy;

        public QuotaProgressBar()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);
            AccessibleName = "Codex 剩余额度进度";
            AccessibleRole = AccessibleRole.ProgressBar;
        }

        public double Value
        {
            get { return _value; }
            set
            {
                _value = Math.Max(0.0, Math.Min(100.0, value));
                AccessibleDescription = string.Format("剩余 {0:0.#}%", _value);
                Invalidate();
            }
        }

        public Color FillColor
        {
            get { return _fillColor; }
            set
            {
                _fillColor = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath backgroundPath = RoundedRectangle(bounds, Height / 2))
            using (SolidBrush background = new SolidBrush(OverlayPalette.ProgressTrack))
            {
                e.Graphics.FillPath(background, backgroundPath);
            }

            int fillWidth = (int)Math.Round((Width - 1) * (_value / 100.0));
            if (fillWidth > 0)
            {
                Rectangle fillBounds = new Rectangle(0, 0, Math.Max(Height, fillWidth), Height - 1);
                using (GraphicsPath fillPath = RoundedRectangle(fillBounds, Height / 2))
                using (SolidBrush fill = new SolidBrush(_fillColor))
                {
                    GraphicsState state = e.Graphics.Save();
                    e.Graphics.SetClip(new Rectangle(0, 0, fillWidth, Height));
                    e.Graphics.FillPath(fill, fillPath);
                    e.Graphics.Restore(state);
                }
            }
        }

        private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
        {
            int diameter = Math.Max(2, radius * 2);
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
