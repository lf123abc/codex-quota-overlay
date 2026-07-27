using System;
using System.Drawing;
using System.Windows.Forms;

namespace CodexQuotaOverlay
{
    internal sealed class OpacityDialog : Form
    {
        private readonly NumericUpDown _percent;

        private OpacityDialog(double current)
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(300, 132);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            Text = "自定义透明度";
            Font = new Font("Microsoft YaHei UI", 9.0f);

            Label explanation = new Label
            {
                AutoSize = false,
                Location = new Point(16, 16),
                Size = new Size(268, 22),
                Text = "选择悬浮块的不透明度（0%–100%）。"
            };
            _percent = new NumericUpDown
            {
                AccessibleName = "悬浮块不透明度百分比",
                Location = new Point(16, 48),
                Minimum = 0,
                Maximum = 100,
                Increment = 1,
                DecimalPlaces = 0,
                Size = new Size(221, 25),
                TextAlign = HorizontalAlignment.Right,
                Value = ToPercent(current)
            };
            Label suffix = new Label
            {
                AutoSize = true,
                Location = new Point(243, 51),
                Text = "%"
            };
            Button save = new Button
            {
                DialogResult = DialogResult.OK,
                Location = new Point(128, 91),
                Size = new Size(75, 27),
                Text = "保存"
            };
            Button cancel = new Button
            {
                DialogResult = DialogResult.Cancel,
                Location = new Point(209, 91),
                Size = new Size(75, 27),
                Text = "取消"
            };

            Controls.Add(explanation);
            Controls.Add(_percent);
            Controls.Add(suffix);
            Controls.Add(save);
            Controls.Add(cancel);
            AcceptButton = save;
            CancelButton = cancel;
        }

        public static double? ShowDialog(IWin32Window owner, double current)
        {
            using (OpacityDialog dialog = new OpacityDialog(current))
            {
                DialogResult result = owner == null
                    ? dialog.ShowDialog()
                    : dialog.ShowDialog(owner);
                if (result != DialogResult.OK)
                    return null;
                return FromPercent(decimal.ToInt32(dialog._percent.Value));
            }
        }

        internal static int ToPercent(double opacity)
        {
            double percent = Math.Round(
                opacity * 100.0,
                MidpointRounding.AwayFromZero);
            return Math.Max(0, Math.Min(100, (int)percent));
        }

        internal static double FromPercent(int percent)
        {
            int normalized = Math.Max(0, Math.Min(100, percent));
            return normalized / 100.0;
        }

        internal static string FormatMenuText(double opacity)
        {
            return string.Format(
                "透明度（当前 {0}%）",
                ToPercent(opacity));
        }
    }
}
