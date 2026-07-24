using System;
using System.Drawing;

namespace CodexQuotaOverlay
{
    internal sealed class OverlayDragTracker
    {
        private const int DragThreshold = 3;
        private Point _cursorOrigin;
        private Point _windowOrigin;

        public bool IsDragging { get; private set; }
        public bool HasMoved { get; private set; }

        public void Begin(Point cursorPosition, Point windowLocation)
        {
            _cursorOrigin = cursorPosition;
            _windowOrigin = windowLocation;
            IsDragging = true;
            HasMoved = false;
        }

        public bool TryMove(Point cursorPosition, out Point windowLocation)
        {
            windowLocation = _windowOrigin;
            if (!IsDragging)
                return false;

            int deltaX = cursorPosition.X - _cursorOrigin.X;
            int deltaY = cursorPosition.Y - _cursorOrigin.Y;
            windowLocation = new Point(
                _windowOrigin.X + deltaX,
                _windowOrigin.Y + deltaY);
            if (Math.Abs(deltaX) >= DragThreshold ||
                Math.Abs(deltaY) >= DragThreshold)
            {
                HasMoved = true;
            }
            return true;
        }

        public bool End()
        {
            bool moved = IsDragging && HasMoved;
            IsDragging = false;
            HasMoved = false;
            return moved;
        }

        public void Cancel()
        {
            IsDragging = false;
            HasMoved = false;
        }
    }
}
