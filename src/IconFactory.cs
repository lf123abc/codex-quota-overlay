using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace CodexQuotaOverlay
{
    internal static class IconFactory
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        public static Icon Create()
        {
            using (Bitmap bitmap = new Bitmap(32, 32))
            using (Graphics graphics = Graphics.FromImage(bitmap))
            using (SolidBrush background = new SolidBrush(OverlayPalette.Surface))
            using (Pen outline = new Pen(OverlayPalette.Border, 1.0f))
            using (Pen accent = new Pen(OverlayPalette.Healthy, 2.5f))
            using (Font font = new Font("Segoe UI", 11.0f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush text = new SolidBrush(OverlayPalette.PrimaryText))
            using (StringFormat format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            })
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.Clear(Color.Transparent);
                graphics.FillEllipse(background, 1, 1, 29, 29);
                graphics.DrawEllipse(outline, 1, 1, 29, 29);
                graphics.DrawEllipse(accent, 3, 3, 25, 25);
                graphics.DrawString("Q", font, text, new RectangleF(3, 3, 25, 25), format);

                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (Icon temporary = Icon.FromHandle(handle))
                        return (Icon)temporary.Clone();
                }
                finally
                {
                    DestroyIcon(handle);
                }
            }
        }
    }
}
