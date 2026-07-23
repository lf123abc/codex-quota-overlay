using System.Drawing;

namespace CodexQuotaOverlay
{
    internal static class OverlayPalette
    {
        public static readonly Color Surface = Color.White;
        public static readonly Color PrimaryText = Color.FromArgb(15, 23, 42);
        public static readonly Color SecondaryText = Color.FromArgb(71, 85, 105);
        public static readonly Color TertiaryText = Color.FromArgb(100, 116, 139);
        public static readonly Color Border = Color.FromArgb(203, 213, 225);
        public static readonly Color ProgressTrack = Color.FromArgb(226, 232, 240);
        public static readonly Color Healthy = Color.FromArgb(21, 128, 61);
        public static readonly Color Warning = Color.FromArgb(180, 83, 9);
        public static readonly Color Critical = Color.FromArgb(185, 28, 28);
        public static readonly Color Neutral = Color.FromArgb(100, 116, 139);
    }
}
