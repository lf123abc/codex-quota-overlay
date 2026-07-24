using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CodexQuotaOverlay
{
    internal sealed class ThresholdDialog : Form
    {
        private readonly TextBox _input;

        private ThresholdDialog(int[] current)
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(340, 142);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            Text = "额度提醒阈值";
            Font = new Font("Microsoft YaHei UI", 9.0f);

            Label explanation = new Label
            {
                AutoSize = false,
                Location = new Point(16, 16),
                Size = new Size(308, 42),
                Text = "输入 1–99 的百分比，用英文逗号分隔。\r\n例如：70,50,20,10,3"
            };
            _input = new TextBox
            {
                AccessibleName = "额度提醒阈值",
                Location = new Point(16, 66),
                Size = new Size(308, 25),
                Text = string.Join(",", current ?? new int[0])
            };
            Button save = new Button
            {
                DialogResult = DialogResult.OK,
                Location = new Point(168, 103),
                Size = new Size(75, 27),
                Text = "保存"
            };
            Button cancel = new Button
            {
                DialogResult = DialogResult.Cancel,
                Location = new Point(249, 103),
                Size = new Size(75, 27),
                Text = "取消"
            };

            Controls.Add(explanation);
            Controls.Add(_input);
            Controls.Add(save);
            Controls.Add(cancel);
            AcceptButton = save;
            CancelButton = cancel;
        }

        public static int[] ShowDialog(IWin32Window owner, int[] current)
        {
            while (true)
            {
                using (ThresholdDialog dialog = new ThresholdDialog(current))
                {
                    DialogResult result = owner == null
                        ? dialog.ShowDialog()
                        : dialog.ShowDialog(owner);
                    if (result != DialogResult.OK)
                        return null;

                    int[] values;
                    if (TryParse(dialog._input.Text, out values))
                        return values;

                    MessageBox.Show(
                        owner,
                        "请输入 1–99 的整数，并使用英文逗号分隔。",
                        "无法保存阈值",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }
        }

        internal static bool TryParse(string text, out int[] values)
        {
            values = null;
            string[] pieces = (text ?? string.Empty)
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            int[] parsed = new int[pieces.Length];
            for (int index = 0; index < pieces.Length; index++)
            {
                int value;
                if (!int.TryParse(pieces[index].Trim(), out value) || value < 1 || value > 99)
                    return false;
                parsed[index] = value;
            }

            values = parsed.Distinct().OrderByDescending(value => value).ToArray();
            return values.Length > 0;
        }
    }
}
