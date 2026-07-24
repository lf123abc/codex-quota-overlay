using System;
using System.Drawing;

namespace CodexQuotaOverlay
{
    internal static class OverlayExpansionPolicy
    {
        public const int ExpandDelayMilliseconds = 250;
        public const int CollapseDelayMilliseconds = 350;

        public static Rectangle CalculateExpandedBounds(
            Rectangle compactBounds,
            Size expandedSize,
            Rectangle workingArea,
            out bool anchorRight,
            out bool anchorBottom)
        {
            anchorRight = compactBounds.Left + expandedSize.Width > workingArea.Right;
            anchorBottom = compactBounds.Top + expandedSize.Height > workingArea.Bottom;

            int x = anchorRight
                ? compactBounds.Right - expandedSize.Width
                : compactBounds.Left;
            int y = anchorBottom
                ? compactBounds.Bottom - expandedSize.Height
                : compactBounds.Top;
            x = Math.Max(
                workingArea.Left,
                Math.Min(x, workingArea.Right - expandedSize.Width));
            y = Math.Max(
                workingArea.Top,
                Math.Min(y, workingArea.Bottom - expandedSize.Height));
            return new Rectangle(x, y, expandedSize.Width, expandedSize.Height);
        }

        public static Rectangle CalculateCompactBounds(
            Rectangle expandedBounds,
            Size compactSize,
            Rectangle workingArea,
            bool anchorRight,
            bool anchorBottom)
        {
            int x = anchorRight
                ? expandedBounds.Right - compactSize.Width
                : expandedBounds.Left;
            int y = anchorBottom
                ? expandedBounds.Bottom - compactSize.Height
                : expandedBounds.Top;
            x = Math.Max(
                workingArea.Left,
                Math.Min(x, workingArea.Right - compactSize.Width));
            y = Math.Max(
                workingArea.Top,
                Math.Min(y, workingArea.Bottom - compactSize.Height));
            return new Rectangle(x, y, compactSize.Width, compactSize.Height);
        }
    }
}
