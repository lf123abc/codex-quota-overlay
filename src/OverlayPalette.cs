using System.Drawing;

namespace CodexQuotaOverlay
{
    internal static class OverlayPalette
    {
        public static readonly Color Surface = Color.FromArgb(250, 250, 252);
        public static readonly Color ElevatedSurface = Color.White;
        public static readonly Color InsetSurface = Color.FromArgb(246, 247, 250);
        public static readonly Color ButtonSurface = Color.FromArgb(244, 244, 247);
        public static readonly Color ButtonHover = Color.FromArgb(235, 235, 240);
        public static readonly Color ButtonPressed = Color.FromArgb(225, 225, 232);
        public static readonly Color PrimaryText = Color.FromArgb(24, 24, 27);
        public static readonly Color SecondaryText = Color.FromArgb(82, 82, 91);
        public static readonly Color TertiaryText = Color.FromArgb(82, 82, 91);
        public static readonly Color Border = Color.FromArgb(224, 225, 231);
        public static readonly Color Divider = Color.FromArgb(232, 232, 237);
        public static readonly Color ProgressTrack = Color.FromArgb(229, 231, 235);
        public static readonly Color Brand = Color.FromArgb(79, 70, 229);
        public static readonly Color BrandTint = Color.FromArgb(238, 236, 255);
        public static readonly Color Healthy = Color.FromArgb(19, 122, 68);
        public static readonly Color Good = Color.FromArgb(15, 118, 110);
        public static readonly Color Moderate = Color.FromArgb(138, 101, 0);
        public static readonly Color Warning = Color.FromArgb(161, 92, 0);
        public static readonly Color Critical = Color.FromArgb(180, 35, 24);
        public static readonly Color Emergency = Color.FromArgb(127, 29, 29);
        public static readonly Color Neutral = Color.FromArgb(82, 82, 91);
    }

    internal sealed class QuotaVisualStyle
    {
        public QuotaVisualStyle(string compactText, string detailText, Color accent)
        {
            CompactText = compactText;
            DetailText = detailText;
            Accent = accent;
        }

        public string CompactText { get; private set; }
        public string DetailText { get; private set; }
        public Color Accent { get; private set; }
    }

    internal static class QuotaVisualStyles
    {
        public static QuotaVisualStyle Resolve(QuotaSeverity severity)
        {
            switch (severity)
            {
                case QuotaSeverity.Healthy:
                    return new QuotaVisualStyle(
                        "充足",
                        "额度充足",
                        OverlayPalette.Healthy);
                case QuotaSeverity.Good:
                    return new QuotaVisualStyle(
                        "良好",
                        "额度良好",
                        OverlayPalette.Good);
                case QuotaSeverity.Moderate:
                    return new QuotaVisualStyle(
                        "尚可",
                        "额度尚可",
                        OverlayPalette.Moderate);
                case QuotaSeverity.Warning:
                    return new QuotaVisualStyle(
                        "注意",
                        "注意额度",
                        OverlayPalette.Warning);
                case QuotaSeverity.Critical:
                    return new QuotaVisualStyle(
                        "紧张",
                        "额度紧张",
                        OverlayPalette.Critical);
                case QuotaSeverity.Emergency:
                    return new QuotaVisualStyle(
                        "告急",
                        "额度告急",
                        OverlayPalette.Emergency);
                default:
                    return new QuotaVisualStyle(
                        "等待",
                        "等待数据",
                        OverlayPalette.Neutral);
            }
        }
    }
}
